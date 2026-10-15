#!/usr/bin/env bash

kubectl --context=minikube -n catalogio-dotnet port-forward svc/catalogio 8080:8080 >/dev/null 2>&1 &
kubectl --context=minikube -n catalogio-dotnet port-forward deployment/catalogio 8081:8080 >/dev/null 2>&1 &
