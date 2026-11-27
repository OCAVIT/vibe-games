"""Весь путь входа на SQLite в памяти и с подставной почтой: письма не уходят, коды достаются из подставки."""

from dataclasses import replace
from datetime import timedelta

from fastapi.testclient import TestClient
from sqlalchemy import select
from sqlalchemy.orm import Session

from app.config import Settings, normalize_database_url
from app.mailer import MailError
from app.main import create_app
from app.models import LoginCode, utcnow

BASE = Settings(secret_key="test-secret-key-0123456789", database_url="sqlite://", ip_hourly_limit=1000)


class FakeMailer:
    def __init__(self):
        self.sent: list[tuple[str, str]] = []
        self.fail = False

    def send_code(self, email: str, code: str, ttl_minutes: int) -> None:
        if self.fail:
            raise MailError("smtp down")
        self.sent.append((email, code))

    def last_code(self, email: str) -> str:
        return next(code for sent_to, code in reversed(self.sent) if sent_to == email)


def make(**overrides):
    mailer = FakeMailer()
    app = create_app(replace(BASE, **overrides), mailer)
    return TestClient(app), mailer


def login(client, mailer, email="player@example.com"):
    assert client.post("/auth/request-code", json={"email": email}).status_code == 202
    # Письмо уходит на адрес в нижнем регистре: сервер нормализует email.
    response = client.post("/auth/verify", json={"email": email, "code": mailer.last_code(email.strip().lower())})
    assert response.status_code == 200, response.text
    return response.json()


def message(response):
    return response.json()["detail"]["message"]


def test_full_flow_login_me_refresh_logout():
    client, mailer = make()
    tokens = login(client, mailer)
    assert tokens["new_account"] is True
    assert tokens["token_type"] == "bearer"

    me = client.get("/api/me", headers={"Authorization": f"Bearer {tokens['access_token']}"})
    assert me.status_code == 200
    assert me.json()["email"] == "player@example.com"

    refreshed = client.post("/auth/refresh", json={"refresh_token": tokens["refresh_token"]})
    assert refreshed.status_code == 200
    fresh = refreshed.json()
    assert fresh["refresh_token"] != tokens["refresh_token"]
    # Старый refresh после обновления больше не работает.
    assert client.post("/auth/refresh", json={"refresh_token": tokens["refresh_token"]}).status_code == 401

    assert client.post("/auth/logout", json={"refresh_token": fresh["refresh_token"]}).status_code == 204
    assert client.post("/auth/refresh", json={"refresh_token": fresh["refresh_token"]}).status_code == 401
    # Access-токен вышедшей сессии отклоняется сразу.
    me_after = client.get("/api/me", headers={"Authorization": f"Bearer {fresh['access_token']}"})
    assert me_after.status_code == 401


def test_first_login_creates_the_account_and_next_ones_reuse_it():
    client, mailer = make(code_resend_seconds=0)
    first = login(client, mailer, "Player@Example.com")
    assert first["new_account"] is True
    assert first["user"]["email"] == "player@example.com"
    # Тот же адрес в другом регистре и с пробелами: тот же аккаунт.
    client.post("/auth/request-code", json={"email": "player@EXAMPLE.com"})
    second = client.post("/auth/verify", json={"email": "PLAYER@example.com", "code": mailer.last_code("player@example.com")})
    assert second.status_code == 200
    assert second.json()["new_account"] is False


def test_protected_api_needs_a_valid_access_token():
    client, mailer = make()
    assert client.get("/api/me").status_code == 401
    assert client.get("/api/me", headers={"Authorization": "Bearer nonsense"}).status_code == 401
    tokens = login(client, mailer)
    # Refresh-токен вместо access не подходит.
    assert client.get("/api/me", headers={"Authorization": f"Bearer {tokens['refresh_token']}"}).status_code == 401


def test_wrong_code_counts_attempts_and_then_burns_the_code():
    client, mailer = make(code_max_attempts=3)
    client.post("/auth/request-code", json={"email": "a@example.com"})
    real = mailer.last_code("a@example.com")
    wrong = "000000" if real != "000000" else "111111"

    first = client.post("/auth/verify", json={"email": "a@example.com", "code": wrong})
    assert first.status_code == 400 and "Осталось попыток: 2" in message(first)
    client.post("/auth/verify", json={"email": "a@example.com", "code": wrong})
    third = client.post("/auth/verify", json={"email": "a@example.com", "code": wrong})
    assert third.status_code == 429
    # После исчерпания попыток не проходит даже верный код.
    assert client.post("/auth/verify", json={"email": "a@example.com", "code": real}).status_code == 400


