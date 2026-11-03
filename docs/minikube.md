# Развёртывание в Minikube

Понадобятся Docker, Minikube, `kubectl`, Helm и `envsubst`. Создайте `.env` по [примеру](../.env.example) и задайте `DB_PASSWORD`, `JWT_SECRET`, `GRAFANA_ADMIN_PASSWORD`, `TELEGRAM_BOT_TOKEN` и `TELEGRAM_CHAT_ID`. Для существующего тома PostgreSQL используйте пароль, заданный при его создании.

## Запуск

Из корня репозитория запустите Minikube и установите VictoriaMetrics.

```bash
minikube start -p minikube
minikube update-context -p minikube
helm upgrade --install vm-single victoria-metrics-single \
  --repo https://victoriametrics.github.io/helm-charts/ --version 0.50.0 \
  --kube-context minikube -n monitoring --create-namespace \
  -f helm/guide-vmsingle-values.yaml --wait
./scripts/deploy-minikube.sh
```

Скрипт собирает образ приложения, применяет секреты и манифесты, дожидается миграций и запускает проброс портов в фоне. Catalogio, PostgreSQL, Grafana, Vector и VictoriaLogs работают в `catalogio`. VictoriaMetrics, vmalert и Alertmanager работают в `monitoring`. Если ресурсы с этими именами уже существуют, скрипт обновит их.

## Проверка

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
| Grafana, пользователь `admin` | [Дашборд Catalogio](http://localhost:3000/d/catalogio-overview/catalogio) |
| VictoriaMetrics | [localhost:8428](http://localhost:8428/vmui/) |
| VictoriaLogs | [localhost:9428](http://localhost:9428/select/vmui/) |
| vmalert | [localhost:8880](http://localhost:8880/vmalert/groups) |
| Alertmanager | [localhost:9093](http://localhost:9093/) |
