"""Отправка письма с кодом.

- apps_script: из Gmail через Google Apps Script по HTTPS, так работает публичная версия на Render;
- brevo: через Brevo по HTTP API;
- smtp: любой SMTP-сервер, локально это Mailpit из docker compose.
"""

import smtplib
import ssl
from email.message import EmailMessage
from typing import Protocol

import httpx

from .config import Settings

BREVO_URL = "https://api.brevo.com/v3/smtp/email"


class MailError(Exception):
    pass


class Mailer(Protocol):
    def send_code(self, email: str, code: str, ttl_minutes: int) -> None: ...


def render_email(code: str, ttl_minutes: int) -> tuple[str, str, str]:
    subject = f"Код для входа в vibe-games: {code}"
    text = (
        f"Ваш код для входа в vibe-games: {code}\n\n"
        f"Код действует {ttl_minutes} минут и подходит только для одного входа.\n"
        "Если вы не запрашивали вход, просто не обращайте внимания на это письмо."
    )
    html = f"""<!doctype html>
<html lang="ru"><body style="margin:0;padding:24px;background:#121826;font-family:Arial,sans-serif;color:#ffffff">
  <div style="max-width:420px;margin:0 auto;background:#1B2333;border-radius:16px;padding:28px">
    <div style="font-size:22px;font-weight:bold;margin-bottom:12px">Вход в vibe-games</div>
    <div style="color:#AEB8CC;margin-bottom:20px">Введите этот код на странице входа:</div>
    <div style="font-size:40px;font-weight:bold;letter-spacing:8px;color:#FFC83D;margin-bottom:20px">{code}</div>
    <div style="color:#AEB8CC;font-size:14px;line-height:1.5">
      Код действует {ttl_minutes} минут и подходит только для одного входа.<br>
      Если вы не запрашивали вход, просто не обращайте внимания на это письмо.
    </div>
  </div>
</body></html>"""
    return subject, text, html


class SmtpMailer:
    def __init__(self, settings: Settings):
        self.settings = settings

    def send_code(self, email: str, code: str, ttl_minutes: int) -> None:
        s = self.settings
        subject, text, html = render_email(code, ttl_minutes)
        message = EmailMessage()
        message["Subject"] = subject
        message["From"] = f"{s.mail_from_name} <{s.mail_from_email}>"
        message["To"] = email
        message.set_content(text)
        message.add_alternative(html, subtype="html")
        try:
            if s.smtp_security == "ssl":
                server = smtplib.SMTP_SSL(s.smtp_host, s.smtp_port, timeout=15, context=ssl.create_default_context())
            else:
                server = smtplib.SMTP(s.smtp_host, s.smtp_port, timeout=15)
            with server:
                if s.smtp_security == "starttls":
                    server.starttls(context=ssl.create_default_context())
                if s.smtp_user:
                    server.login(s.smtp_user, s.smtp_password)
                server.send_message(message)
        except (OSError, smtplib.SMTPException) as error:
            raise MailError(str(error)) from error


class BrevoMailer:
    def __init__(self, settings: Settings, client: httpx.Client | None = None):
        if not settings.brevo_api_key:
            raise RuntimeError("MAIL_BACKEND=brevo, но BREVO_API_KEY не задан.")
        self.settings = settings
        self.client = client or httpx.Client(timeout=15)

    def send_code(self, email: str, code: str, ttl_minutes: int) -> None:
        s = self.settings
        subject, text, html = render_email(code, ttl_minutes)
        payload = {
            "sender": {"email": s.mail_from_email, "name": s.mail_from_name},
            "to": [{"email": email}],
            "subject": subject,
            "textContent": text,
            "htmlContent": html,
        }
        headers = {"api-key": s.brevo_api_key, "accept": "application/json", "content-type": "application/json"}
        try:
            response = self.client.post(BREVO_URL, json=payload, headers=headers)
        except httpx.HTTPError as error:
            raise MailError(str(error)) from error
        if response.status_code >= 300:
            raise MailError(f"Brevo {response.status_code}: {response.text[:300]}")


class AppsScriptMailer:
    """Письмо уходит из Gmail владельца через Google Apps Script (backend/apps-script/Code.gs), вызов по HTTPS.

    Подходит для хостингов с закрытыми SMTP-портами, например бесплатного Render. Текст письма собирает сам скрипт,
    бэкенд передаёт только адрес, код и срок, а секрет не даёт пользоваться скриптом посторонним.
    """

    def __init__(self, settings: Settings, client: httpx.Client | None = None):
        if not settings.apps_script_url or not settings.apps_script_secret:
            raise RuntimeError("MAIL_BACKEND=apps_script, но APPS_SCRIPT_URL или APPS_SCRIPT_SECRET не заданы.")
        self.settings = settings
        # Google отвечает перенаправлением на страницу с результатом, поэтому по перенаправлениям нужно идти.
        self.client = client or httpx.Client(timeout=20, follow_redirects=True)

    def send_code(self, email: str, code: str, ttl_minutes: int) -> None:
        payload = {"secret": self.settings.apps_script_secret, "to": email, "code": code, "minutes": ttl_minutes}
        try:
            response = self.client.post(self.settings.apps_script_url, json=payload)
        except httpx.HTTPError as error:
            raise MailError(str(error)) from error
        try:
            data = response.json()
        except ValueError:
            raise MailError(f"Apps Script {response.status_code}: {response.text[:200]}")
        if not data.get("ok"):
            raise MailError(f"Apps Script: {data.get('error', 'unknown error')}")


def build_mailer(settings: Settings) -> Mailer:
    if settings.mail_backend == "apps_script":
        return AppsScriptMailer(settings)
    if settings.mail_backend == "brevo":
        return BrevoMailer(settings)
    if settings.mail_backend == "smtp":
        return SmtpMailer(settings)
    raise RuntimeError(f"Неизвестный MAIL_BACKEND: {settings.mail_backend}. Допустимо: apps_script, brevo, smtp.")