def test_expired_code_is_rejected():
    client, mailer = make()
    client.post("/auth/request-code", json={"email": "b@example.com"})
    code = mailer.last_code("b@example.com")
    with Session(client.app.state.engine) as session:
        record = session.scalars(select(LoginCode)).one()
        record.expires_at = utcnow() - timedelta(seconds=1)
        session.commit()
    response = client.post("/auth/verify", json={"email": "b@example.com", "code": code})
    assert response.status_code == 400
    assert "истёк" in message(response)


def test_code_works_only_once():
    client, mailer = make()
    client.post("/auth/request-code", json={"email": "c@example.com"})
    code = mailer.last_code("c@example.com")
    assert client.post("/auth/verify", json={"email": "c@example.com", "code": code}).status_code == 200
    assert client.post("/auth/verify", json={"email": "c@example.com", "code": code}).status_code == 400


def test_new_code_replaces_the_previous_one():
    client, mailer = make(code_resend_seconds=0)
    client.post("/auth/request-code", json={"email": "d@example.com"})
    old = mailer.last_code("d@example.com")
    client.post("/auth/request-code", json={"email": "d@example.com"})
    new = mailer.last_code("d@example.com")
    if old != new:
        assert client.post("/auth/verify", json={"email": "d@example.com", "code": old}).status_code == 400
    assert client.post("/auth/verify", json={"email": "d@example.com", "code": new}).status_code == 200


def test_resend_cooldown_and_hourly_limit():
    client, _ = make(code_resend_seconds=60)
    assert client.post("/auth/request-code", json={"email": "e@example.com"}).status_code == 202
    again = client.post("/auth/request-code", json={"email": "e@example.com"})
    assert again.status_code == 429
    assert again.json()["detail"]["code"] == "resend_too_soon"
    assert 0 < int(again.headers["Retry-After"]) <= 61

    client, _ = make(code_resend_seconds=0, code_hourly_limit=2)
    for _ in range(2):
        assert client.post("/auth/request-code", json={"email": "f@example.com"}).status_code == 202
    limited = client.post("/auth/request-code", json={"email": "f@example.com"})
    assert limited.status_code == 429
    assert limited.json()["detail"]["code"] == "hourly_limit"


def test_ip_limit():
    client, _ = make(ip_hourly_limit=2, code_resend_seconds=0)
    for index in range(2):
        assert client.post("/auth/request-code", json={"email": f"ip{index}@example.com"}).status_code == 202
    blocked = client.post("/auth/request-code", json={"email": "ip9@example.com"})
    assert blocked.status_code == 429
    assert blocked.json()["detail"]["code"] == "ip_limit"


def test_mail_failure_does_not_store_a_code():
    client, mailer = make()
    mailer.fail = True
    failed = client.post("/auth/request-code", json={"email": "g@example.com"})
    assert failed.status_code == 502
    mailer.fail = False
    # Код не сохранился, поэтому кулдаун не мешает повторить сразу.
    assert client.post("/auth/request-code", json={"email": "g@example.com"}).status_code == 202


def test_input_validation():
    client, _ = make()
    assert client.post("/auth/request-code", json={"email": "not-an-email"}).status_code == 422
    assert client.post("/auth/verify", json={"email": "h@example.com", "code": "12ab56"}).status_code == 422


def test_cors_allows_the_game_origin_only():
    client, _ = make(allowed_origins=("https://ocavit.github.io",))
    allowed = client.options("/auth/request-code", headers={
        "Origin": "https://ocavit.github.io", "Access-Control-Request-Method": "POST"})
    assert allowed.headers.get("access-control-allow-origin") == "https://ocavit.github.io"
    other = client.options("/auth/request-code", headers={
        "Origin": "https://evil.example", "Access-Control-Request-Method": "POST"})
    assert "access-control-allow-origin" not in other.headers


def test_database_url_from_hosting_is_normalized():
    assert normalize_database_url("postgres://u:p@h/db") == "postgresql+psycopg://u:p@h/db"
    assert normalize_database_url("postgresql://u:p@h/db") == "postgresql+psycopg://u:p@h/db"
    assert normalize_database_url("sqlite://") == "sqlite://"


def test_codes_are_stored_as_hashes():
    client, mailer = make()
    client.post("/auth/request-code", json={"email": "i@example.com"})
    code = mailer.last_code("i@example.com")
    with client.app.state.engine.connect() as connection:
        stored = connection.execute(select(LoginCode.code_hash)).scalar_one()
    assert code not in stored and len(stored) == 64
