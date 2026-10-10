document.addEventListener("DOMContentLoaded", () => {
    const loginForm = document.getElementById("login-form");
    const form = loginForm ?? document.getElementById("register-form");
    if (!form) return;

    const errorMessage = document.getElementById("error-message");
    const submitButton = form.querySelector('button[type="submit"]');

    form.addEventListener("submit", async event => {
        event.preventDefault();
        errorMessage.textContent = "";
        submitButton.disabled = true;

        try {
            const email = form.elements.namedItem("email").value.trim();
            const password = form.elements.namedItem("password").value;
            const url = loginForm ? "/api/v1/auth/login" : "/api/v1/auth/register";
            const { response, data } = await apiJson(url, {
                method: "POST",
                body: JSON.stringify({ email, password })
            }, false);

            if (!response.ok) {
                const fallback = loginForm ? "Не удалось войти." : "Не удалось создать аккаунт.";
                errorMessage.textContent = loginForm && response.status === 401
                    ? "Неверный email или пароль."
                    : data?.error || fallback;
                return;
            }

            if (loginForm) {
                const token = data?.access_token;
                if (typeof token !== "string" || !token) {
                    errorMessage.textContent = "Не удалось войти.";
                    return;
                }
                setAccessToken(token);
            }

            window.location.assign(loginForm ? "/catalog" : "/");
        } finally {
            submitButton.disabled = false;
        }
    });
});
