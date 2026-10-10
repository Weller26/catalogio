const itemsUrl = "/api/v1/items";
const references = {
    type: {
        url: "/api/v1/item-types",
        translations: { Movie: "Фильм", Series: "Сериал", Game: "Игра", Book: "Книга", Other: "Другое" },
        filterLabel: "Все типы",
        formLabel: "Без типа",
        title: "Мои типы",
        manageButtonId: "manage-types-button",
        empty: "У вас нет созданных типов",
        createPrompt: "Введите название нового типа записи:",
        loadError: "Не удалось загрузить типы.",
        createError: "Не удалось создать тип.",
        deleteError: "Не удалось удалить тип.",
        entries: []
    },
    status: {
        url: "/api/v1/item-statuses",
        translations: {
            Planned: "Запланировано",
            "In progress": "В процессе",
            Completed: "Завершено",
            Dropped: "Брошено"
        },
        filterLabel: "Все статусы",
        formLabel: "Без статуса",
        title: "Мои статусы",
        manageButtonId: "manage-statuses-button",
        empty: "У вас нет созданных статусов",
        createPrompt: "Введите название нового статуса:",
        loadError: "Не удалось загрузить статусы.",
        createError: "Не удалось создать статус.",
        deleteError: "Не удалось удалить статус.",
        entries: []
    }
};
const itemFields = ["title", "description", "status", "type", "rating", "notes"];
let items = [];

const byId = id => document.getElementById(id);

function element(tag, className, text) {
    const node = document.createElement(tag);
    node.className = className;
    if (text !== undefined) node.textContent = text;
    return node;
}

function showError(message) {
    byId("error-message").textContent = message;
}

document.addEventListener("DOMContentLoaded", async () => {
    const { response, data } = await apiJson("/api/v1/me");
    if (!response.ok || typeof data?.email !== "string") {
        showError(data?.error || "Не удалось загрузить профиль.");
        return;
    }

    byId("user-email").textContent = data.email;
    byId("add-item-button").addEventListener("click", () => openItemModal());
    byId("logout-button").addEventListener("click", logout);
    byId("close-modal-button").addEventListener("click", closeItemModal);
    byId("cancel-button").addEventListener("click", closeItemModal);
    byId("item-form").addEventListener("submit", saveItem);
    byId("search-input").addEventListener("input", renderItems);
    byId("status-filter").addEventListener("change", renderItems);
    byId("type-filter").addEventListener("change", renderItems);
    byId("close-manage-modal-button").addEventListener("click", () => {
        byId("manage-modal").classList.add("hidden");
    });

    for (const kind of Object.keys(references)) {
        byId("add-" + kind + "-button").addEventListener("click", () => createReference(kind));
        byId(references[kind].manageButtonId).addEventListener("click", () => openManageModal(kind));
    }

    await Promise.all([loadReferences("type"), loadReferences("status")]);
    await loadItems();
});

async function loadItems() {
    const { response, data } = await apiJson(itemsUrl);
    if (!response.ok || !Array.isArray(data)) {
        showError(data?.error || "Не удалось загрузить каталог.");
        return;
    }
    items = data;
    renderItems();
}

function renderItems() {
    const search = byId("search-input").value.trim().toLowerCase();
    const type = byId("type-filter").value;
    const status = byId("status-filter").value;
    const visible = items.filter(item =>
        item.title.toLowerCase().includes(search) &&
        (!type || item.type_id === type) &&
        (!status || item.status_id === status)
    );

    const list = byId("items-list");
    list.replaceChildren();
    byId("empty-message").classList.toggle("hidden", visible.length !== 0);
    for (const item of visible) {
        list.append(createItemCard(item));
    }
}

function referenceLabel(entry, reference) {
    return !entry.user_id && Object.hasOwn(reference.translations, entry.name)
        ? reference.translations[entry.name]
        : entry.name;
}

function createItemCard(item) {
    const card = element("article", "item-card");
    const header = element("div", "item-header");
    header.append(element("h2", "item-title", item.title));
    card.append(header);
    if (item.description) card.append(element("p", "item-description", item.description));

    const meta = element("div", "item-meta");
    const type = references.type.entries.find(entry => entry.id === item.type_id);
    if (type) meta.append(element("span", "item-type", referenceLabel(type, references.type)));
    const status = references.status.entries.find(entry => entry.id === item.status_id);
    if (status) meta.append(element("span", "status", referenceLabel(status, references.status)));
    if (item.rating != null) meta.append(element("span", "rating", "★ " + item.rating + "/10"));
    card.append(meta);

    if (item.notes) card.append(element("p", "item-notes", item.notes));

    const actions = element("div", "item-actions");
    const edit = element("button", "", "Изменить");
    edit.type = "button";
    edit.addEventListener("click", () => openItemModal(item));
    const remove = element("button", "delete-button", "Удалить");
    remove.type = "button";
    remove.addEventListener("click", () => deleteItem(item.id));
    actions.append(edit, remove);
    card.append(actions);
    return card;
}

