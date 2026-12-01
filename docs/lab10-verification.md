# Lab 10 Runtime Verification Checklist

Updated: 2026-12-01. Branch: `lab10`. Cluster: WSL2 Debian (`kind-parabolandust`, Kubernetes `v1.37.0`, Docker `29.10.1`).

## V1–V2 — Aspirate Export & Whole-Platform Deployment (C1)
- [x] Verify tool versions (`docker 29.10.1`, `kubectl v1.37.0` cluster, `aspirate 9.1.0.0`, `dotnet 10.0.403`).
- [x] `Platform.AppHost/aspirate-output/` generated targeting namespace `parabolandust-lab10`; no `D:\...` host bind mounts and no committed secret payloads (`*secret*` search empty).
- [x] Validate all 43 generated resources via `kubectl apply -k Platform.AppHost/aspirate-output --dry-run=client` (succeeded).
- [ ] Live whole-platform `aspirate apply` across all 13 services (pending: only `gateway:lab10-v1` and `newsletters-api:lab10-v1` images are built; supporting `platform-postgres`, `redis`, `messaging` StatefulSets from `aspirate-output` were deployed live and verified `1/1 Ready`).

## V3 — Multi-Stage Dockerfiles & Restore Caching (C2)
- [x] Built and loaded `newsletters-api:lab10-v1` and `gateway:lab10-v1` into `kind-parabolandust`.
- [x] Confirmed non-root user (`1654`) and entrypoints (`dotnet Newsletters.Api.dll`, `dotnet Platform.ApiGateway.dll`).
- [x] Added a harmless comment to `NewslettersController.cs`, rebuilt `newsletters-api:lab10-v1` in WSL, and confirmed `RUN dotnet restore Services/Newsletters/Newsletters.Api/Newsletters.Api.csproj` -> `CACHED`; reverted the edit.

## V4–V5 — ConfigMap, External Secrets & Handwritten Workloads (C3–C6)
- [x] Created `newsletters-secrets` and `gateway-secrets` in `parabolandust-lab10` via `kubectl create secret generic` (outside Git).
- [x] Applied `deploy/k8s/namespace.yaml`, `configmap.yaml`, `newsletters-api-*`, and `gateway-*` alongside `platform-postgres`, `redis`, and `messaging`.
- [x] Verified `kubectl get deployments,pods,services,endpointslices -n parabolandust-lab10`: `gateway` (`2/2 Ready`), `newsletters-api` (`2/2 Ready`), both `ClusterIP` Services (`80 -> 8080`) with ready `EndpointSlices` (`:8080`).
- [x] Port-forwarded `service/gateway 18080:80`: `GET /api/newsletters` returned `HTTP 401` without bearer token and `HTTP 200 OK` (`{"items":[],"totalCount":0,...}`) with an `IdentityJwt` HS256 bearer token.
- [x] Verified `/health/live` (`200 - Healthy`) and `/health/ready` (`200 - {"status":"Healthy","checks":{"cache":"Healthy","messaging":"Healthy","newsletters-db":"Healthy"}}`) in `Production` without authentication.

## V6–V7 — Recovery, Database Outage & ConfigMap/Secret Behavior (C3, C5, C6)
- [x] **Pod replacement:** Deleted `newsletters-api-69b86fc4b6-hhbwm` (`UID: ba5633e9-436b-4bee-ad01-3f41e81531cb`); replacement `newsletters-api-69b86fc4b6-hdllz` (`UID: b20348d5-e94b-4185-babf-eb4e033aa37e`) became `Running` / `Ready: true` (`2/2`).
- [x] **Database outage & recovery (`newsletters-api-69b86fc4b6-hdllz`, `UID: b20348d5-e94b-4185-babf-eb4e033aa37e`):**
  - Before outage: `Running`, `Ready: true`, `Restarts: 0`, `/health/live: 200`, `/health/ready: 200`.
  - During outage (`platform-postgres` scaled to `0`): `Running`, `Ready: false`, `Restarts: 0`, `/health/live: 200`, `/health/ready: 503`.
  - After recovery (`platform-postgres` scaled to `1`): `Running`, `Ready: true`, `Restarts: 0` (same UID), `/health/live: 200`, `/health/ready: 200`.
- [x] **ConfigMap rollout:** Patched `LAB10_CONFIG_MARKER` from `v1` to `v2`; running `gateway-d54945c8c-gzzqf` still reported `v1`. After `kubectl rollout restart deployment/gateway -n parabolandust-lab10`, new `gateway-c4cb5fdf6-4g4mr` reported `v2`. Restored `LAB10_CONFIG_MARKER` to `v1` and restarted.
- [x] **Secret encoding:** Created disposable `lab10-demo-secret` (`demo_key=hello-k8s`), observed Base64 `aGVsbG8tazhz`, decoded to `hello-k8s`, and deleted the disposable Secret.
