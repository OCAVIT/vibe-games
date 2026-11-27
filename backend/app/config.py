"""Настройки из переменных окружения. Описание каждой переменной лежит в .env.example в корне репозитория."""

import os
from dataclasses import dataclass


def _int(name: str, default: int) -> int:
    return int(os.environ.get(name, default))


def _list(name: str, default: str) -> tuple[str, ...]:
    return tuple(item.strip() for item in os.environ.get(name, default).split(",") if item.strip())


def _bool(name: str, default: bool) -> bool:
    return os.environ.get(name, str(default)).strip().lower() in ("1", "true", "yes", "on")


def normalize_database_url(url: str) -> str:
    # Render и docker отдают адрес вида postgres://..., а SQLAlchemy с psycopg 3 ждёт postgresql+psycopg://...
    for prefix in ("postgres://", "postgresql://"):
        if url.startswith(prefix):
            return "postgresql+psycopg://" + url[len(prefix):]
    return url


@dataclass(frozen=True)
class Settings:
    secret_key: str
    database_url: str = "sqlite:///./vibe-games.db"
    access_ttl_seconds: int = 900
    refresh_ttl_days: int = 30
    code_ttl_seconds: int = 600
    code_max_attempts: int = 5
    code_resend_seconds: int = 60
    code_hourly_limit: int = 5
    ip_hourly_limit: int = 30
    allowed_origins: tuple[str, ...] = ("http://localhost:8080",)
    trust_proxy_headers: bool = True
    mail_backend: str = "smtp"
    smtp_host: str = "localhost"
    smtp_port: int = 1025
    smtp_user: str = ""
    smtp_password: str = ""
    smtp_security: str = "none"
    brevo_api_key: str = ""
    apps_script_url: str = ""
    apps_script_secret: str = ""
    mail_from_email: str = "no-reply@vibe-games.local"
    mail_from_name: str = "vibe-games"


def load_settings() -> Settings:
    secret = os.environ.get("SECRET_KEY", "").strip()
    if len(secret) < 16:
        raise RuntimeError("SECRET_KEY не задан или короче 16 символов: им подписываются токены и хешируются коды.")
    return Settings(
        secret_key=secret,
        database_url=normalize_database_url(os.environ.get("DATABASE_URL", "sqlite:///./vibe-games.db")),
        access_ttl_seconds=_int("ACCESS_TOKEN_TTL_SECONDS", 900),
        refresh_ttl_days=_int("REFRESH_TOKEN_TTL_DAYS", 30),
        code_ttl_seconds=_int("CODE_TTL_SECONDS", 600),
        code_max_attempts=_int("CODE_MAX_ATTEMPTS", 5),
        code_resend_seconds=_int("CODE_RESEND_SECONDS", 60),
        code_hourly_limit=_int("CODE_HOURLY_LIMIT", 5),
        ip_hourly_limit=_int("IP_HOURLY_LIMIT", 30),
        allowed_origins=_list("ALLOWED_ORIGINS", "http://localhost:8080"),
        trust_proxy_headers=_bool("TRUST_PROXY_HEADERS", True),
        mail_backend=os.environ.get("MAIL_BACKEND", "smtp").strip().lower(),
        smtp_host=os.environ.get("SMTP_HOST", "localhost"),
        smtp_port=_int("SMTP_PORT", 1025),
        smtp_user=os.environ.get("SMTP_USER", ""),
        smtp_password=os.environ.get("SMTP_PASSWORD", ""),
        smtp_security=os.environ.get("SMTP_SECURITY", "none").strip().lower(),
        brevo_api_key=os.environ.get("BREVO_API_KEY", "").strip(),
        apps_script_url=os.environ.get("APPS_SCRIPT_URL", "").strip(),
        apps_script_secret=os.environ.get("APPS_SCRIPT_SECRET", "").strip(),
        mail_from_email=os.environ.get("MAIL_FROM_EMAIL", "no-reply@vibe-games.local").strip(),
        mail_from_name=os.environ.get("MAIL_FROM_NAME", "vibe-games").strip(),
    )
