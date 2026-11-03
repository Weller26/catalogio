# Catalogio

Личный веб-каталог фильмов, сериалов, книг и игр на ASP.NET Core (.NET 10), EF Core и PostgreSQL.

## Возможности

- Регистрация, вход и выход с JWT-аутентификацией и обновлением сессии.
- Создание, просмотр, редактирование и удаление своих записей с описанием, оценкой и заметками.
- Встроенные и пользовательские типы и статусы, поиск по названию и фильтры в веб-интерфейсе.

## Запуск

Создайте `.env` по [примеру](.env.example) и задайте `DB_PASSWORD` и `JWT_SECRET`. Ключ JWT должен занимать не менее 32 байт UTF-8.

```bash
docker compose up -d --build
```

Compose поднимает PostgreSQL, применяет миграции и запускает приложение. Откройте [Catalogio](http://localhost:8080). Для запуска с мониторингом используйте [инструкцию по Minikube](docs/minikube.md).

## Мониторинг

VictoriaMetrics собирает метрики HTTP, .NET, PostgreSQL и Kubernetes. Vector отправляет логи в VictoriaLogs. В Grafana доступны метрики и логи. vmalert проверяет доступность, долю ошибок, задержки и нагрузку на .NET, а Alertmanager отправляет уведомления в Telegram.

## Документация и API

Маршруты REST API начинаются с `/api/v1`. В [docs/](docs/) находятся [контракт API](docs/api-contract.md) и [инструкция по развёртыванию](docs/minikube.md). Для проверки запросов используйте [Catalogio.Api.http](src/Catalogio.Api/Catalogio.Api.http) или [OpenAPI JSON](http://localhost:8080/openapi/v1.json) в окружении `Development`.
