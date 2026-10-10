let accessToken = localStorage.getItem("accessToken");
let pendingRefresh = null;

function setAccessToken(token) {
    accessToken = token;
    if (token) {
        localStorage.setItem("accessToken", token);
    } else {
        localStorage.removeItem("accessToken");
    }
}

async function refreshAccessToken() {
    const result = await apiJson("/api/v1/auth/refresh", { method: "POST" }, false);
    if (result.response.ok) {
        const token = result.data?.access_token;
        if (typeof token !== "string" || !token) {
            return { response: Response.error(), data: { error: "Не удалось обновить сессию." } };
        }

        setAccessToken(token);
    } else if (result.response.status === 401) {
        setAccessToken(null);
        window.location.replace("/");
    }

    return result;
}

async function apiJson(url, options = {}, retry = true) {
    const requestToken = accessToken;
    const headers = new Headers(options.headers);
    if (requestToken) {
        headers.set("Authorization", `Bearer ${requestToken}`);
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

    if (response.status === 401 && retry) {
        if (!accessToken || accessToken === requestToken) {
            pendingRefresh ??= refreshAccessToken().finally(() => { pendingRefresh = null; });
            const refresh = await pendingRefresh;
            if (!refresh.response.ok) {
                return refresh;
            }
        }

        return apiJson(url, options, false);
    }

    return { response, data: await response.json().catch(() => null) };
}
