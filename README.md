# Catalogio

Catalogio — личный каталог фильмов, сериалов, книг и игр. Проект использует ASP.NET Core на .NET 10, EF Core и PostgreSQL.

## Локальный запуск

Потребуются .NET SDK 10, Docker Compose и OpenSSL. Команды выполняются из корня проекта.

Локальные настройки хранятся в `.env` в корне проекта. Используйте однострочные записи `ИМЯ=значение` и отдельные строки для комментариев. Если файла ещё нет, создайте его по `.env.example`. Задайте `CATALOGIO_DB_PASSWORD` и `JWT_SECRET`. Для генерации значений можно использовать `openssl rand -hex 32`. Для существующего тома используйте пароль, установленный при создании базы.

В `Development` API использует тот же пароль и порт, что и Docker Compose. API подключается к `127.0.0.1` как пользователь `catalogio` к базе `catalogio`. Если порт `5432` занят, задайте `CATALOGIO_DB_PORT`, например `55432`.

Запустите базу и примените SQL-миграции.

```bash
docker compose up -d --wait postgres
docker compose run --rm migrate
```

После успешной миграции запустите API. В окружении `Development` приложение автоматически загружает ближайший `.env` и сохраняет значения одноимённых переменных, уже заданных в окружении. Ключ подписи берётся из `Authentication__SigningKey` или `JWT_SECRET` и должен занимать не менее 32 байт UTF-8.

```bash
ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS=http://localhost:5080 \
  dotnet run --project src/Catalogio.Api --no-launch-profile
```

Откройте [Catalogio](http://localhost:5080), зарегистрируйтесь и войдите в каталог. [Описание OpenAPI](http://localhost:5080/openapi/v1.json)

## Minikube

Потребуются запущенный Docker, Minikube, `kubectl` и OpenSSL. Из корня проекта запустите развёртывание в профиль `minikube`.

```bash
bash scripts/deploy-minikube.sh
```

Скрипт собирает и загружает в Minikube образ `catalogio-dotnet-app:local`. Затем `apply-manifests.sh` запускает PostgreSQL с постоянным томом, применяет SQL-миграции и манифест приложения в namespace `catalogio-dotnet`. Пароль базы и ключ JWT создаются в Kubernetes Secret при первом запуске. Повторный запуск использует тот же Secret и том. Для Minikube настройки из локального `.env` не требуются.

После готовности приложения `deploy-minikube.sh` запускает `port-forward.sh` в фоне и освобождает терминал. Откройте [Catalogio](http://localhost:8080) через Service. Проверки состояния доступны на локальном порту `8081`, который пробрасывается напрямую к Deployment на порт контейнера `8080`. Скрипт выводит каталог логов и команду `kill` для остановки обоих пробросов.

После остановки предыдущих пробросов запустите их снова следующей командой.

```bash
bash scripts/port-forward.sh
```

Чтобы применить манифесты отдельно, сначала загрузите образ `catalogio-dotnet-app:local` в Minikube. Затем выполните следующую команду.

```bash
bash scripts/apply-manifests.sh
```

Проверьте приложение и его соединение с базой.

```bash
curl -fsS -o /dev/null -w '%{http_code}\n' http://127.0.0.1:8080/
curl -fsS http://127.0.0.1:8081/healthz
curl -fsS http://127.0.0.1:8081/readyz
```

Ожидаемые ответы — `200`, `ok` и `ready`. Развёртывание рассчитано на локальный HTTP через port-forward и запускает API в режиме `Development`.

## Схема базы

Миграции в [migrations/](migrations/) создают таблицы пользователей, refresh-токенов, записей, типов и статусов. Версия схемы хранится в `schema_migrations`. Применяйте миграции командой `docker compose run --rm migrate` при создании базы и после добавления новой версии схемы.

EF Core использует эту схему через [CatalogioDbContext](src/Catalogio.Api/Data/CatalogioDbContext.cs). Для подключения к другой базе задайте `ConnectionStrings__Catalogio`. Явная строка подключения имеет приоритет над локальной настройкой. Остановка через `docker compose down` сохраняет данные в именованном томе.

## Аутентификация

API поддерживает регистрацию, вход, обновление сессии, выход и получение текущего пользователя по `GET /api/v1/me`. Примеры запросов есть в [Catalogio.Api.http](src/Catalogio.Api/Catalogio.Api.http).

Access-токен действует 15 минут и передаётся в `Authorization: Bearer <token>`. Refresh-токен действует 7 дней, передаётся в HttpOnly-cookie и удаляется из базы при выходе. На локальном HTTP cookie работает в окружении `Development`. В остальных окружениях cookie требует HTTPS.
