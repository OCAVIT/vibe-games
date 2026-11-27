// Отправка письма с кодом входа vibe-games из Gmail владельца скрипта.
// Бэкенд вызывает этот скрипт по HTTPS (MAIL_BACKEND=apps_script), поэтому SMTP-порты хостинга не нужны.
//
// Установка:
//   1. https://script.google.com → «Новый проект», вставить этот файл вместо содержимого Code.gs.
//   2. «Настройки проекта» → «Свойства скрипта» → добавить SECRET: длинная случайная строка,
//      та же, что в переменной APPS_SCRIPT_SECRET у бэкенда.
//   3. «Начать развёртывание» → «Новое развёртывание» → тип «Веб-приложение»,
//      «Запуск от имени»: я, «У кого есть доступ»: все. Разрешить доступ к почте.
//   4. Адрес веб-приложения (…/exec) записать в APPS_SCRIPT_URL у бэкенда.
//
// Скрипт сам собирает письмо из адреса и кода: даже зная секрет, через него нельзя отправить произвольный текст.

function doPost(e) {
  var secret = PropertiesService.getScriptProperties().getProperty('SECRET');
  var data;
  try {
    data = JSON.parse(e.postData.contents);
  } catch (error) {
    return reply({ ok: false, error: 'bad_json' });
  }
  if (!secret || data.secret !== secret) return reply({ ok: false, error: 'forbidden' });

  var to = String(data.to || '');
  var code = String(data.code || '');
  var minutes = Math.max(1, Math.min(60, Number(data.minutes) || 10));
  if (!/^\d{6}$/.test(code) || !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(to)) return reply({ ok: false, error: 'bad_input' });

  MailApp.sendEmail({
    to: to,
    name: 'vibe-games',
    subject: 'Код для входа в vibe-games: ' + code,
    body: 'Ваш код для входа в vibe-games: ' + code + '\n\n' +
      'Код действует ' + minutes + ' минут и подходит только для одного входа.\n' +
      'Если вы не запрашивали вход, просто не обращайте внимания на это письмо.',
    htmlBody:
      '<div style="margin:0;padding:24px;background:#121826;font-family:Arial,sans-serif;color:#ffffff">' +
      '<div style="max-width:420px;margin:0 auto;background:#1B2333;border-radius:16px;padding:28px">' +
      '<div style="font-size:22px;font-weight:bold;margin-bottom:12px">Вход в vibe-games</div>' +
      '<div style="color:#AEB8CC;margin-bottom:20px">Введите этот код на странице входа:</div>' +
      '<div style="font-size:40px;font-weight:bold;letter-spacing:8px;color:#FFC83D;margin-bottom:20px">' + code + '</div>' +
      '<div style="color:#AEB8CC;font-size:14px;line-height:1.5">' +
      'Код действует ' + minutes + ' минут и подходит только для одного входа.<br>' +
      'Если вы не запрашивали вход, просто не обращайте внимания на это письмо.' +
      '</div></div></div>'
  });
  return reply({ ok: true, remaining: MailApp.getRemainingDailyQuota() });
}

function reply(value) {
  return ContentService.createTextOutput(JSON.stringify(value)).setMimeType(ContentService.MimeType.JSON);
}
