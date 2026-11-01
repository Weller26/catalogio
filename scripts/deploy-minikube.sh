#!/bin/bash

set -e

cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.."

minikube start -p minikube
minikube update-context -p minikube
kubectl --context=minikube --request-timeout=30s get --raw=/readyz

docker build \
    --build-arg APP_VERSION=v1.0.0 \
    --build-arg VCS_REF="$(git rev-parse --short HEAD)" \
    -t catalogio-app:1.0 .
minikube -p minikube image load catalogio-app:1.0

./scripts/apply-manifests.sh

kubectl --context=minikube rollout restart deployment/catalogio-app -n catalogio
kubectl --context=minikube rollout restart deployment/vmalert -n monitoring
kubectl --context=minikube rollout restart deployment/alertmanager -n monitoring

kubectl --context=minikube -n catalogio rollout status deployment/catalogio-app --timeout=180s
kubectl --context=minikube -n catalogio rollout status deployment/grafana --timeout=300s

./scripts/port-forward.sh
