"""API входа по коду из письма.

POST /auth/request-code  письмо с шестизначным кодом; при первом входе по этому коду создаётся аккаунт
POST /auth/verify        код -> пара access/refresh
POST /auth/refresh       refresh -> новая пара, старый refresh перестаёт работать
POST /auth/logout        отзыв refresh-токена текущей сессии
GET  /api/me             защищённый запрос по access-токену
GET  /health             проверка живости для хостинга

Запуск: uvicorn --factory app.main:create_app
"""

import threading
import time
import uuid
from collections import defaultdict, deque
from datetime import timedelta

import jwt
from fastapi import Depends, FastAPI, Header, HTTPException, Request, Response
from fastapi.middleware.cors import CORSMiddleware
from pydantic import BaseModel, EmailStr, Field
from sqlalchemy import create_engine, func, select
from sqlalchemy.orm import Session, sessionmaker
from sqlalchemy.pool import StaticPool

from . import security
from .config import Settings, load_settings
from .mailer import Mailer, MailError, build_mailer
from .models import AuthSession, Base, LoginCode, User, utcnow


class EmailIn(BaseModel):
    email: EmailStr


class VerifyIn(BaseModel):
    email: EmailStr
    code: str = Field(min_length=6, max_length=6, pattern=r"^\d{6}$")


class RefreshIn(BaseModel):
    refresh_token: str = Field(min_length=20, max_length=200)


class UserOut(BaseModel):
    email: str
    created_at: str


class TokensOut(BaseModel):
    access_token: str
    refresh_token: str
    token_type: str = "bearer"
    expires_in: int
    user: UserOut
    new_account: bool = False


def problem(status: int, code: str, message: str, retry_after: int | None = None) -> HTTPException:
    detail = {"code": code, "message": message}
    headers = None
    if retry_after is not None:
        detail["retry_after"] = retry_after
        headers = {"Retry-After": str(retry_after)}
    return HTTPException(status_code=status, detail=detail, headers=headers)


class IpLimiter:
    """Скользящее окно в памяти процесса: не больше limit запросов кода с одного адреса за час."""

    def __init__(self, limit: int, window_seconds: int = 3600):
        self.limit = limit
        self.window = window_seconds
        self.hits: dict[str, deque[float]] = defaultdict(deque)
        self.lock = threading.Lock()

    def retry_after(self, ip: str) -> int | None:
        now = time.monotonic()
        with self.lock:
            hits = self.hits[ip]
            while hits and now - hits[0] > self.window:
                hits.popleft()
            if len(hits) >= self.limit:
                return int(self.window - (now - hits[0])) + 1
            hits.append(now)
            return None


def normalize_email(email: str) -> str:
    return email.strip().lower()


