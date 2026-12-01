# Lab 10 Kubernetes Deployment Guide

Namespace: `parabolandust-lab10` (`kubectl config use-context docker-desktop`).

## Domain mapping

- `Accounts.Api` -> Orders (`Lab 02`)
- `Newsletters.Api` -> Catalog / Products (`Lab 03`); demonstration route `GET /api/newsletters` via Gateway `http://localhost:8080/api/newsletters`
- `GameStats.WebApi` -> Reviews (`Lab 04`)
- Auth provider for manual demonstration: `IdentityJwt` (matches `Authentication__Provider=IdentityJwt` in `configmap.yaml`).

## Part 1 — Aspirate (whole-platform export)

```powershell
cd Platform.AppHost
aspirate init
aspirate generate --output-path aspirate-output --namespace parabolandust-lab10
kubectl apply -k aspirate-output --namespace parabolandust-lab10
```

Before committing `Platform.AppHost/aspirate-output/`, strip any password-bearing Secret files or Aspirate state and document secret rehydration.
After capturing Aspirate evidence (`kubectl get pods,services -n parabolandust-lab10` and `GET http://localhost:8080/api/newsletters`), remove the generated deployment before Part 2:

```powershell
aspirate destroy --namespace parabolandust-lab10
```

## Part 2 — Build images (`IfNotPresent`)

Run from repository root:

```powershell
docker build -t newsletters-api:lab10-v1 -f Services/Newsletters/Newsletters.Api/Dockerfile .
docker build -t gateway:lab10-v1 -f Platform.ApiGateway/Dockerfile .
```

## Part 3 — External Secrets (never commit real values)

Create Secrets in `parabolandust-lab10` using placeholders replaced locally:

```powershell
kubectl create secret generic newsletters-secrets `
  --namespace parabolandust-lab10 `
  --from-literal=ConnectionStrings__NewslettersDb="Host=platform-postgres;Database=accounts_db_p2;Username=<user>;Password=<password>" `
  --from-literal=ConnectionStrings__redis="redis:6379" `
  --from-literal=ConnectionStrings__messaging="amqp://<user>:<password>@messaging:5672" `
  --from-literal=Jwt__SecretKey="<32plus-byte-secret>"

kubectl create secret generic gateway-secrets `
  --namespace parabolandust-lab10 `
  --from-literal=Jwt__SecretKey="<same-32plus-byte-secret>"
```

Note: Kubernetes Secrets are **Base64-encoded**, not encrypted by default (`kubectl get secret ... -o jsonpath='{.data}'`). Changes to `ConfigMap` or `Secret` mounted via `envFrom` require a pod restart (`kubectl rollout restart deployment/gateway -n parabolandust-lab10`).

## Apply handwritten manifests

```powershell
kubectl apply -f deploy/k8s/namespace.yaml
kubectl apply -f deploy/k8s/configmap.yaml
kubectl apply -f deploy/k8s/newsletters-api-deployment.yaml
kubectl apply -f deploy/k8s/newsletters-api-service.yaml
kubectl apply -f deploy/k8s/gateway-deployment.yaml
kubectl apply -f deploy/k8s/gateway-service.yaml
kubectl get pods,services,endpointslices -n parabolandust-lab10
```

Port-forward Gateway and test with a valid `IdentityJwt` bearer token:

```powershell
kubectl port-forward service/gateway 8080:80 -n parabolandust-lab10
curl -i -H "Authorization: Bearer <token>" http://localhost:8080/api/newsletters
```

## Cleanup

Delete only the lab namespace when done:

```powershell
kubectl delete namespace parabolandust-lab10
```
