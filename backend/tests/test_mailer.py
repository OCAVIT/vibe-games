"""Отправка писем без сети: HTTP-ответы Apps Script и Brevo подставляет httpx.MockTransport."""

import json
from dataclasses import replace

import httpx
import pytest

from app.config import Settings
from app.mailer import AppsScriptMailer, BrevoMailer, MailError, build_mailer, render_email

BASE = Settings(
    secret_key="test-secret-key-0123456789",
    apps_script_url="https://script.google.com/macros/s/test/exec",
    apps_script_secret="shared-secret-for-the-script",
    brevo_api_key="xkeysib-test",
    mail_from_email="sender@example.com",
)


def client(handler):
    return httpx.Client(transport=httpx.MockTransport(handler), follow_redirects=True)


def test_apps_script_receives_only_address_code_and_lifetime():
    seen = {}

    def handler(request):
        seen.update(json.loads(request.content))
        return httpx.Response(200, json={"ok": True, "remaining": 99})

    AppsScriptMailer(BASE, client(handler)).send_code("player@example.com", "123456", 10)
    assert seen == {"secret": BASE.apps_script_secret, "to": "player@example.com", "code": "123456", "minutes": 10}


def test_apps_script_follows_the_google_redirect():
    # Веб-приложение Apps Script отвечает 302 на script.googleusercontent.com, результат лежит там.
    def handler(request):
        if request.url.host == "script.google.com":
            return httpx.Response(302, headers={"Location": "https://script.googleusercontent.com/macros/echo?user_content_key=1"})
        return httpx.Response(200, json={"ok": True})

    AppsScriptMailer(BASE, client(handler)).send_code("player@example.com", "123456", 10)


@pytest.mark.parametrize("response", [
    httpx.Response(200, json={"ok": False, "error": "forbidden"}),
    httpx.Response(200, text="<html>Sign in</html>"),
    httpx.Response(500, text="Internal error"),
])
def test_apps_script_failures_become_mail_errors(response):
    with pytest.raises(MailError):
        AppsScriptMailer(BASE, client(lambda request: response)).send_code("player@example.com", "123456", 10)


def test_brevo_request_and_failure():
    seen = {}

    def handler(request):
        seen["key"] = request.headers["api-key"]
        seen["body"] = json.loads(request.content)
        return httpx.Response(201, json={"messageId": "x"})

    BrevoMailer(BASE, client(handler)).send_code("player@example.com", "654321", 10)
    assert seen["key"] == "xkeysib-test"
    assert seen["body"]["to"] == [{"email": "player@example.com"}]
    assert "654321" in seen["body"]["subject"]

    with pytest.raises(MailError):
        BrevoMailer(BASE, client(lambda request: httpx.Response(401, text="unauthorized"))).send_code("a@example.com", "1", 10)


def test_mailer_settings_are_checked_at_start():
    with pytest.raises(RuntimeError):
        build_mailer(replace(BASE, mail_backend="apps_script", apps_script_url=""))
    with pytest.raises(RuntimeError):
        build_mailer(replace(BASE, mail_backend="brevo", brevo_api_key=""))
    with pytest.raises(RuntimeError):
        build_mailer(replace(BASE, mail_backend="pigeon"))
    assert isinstance(build_mailer(replace(BASE, mail_backend="apps_script")), AppsScriptMailer)


def test_email_text_has_the_code_and_its_lifetime():
    subject, text, html = render_email("123456", 10)
    assert "123456" in subject and "123456" in text and "123456" in html
    assert "10 минут" in text