def create_app(settings: Settings | None = None, mailer: Mailer | None = None) -> FastAPI:
    settings = settings or load_settings()
    if settings.database_url.startswith("sqlite"):
        memory = settings.database_url in ("sqlite://", "sqlite:///:memory:")
        engine = create_engine(
            settings.database_url,
            connect_args={"check_same_thread": False},
            poolclass=StaticPool if memory else None,
        )
    else:
        engine = create_engine(settings.database_url, pool_pre_ping=True)
    Base.metadata.create_all(engine)
    make_session = sessionmaker(engine, expire_on_commit=False)
    mailer = mailer or build_mailer(settings)
    ip_limiter = IpLimiter(settings.ip_hourly_limit)

    app = FastAPI(title="vibe-games auth", version="1.0.0")
    app.add_middleware(
        CORSMiddleware,
        allow_origins=list(settings.allowed_origins),
        allow_methods=["GET", "POST", "OPTIONS"],
        allow_headers=["Authorization", "Content-Type"],
        max_age=600,
    )
    app.state.settings = settings
    app.state.engine = engine

    def database():
        with make_session() as session:
            yield session

    def client_ip(request: Request) -> str:
        if settings.trust_proxy_headers:
            forwarded = request.headers.get("x-forwarded-for", "")
            if forwarded:
                return forwarded.split(",")[0].strip()[:64]
        return (request.client.host if request.client else "unknown")[:64]

    def issue_tokens(session: Session, user: User, auth: AuthSession, new_account: bool = False) -> TokensOut:
        refresh_token = security.new_refresh_token()
        now = utcnow()
        auth.refresh_hash = security.hash_token(refresh_token)
        auth.last_used_at = now
        auth.expires_at = now + timedelta(days=settings.refresh_ttl_days)
        session.add(auth)
        session.commit()
        access_token = security.make_access_token(
            settings.secret_key, user.id, user.email, auth.id, settings.access_ttl_seconds)
        return TokensOut(
            access_token=access_token,
            refresh_token=refresh_token,
            expires_in=settings.access_ttl_seconds,
            user=UserOut(email=user.email, created_at=user.created_at.isoformat() + "Z"),
            new_account=new_account,
        )

    def current_session(
        authorization: str = Header(default=""),
        session: Session = Depends(database),
    ) -> AuthSession:
        unauthorized = HTTPException(
            status_code=401,
            detail={"code": "unauthorized", "message": "Нужно войти заново."},
            headers={"WWW-Authenticate": "Bearer"},
        )
        scheme, _, token = authorization.partition(" ")
        if scheme.lower() != "bearer" or not token:
            raise unauthorized
        try:
            claims = security.read_access_token(settings.secret_key, token)
        except jwt.PyJWTError:
            raise unauthorized
        auth = session.get(AuthSession, claims["sid"])
        # Выход отзывает сессию, и её access-токен перестаёт работать сразу, не дожидаясь своего срока.
        if auth is None or auth.revoked_at is not None or auth.expires_at <= utcnow():
            raise unauthorized
        return auth

    @app.get("/health")
    def health():
        return {"status": "ok"}

    @app.post("/auth/request-code", status_code=202)
    def request_code(body: EmailIn, request: Request, session: Session = Depends(database)):
        email = normalize_email(body.email)
        wait = ip_limiter.retry_after(client_ip(request))
        if wait is not None:
            raise problem(429, "ip_limit", "Слишком много запросов кода с вашего адреса. Попробуйте позже.", wait)

        now = utcnow()
        last = session.scalars(
            select(LoginCode).where(LoginCode.email == email).order_by(LoginCode.created_at.desc()).limit(1)
        ).first()
        if last is not None:
            elapsed = (now - last.created_at).total_seconds()
            if elapsed < settings.code_resend_seconds:
                wait = int(settings.code_resend_seconds - elapsed) + 1
                raise problem(429, "resend_too_soon", f"Новый код можно запросить через {wait} с.", wait)
        sent_last_hour = session.scalar(
            select(func.count(LoginCode.id)).where(
                LoginCode.email == email, LoginCode.created_at > now - timedelta(hours=1))
        )
        if sent_last_hour >= settings.code_hourly_limit:
            raise problem(429, "hourly_limit", "Слишком много кодов на этот адрес за час. Попробуйте позже.", 3600)

        code = security.new_code()
        ttl_minutes = max(1, settings.code_ttl_seconds // 60)
        try:
            mailer.send_code(email, code, ttl_minutes)
        except MailError:
            raise problem(502, "mail_failed", "Не удалось отправить письмо. Попробуйте ещё раз.")

        # Работает только последний код: прежние, ещё не использованные, больше не подходят.
        for previous in session.scalars(
            select(LoginCode).where(LoginCode.email == email, LoginCode.consumed_at.is_(None))
        ):
            previous.consumed_at = now
        session.add(LoginCode(
            email=email,
            code_hash=security.hash_code(settings.secret_key, email, code),
            created_at=now,
            expires_at=now + timedelta(seconds=settings.code_ttl_seconds),
            ip=client_ip(request),
        ))
        session.commit()
        return {"sent": True, "expires_in": settings.code_ttl_seconds, "resend_in": settings.code_resend_seconds}

    @app.post("/auth/verify", response_model=TokensOut)
    def verify(body: VerifyIn, request: Request, session: Session = Depends(database)):
        email = normalize_email(body.email)
        now = utcnow()
        # Строка кода блокируется до конца проверки: два одновременных входа одним кодом не пройдут.
        record = session.scalars(
            select(LoginCode)
            .where(LoginCode.email == email, LoginCode.consumed_at.is_(None))
            .order_by(LoginCode.created_at.desc())
            .limit(1)
            .with_for_update()
        ).first()
        if record is None:
            raise problem(400, "no_code", "Код не найден или уже использован. Запросите новый.")
        if record.expires_at <= now:
            record.consumed_at = now
            session.commit()
            raise problem(400, "code_expired", "Срок кода истёк. Запросите новый.")
        if not security.same_hash(record.code_hash, security.hash_code(settings.secret_key, email, body.code)):
            record.attempts += 1
            left = settings.code_max_attempts - record.attempts
            if left <= 0:
                record.consumed_at = now
                session.commit()
                raise problem(429, "too_many_attempts", "Слишком много неверных попыток. Запросите новый код.")
            session.commit()
            raise problem(400, "wrong_code", f"Неверный код. Осталось попыток: {left}.")

        record.consumed_at = now
        user = session.scalars(select(User).where(User.email == email)).first()
        new_account = user is None
        if user is None:
            user = User(email=email, created_at=now)
            session.add(user)
            session.flush()
        user.last_login_at = now
        auth = AuthSession(
            id=str(uuid.uuid4()),
            user_id=user.id,
            created_at=now,
            user_agent=request.headers.get("user-agent", "")[:256],
        )
        return issue_tokens(session, user, auth, new_account)

    @app.post("/auth/refresh", response_model=TokensOut)
    def refresh(body: RefreshIn, session: Session = Depends(database)):
        auth = session.scalars(
            select(AuthSession).where(AuthSession.refresh_hash == security.hash_token(body.refresh_token))
        ).first()
        if auth is None or auth.revoked_at is not None or auth.expires_at <= utcnow():
            raise problem(401, "invalid_refresh", "Сессия закончилась. Войдите снова.")
        return issue_tokens(session, auth.user, auth)

    @app.post("/auth/logout", status_code=204)
    def logout(body: RefreshIn, session: Session = Depends(database)):
        auth = session.scalars(
            select(AuthSession).where(AuthSession.refresh_hash == security.hash_token(body.refresh_token))
        ).first()
        if auth is not None and auth.revoked_at is None:
            auth.revoked_at = utcnow()
            session.commit()
        return Response(status_code=204)

    @app.get("/api/me", response_model=UserOut)
    def me(auth: AuthSession = Depends(current_session)):
        user = auth.user
        return UserOut(email=user.email, created_at=user.created_at.isoformat() + "Z")

    return app