function openItemModal(item) {
    byId("modal-title").textContent = item ? "Редактировать запись" : "Добавить в каталог";
    byId("item-id").value = item?.id ?? "";
    for (const field of itemFields) {
        const property = field === "type" || field === "status" ? field + "_id" : field;
        byId("item-" + field).value = item?.[property] ?? "";
    }
    byId("item-error-message").textContent = "";
    byId("item-modal").classList.remove("hidden");
    byId("item-title").focus();
}

function closeItemModal() {
    byId("item-modal").classList.add("hidden");
}

async function saveItem(event) {
    event.preventDefault();
    showError("");
    const error = byId("item-error-message");
    error.textContent = "";
    const id = byId("item-id").value;
    const rating = byId("item-rating").value;
    const payload = {
        title: byId("item-title").value.trim(),
        description: byId("item-description").value.trim() || null,
        status_id: byId("item-status").value || null,
        type_id: byId("item-type").value || null,
        rating: rating === "" ? null : Number(rating),
        notes: byId("item-notes").value.trim() || null
    };
    const button = event.currentTarget.querySelector('button[type="submit"]');
    button.disabled = true;

    try {
        const { response, data } = await apiJson(id ? itemsUrl + "/" + id : itemsUrl, {
            method: id ? "PUT" : "POST",
            body: JSON.stringify(payload)
        });
        if (!response.ok) {
            error.textContent = data?.error || "Не удалось сохранить запись.";
            return;
        }

        closeItemModal();
        await loadItems();
    } finally {
        button.disabled = false;
    }
}

async function deleteItem(id) {
    if (!window.confirm("Удалить эту запись?")) return;
    showError("");
    const { response, data } = await apiJson(itemsUrl + "/" + id, { method: "DELETE" });
    if (!response.ok) {
        showError(data?.error || "Не удалось удалить запись.");
        return;
    }
    await loadItems();
}

async function loadReferences(kind) {
    const reference = references[kind];
    const { response, data } = await apiJson(reference.url);
    if (!response.ok || !Array.isArray(data)) {
        showError(data?.error || reference.loadError);
        return false;
    }

    reference.entries = data;
    fillSelect(byId(kind + "-filter"), reference.filterLabel, reference);
    fillSelect(byId("item-" + kind), reference.formLabel, reference);
    return true;
}

function fillSelect(select, label, reference) {
    const previous = select.value;
    select.replaceChildren(new Option(label, ""));
    for (const entry of reference.entries) {
        select.add(new Option(referenceLabel(entry, reference), entry.id));
    }
    select.value = reference.entries.some(entry => entry.id === previous) ? previous : "";
}

function openManageModal(kind) {
    const reference = references[kind];
    const entries = reference.entries.filter(entry => entry.user_id);
    const list = byId("manage-items-list");
    byId("manage-modal-title").textContent = reference.title;
    list.replaceChildren();
    if (!entries.length) list.append(element("li", "empty-message", reference.empty));

    for (const entry of entries) {
        const row = element("li", "manage-list-item");
        const label = element("span", "", entry.name);
        const button = element("button", "button-delete-small", "Удалить");
        button.type = "button";
        button.addEventListener("click", () => deleteReference(kind, entry));
        row.append(label, button);
        list.append(row);
    }
    byId("manage-modal").classList.remove("hidden");
}

async function createReference(kind) {
    const reference = references[kind];
    const name = window.prompt(reference.createPrompt)?.trim();
    if (!name) return;

    const { response, data } = await apiJson(reference.url, {
        method: "POST",
        body: JSON.stringify({ name })
    });
    if (!response.ok) {
        window.alert(data?.error || reference.createError);
        return;
    }
    if (await loadReferences(kind) && data?.id) byId("item-" + kind).value = data.id;
}

async function deleteReference(kind, entry) {
    if (!window.confirm('Удалить «' + entry.name + '»? Связь с записями будет удалена.')) return;
    const reference = references[kind];
    const { response, data } = await apiJson(reference.url + "/" + entry.id, { method: "DELETE" });
    if (!response.ok) {
        window.alert(data?.error || reference.deleteError);
        return;
    }
    if (!await loadReferences(kind)) return;
    await loadItems();
    openManageModal(kind);
}

async function logout() {
    const { response, data } = await apiJson("/api/v1/auth/logout", { method: "POST" }, false);
    if (!response.ok) {
        showError(data?.error || "Не удалось выйти из аккаунта.");
        return;
    }
    setAccessToken(null);
    window.location.replace("/");
}
