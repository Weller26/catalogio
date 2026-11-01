# Catalogio

Catalogio — личный каталог фильмов, сериалов, книг и игр. Проект использует ASP.NET Core на .NET 10, EF Core и PostgreSQL. Развёртывание в Minikube включает сбор метрик и логов, дашборд Grafana и алёрты.

## Локальный запуск

Скопируйте пример в `.env` и задайте `DB_PASSWORD` и `JWT_SECRET`. Ключ JWT должен занимать не менее 32 байт UTF-8. Для генерации значений подойдёт `openssl rand -hex 32`.

```bash
docker compose up -d --build
```

Откройте [Catalogio](http://localhost:8080). PostgreSQL, SQL-миграции и приложение запускаются в этом порядке. Для локального запуска API из IDE сначала запустите PostgreSQL и миграции через Compose. Приложение считывает ближайший `.env` в режиме `Development`. Порт PostgreSQL на хосте задаётся через `DB_PORT`, порт веб-интерфейса через `HOST_PORT`.

## Minikube

Потребуются Docker, Minikube, `kubectl`, Helm и `envsubst`. Заполните в `.env` значения из примера. Для PostgreSQL используется `DB_PASSWORD`, для JWT — `JWT_SECRET`, для входа в Grafana под пользователем `admin` — `GRAFANA_ADMIN_PASSWORD`. Для уведомлений задайте `TELEGRAM_BOT_TOKEN` и `TELEGRAM_CHAT_ID`.

VictoriaMetrics устанавливается отдельным релизом Helm. Выполните из корня проекта:

```bash
minikube start -p minikube
minikube update-context -p minikube
helm upgrade --install vm-single victoria-metrics-single \
  --repo https://victoriametrics.github.io/helm-charts/ --version 0.50.0 \
  --kube-context minikube -n monitoring --create-namespace \
  -f helm/guide-vmsingle-values.yaml --wait

./scripts/deploy-minikube.sh
```

Скрипт собирает один образ `catalogio-app:1.0`, загружает его в Minikube, применяет Secret и манифесты, дожидается миграций, обновляет приложение и запускает проброс портов в фоне. Приложение и PostgreSQL работают в `catalogio`, VictoriaMetrics, vmalert и Alertmanager — в `monitoring`. При наличии установки с теми же именами манифесты обновят её. Для существующего тома PostgreSQL используйте пароль, заданный при его создании.

### Проверка

```bash
curl -fsS http://127.0.0.1:8080/api/v1/version
curl -fsS http://127.0.0.1:8081/readyz
curl -fsS http://127.0.0.1:8081/metrics
curl -fsSG http://127.0.0.1:8428/api/v1/query \
  --data-urlencode 'query=up{namespace="catalogio",app=~"catalogio-app|postgres"}'
curl -fsS http://127.0.0.1:8880/api/v1/rules
```

| Компонент | Адрес |
| --- | --- |
| Catalogio | [localhost:8080](http://localhost:8080) |
| Grafana, дашборд Catalogio | [localhost:3000](http://localhost:3000/d/catalogio-overview/catalogio) |
| VictoriaMetrics | [localhost:8428](http://localhost:8428/vmui/) |
| VictoriaLogs | [localhost:9428](http://localhost:9428/select/vmui/) |
| vmalert | [localhost:8880](http://localhost:8880/vmalert/groups) |
| Alertmanager | [localhost:9093](http://localhost:9093/) |

## Схема базы

Миграции в [migrations/](migrations/) создают таблицы пользователей, refresh-токенов, записей, типов и статусов. Версия схемы хранится в `schema_migrations`. Применяйте миграции командой `docker compose run --rm migrate` при создании базы и после добавления новой версии схемы.

EF Core использует эту схему через [CatalogioDbContext](src/Catalogio.Api/Data/CatalogioDbContext.cs). Для подключения к другой базе задайте `ConnectionStrings__Catalogio`. Явная строка подключения имеет приоритет над локальной настройкой. Остановка через `docker compose down` сохраняет данные в именованном томе.

## Аутентификация

API поддерживает регистрацию, вход, обновление сессии, выход и получение текущего пользователя по `GET /api/v1/me`. Примеры запросов есть в [Catalogio.Api.http](src/Catalogio.Api/Catalogio.Api.http).

Access-токен действует 15 минут и передаётся в `Authorization: Bearer <token>`. Refresh-токен действует 7 дней, передаётся в HttpOnly-cookie и удаляется из базы при выходе. На локальном HTTP cookie работает в окружении `Development`. В остальных окружениях cookie требует HTTPS.
