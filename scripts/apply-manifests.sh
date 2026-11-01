#!/bin/bash
set -eo pipefail

cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.."

set -a
source .env
set +a

: "${DB_PASSWORD:?Set DB_PASSWORD in .env}"
: "${JWT_SECRET:?Set JWT_SECRET in .env}"
: "${GRAFANA_ADMIN_PASSWORD:?Set GRAFANA_ADMIN_PASSWORD in .env}"
: "${TELEGRAM_BOT_TOKEN:?Set TELEGRAM_BOT_TOKEN in .env}"
: "${TELEGRAM_CHAT_ID:?Set TELEGRAM_CHAT_ID in .env}"

kubectl --context=minikube apply -f k8s/00-namespace.yml
(
    for key in DB_PASSWORD JWT_SECRET GRAFANA_ADMIN_PASSWORD TELEGRAM_BOT_TOKEN TELEGRAM_CHAT_ID; do
        value="${!key}"
        value="${value//\\/\\\\}"
        value="${value//\"/\\\"}"
        export "$key=$value"
    done
    envsubst < k8s/01-secrets.yml.template
) | kubectl --context=minikube apply -f -

kubectl --context=minikube -n catalogio create configmap migrations-files --from-file=./migrations --dry-run=client -o yaml |
    kubectl --context=minikube apply -f -
kubectl --context=minikube -n catalogio create configmap grafana-dashboards --from-file=./dashboards --dry-run=client -o yaml |
    kubectl --context=minikube apply -f -

kubectl --context=minikube apply -f k8s/10-config.yml -f k8s/20-postgres.yml
kubectl --context=minikube -n catalogio rollout status statefulset/postgres --timeout=180s
kubectl --context=minikube -n catalogio delete job catalogio-migrate --ignore-not-found
kubectl --context=minikube apply -f k8s/21-migration-job.yml

if ! kubectl --context=minikube -n catalogio wait --for=condition=complete job/catalogio-migrate --timeout=180s; then
    kubectl --context=minikube -n catalogio logs job/catalogio-migrate
    exit 1
fi
kubectl --context=minikube apply -f k8s/30-app.yml \
    -f k8s/40-victoria-logs.yml -f k8s/41-vector.yml -f k8s/42-grafana.yml \
    -f k8s/50-alert-manager.yml -f k8s/51-vmalert.yml
