let accessToken = localStorage.getItem("accessToken");
let pendingRefresh = null;
let sessionEnded = false;

function setAccessToken(token) {
    accessToken = token;
    if (token) {
        localStorage.setItem("accessToken", token);
    } else {
        localStorage.removeItem("accessToken");
    }
}

function tokenUser(token) {
    if (!token) return null;

    try {
        const payload = token.split(".")[1].replace(/-/g, "+").replace(/_/g, "/");
        const { sub } = JSON.parse(atob(payload));
        return typeof sub === "string" && sub ? sub : null;
    } catch {
        return null;
    }
}

function isCurrentSession() {
    const storedToken = localStorage.getItem("accessToken");
    const user = tokenUser(accessToken);
    return !sessionEnded && (storedToken === accessToken || (user !== null && user === tokenUser(storedToken)));
}

function endSession() {
    if (!sessionEnded) {
        sessionEnded = true;
        accessToken = null;
        window.location.replace("/");
    }
    return { response: Response.error(), data: { error: "Сессия изменилась. Войдите снова." } };
}

if (document.getElementById("items-list")) {
    window.addEventListener("storage", event => {
        if (event.storageArea !== localStorage || (event.key !== "accessToken" && event.key !== null)) return;
        if (!isCurrentSession()) {
            endSession();
            return;
        }
        accessToken = localStorage.getItem("accessToken");
    });
}

async function refreshAccessToken(expectedUser) {
    const result = await sendJson("/api/v1/auth/refresh", { method: "POST" });
    if (!isCurrentSession() || (expectedUser !== null && tokenUser(accessToken) !== expectedUser)) {
        return endSession();
    }

    if (result.response.ok) {
        const token = result.data?.access_token;
        const user = tokenUser(token);
        if (!user) {
            return { response: Response.error(), data: { error: "Не удалось обновить сессию." } };
        }
        if (expectedUser !== null && user !== expectedUser) return endSession();

        setAccessToken(token);
    } else if (result.response.status === 401) {
        setAccessToken(null);
        endSession();
    }

    return result;
}

async function sendJson(url, options, token) {
    const headers = new Headers(options.headers);
    if (token) {
        headers.set("Authorization", `Bearer ${token}`);
    }
    if (options.body && !headers.has("Content-Type")) {
        headers.set("Content-Type", "application/json");
    }

    let response;
    try {
        response = await fetch(url, { ...options, headers, credentials: "same-origin" });
    } catch {
        return { response: Response.error(), data: { error: "Не удалось связаться с сервером." } };
    }

    return { response, data: await response.json().catch(() => null) };
}

async function apiJson(url, options = {}, retry = true) {
    const requestToken = accessToken;
    const requestUser = tokenUser(requestToken);
    const checkSession = retry || url === "/api/v1/auth/logout";
    const method = (options.method ?? "GET").toUpperCase();
    if (checkSession && !isCurrentSession()) return endSession();
    if (retry && !requestUser && method !== "GET" && method !== "HEAD") return endSession();

    const result = await sendJson(url, options, requestToken);
    if (checkSession && !isCurrentSession()) return endSession();
    if (!retry || result.response.status !== 401) return result;

    if (!accessToken || accessToken === requestToken) {
        pendingRefresh ??= refreshAccessToken(requestUser).finally(() => { pendingRefresh = null; });
        const refresh = await pendingRefresh;
        if (!refresh.response.ok) return refresh;
    }

    const retryUser = tokenUser(accessToken);
    if (!isCurrentSession() || !retryUser || (requestUser !== null && retryUser !== requestUser)) {
        return endSession();
    }
    return sendJson(url, options, accessToken);
}
