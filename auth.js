// Вход по коду из письма: запрос кода, проверка, пара токенов, обновление сессии и выход.
// Refresh-токен лежит в localStorage и общий для всех вкладок, access-токен в sessionStorage до конца своего срока.
(function () {
  const config = window.VIBE_CONFIG || {};
  const apiBase = String(config.apiBase || "").replace(/\/$/, "");
  const REFRESH_KEY = "vibe.refresh";
  const ACCESS_KEY = "vibe.access";
  const EMAIL_KEY = "vibe.email";

  class ApiError extends Error {
    constructor(status, message, code, retryAfter) {
      super(message);
      this.status = status;
      this.code = code || "";
      this.retryAfter = retryAfter || 0;
    }
  }

  // Бесплатный сервер засыпает без запросов, и первый запрос будит его до минуты: об этом стоит сказать.
  let slowListener = null;
  function onSlowRequest(listener) {
    slowListener = listener;
  }

  async function call(path, { method = "GET", body, token } = {}) {
    const headers = {};
    if (body !== undefined) headers["Content-Type"] = "application/json";
    if (token) headers.Authorization = "Bearer " + token;
    const slowTimer = setTimeout(() => slowListener && slowListener(true), 3500);
    let response;
    try {
      response = await fetch(apiBase + path, { method, headers, body: body === undefined ? undefined : JSON.stringify(body) });
    } catch (error) {
      throw new ApiError(0, "Сервер входа недоступен. Проверьте интернет и попробуйте ещё раз.", "network");
    } finally {
      clearTimeout(slowTimer);
      if (slowListener) slowListener(false);
    }
    if (response.status === 204) return null;
    const data = await response.json().catch(() => ({}));
    if (!response.ok) {
      const detail = data.detail;
      if (typeof detail === "string") throw new ApiError(response.status, detail);
      if (Array.isArray(detail)) throw new ApiError(response.status, "Проверьте, что email и код введены верно.", "validation");
      throw new ApiError(response.status, (detail && detail.message) || "Ошибка сервера " + response.status, detail && detail.code, detail && detail.retry_after);
    }
    return data;
  }

  function saveTokens(data) {
    localStorage.setItem(REFRESH_KEY, data.refresh_token);
    sessionStorage.setItem(ACCESS_KEY, JSON.stringify({ token: data.access_token, expiresAt: Date.now() + (data.expires_in - 30) * 1000 }));
    if (data.user) localStorage.setItem(EMAIL_KEY, data.user.email);
  }

  function clearTokens() {
    localStorage.removeItem(REFRESH_KEY);
    localStorage.removeItem(EMAIL_KEY);
    sessionStorage.removeItem(ACCESS_KEY);
  }

  function hasSession() {
    return Boolean(localStorage.getItem(REFRESH_KEY));
  }

  function storedEmail() {
    return localStorage.getItem(EMAIL_KEY) || "";
  }

  function requestCode(email) {
    return call("/auth/request-code", { method: "POST", body: { email } });
  }

  async function verify(email, code) {
    const data = await call("/auth/verify", { method: "POST", body: { email, code } });
    saveTokens(data);
    return data;
  }

  // Одно обновление на все одновременные запросы. Если другая вкладка уже обновила токен, берём её новый.
  let refreshing = null;
  function refresh() {
    if (refreshing) return refreshing;
    const used = localStorage.getItem(REFRESH_KEY);
    if (!used) return Promise.reject(new ApiError(401, "Нужно войти.", "no_session"));
    refreshing = call("/auth/refresh", { method: "POST", body: { refresh_token: used } })
      .then((data) => {
        saveTokens(data);
        return data;
      })
      .catch((error) => {
        const current = localStorage.getItem(REFRESH_KEY);
        if (error.status === 401 && current && current !== used) {
          refreshing = null;
          return refresh();
        }
        if (error.status === 401) clearTokens();
        throw error;
      })
      .finally(() => {
        refreshing = null;
      });
    return refreshing;
  }

  async function accessToken() {
    const stored = JSON.parse(sessionStorage.getItem(ACCESS_KEY) || "null");
    if (stored && stored.expiresAt > Date.now()) return stored.token;
    return (await refresh()).access_token;
  }

  // Запрос к защищённому API: при истёкшем access-токене один раз обновляет сессию и повторяет.
  async function authorized(path, options = {}) {
    try {
      return await call(path, { ...options, token: await accessToken() });
    } catch (error) {
      if (error.status !== 401) throw error;
      sessionStorage.removeItem(ACCESS_KEY);
      return call(path, { ...options, token: (await refresh()).access_token });
    }
  }

  function me() {
    return authorized("/api/me");
  }

  async function logout() {
    const token = localStorage.getItem(REFRESH_KEY);
    clearTokens();
    if (!token) return;
    try {
      await call("/auth/logout", { method: "POST", body: { refresh_token: token } });
    } catch (error) {
      // Локально мы уже вышли; если сервер недоступен, сессия истечёт сама.
    }
  }

  // Для страниц игр: пускает дальше только с действующей сессией, иначе отправляет на страницу входа.
  async function requireSession(loginUrl) {
    const goLogin = () => {
      const next = encodeURIComponent(location.pathname + location.search);
      location.replace(loginUrl + "?next=" + next);
      return new Promise(() => {});
    };
    if (!hasSession()) return goLogin();
    try {
      return await me();
    } catch (error) {
      if (error.status === 401) {
        clearTokens();
        return goLogin();
      }
      throw error;
    }
  }

  window.VibeAuth = { ApiError, requestCode, verify, refresh, me, logout, hasSession, storedEmail, requireSession, onSlowRequest };
})();
