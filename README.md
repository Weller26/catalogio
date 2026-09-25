# Catalogio

Catalogio — личный каталог фильмов, сериалов, книг и игр. Проект использует ASP.NET Core на .NET 10, EF Core и PostgreSQL.

## Локальный запуск

Потребуются .NET SDK 10, Docker Compose и OpenSSL. Команды выполняются из корня проекта.

При первом запуске сгенерируйте пароль. Для повторного запуска с тем же томом PostgreSQL используйте тот же пароль.

```bash
export CATALOGIO_DB_PASSWORD="$(openssl rand -hex 24)"
```

Запустите базу и примените SQL-миграции.

```bash
docker compose up -d --wait postgres
docker compose run --rm migrate
```

После успешной миграции задайте строку подключения и запустите API.

```bash
export ConnectionStrings__Catalogio="Host=127.0.0.1;Port=${CATALOGIO_DB_PORT:-5432};Database=catalogio;Username=catalogio;Password=${CATALOGIO_DB_PASSWORD}"
ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS=http://localhost:5080 \
  dotnet run --project src/Catalogio.Api --no-launch-profile
```

Описание OpenAPI доступно по [локальному адресу](http://localhost:5080/openapi/v1.json). Если порт PostgreSQL занят, задайте `CATALOGIO_DB_PORT` до запуска Compose и формирования строки подключения.

## Схема базы

Миграции в [migrations/](migrations/) создают таблицы пользователей, refresh-токенов, записей, типов и статусов. Версия схемы хранится в `schema_migrations`. Применяйте миграции командой `docker compose run --rm migrate` при создании базы и после добавления новой версии схемы.

EF Core использует эту схему через [CatalogioDbContext](src/Catalogio.Api/Data/CatalogioDbContext.cs). Приложение получает строку подключения из `ConnectionStrings__Catalogio`. Остановка через `docker compose down` сохраняет данные в именованном томе.
