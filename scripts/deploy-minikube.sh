#!/usr/bin/env bash
set -e

cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.."

minikube start -p minikube
minikube update-context -p minikube
kubectl --context=minikube --request-timeout=30s get --raw=/readyz

docker build -t catalogio-dotnet-app:local .
minikube -p minikube image load catalogio-dotnet-app:local

./scripts/apply-manifests.sh
kubectl --context=minikube -n catalogio-dotnet rollout restart deployment/catalogio
kubectl --context=minikube -n catalogio-dotnet rollout status deployment/catalogio --timeout=180s

exec ./scripts/port-forward.sh
