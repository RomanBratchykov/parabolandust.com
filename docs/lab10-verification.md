# Lab 10 Runtime Verification Checklist (Pending Cluster Execution)

Updated: 2026-12-01. Branch: `lab10`.

> Static manifests, Dockerfiles, and AppHost portability changes are committed. Live Docker/Kubernetes execution is **pending** (Docker Desktop, `kubectl`, and `aspirate` are not installed on this host).

## V1–V2 — Aspirate Export & Whole-Platform Deployment (C1)
- [ ] Verify tool versions (`docker version`, `kubectl version`, `aspirate --version`) and context `docker-desktop`.
- [ ] Run `aspirate init` and `aspirate generate` from `Platform.AppHost` targeting namespace `parabolandust-lab10`.
- [ ] Inspect `Platform.AppHost/aspirate-output/` — confirm no `D:\...` host bind mounts and no committed secret payloads.
- [ ] Apply generated manifests (`aspirate apply` / `kubectl apply -k`), wait for all pods `Running` & `Ready`, and capture `kubectl get pods,services -n parabolandust-lab10`.
- [ ] Port-forward Gateway (`8080:80`) and verify `GET /api/newsletters` returns `200 OK` with a valid `IdentityJwt` bearer token.
- [ ] Run `aspirate destroy --namespace parabolandust-lab10` before starting the manual phase.

## V3 — Multi-Stage Dockerfiles & Restore Caching (C2)
- [ ] Build `newsletters-api:lab10-v1` and `gateway:lab10-v1` from repo root using explicit `-f` paths.
- [ ] Confirm both containers run as non-root (`$APP_UID`) and listen on HTTP `8080`.
- [ ] Make a harmless comment edit in `NewslettersController.cs`, rebuild, and confirm `dotnet restore` layer is `CACHED`; revert the edit.

## V4–V5 — ConfigMap, External Secrets & Handwritten Workloads (C3–C6)
- [ ] Create `newsletters-secrets` and `gateway-secrets` via `kubectl create secret generic` (never commit secrets).
- [ ] Apply `deploy/k8s/namespace.yaml`, `configmap.yaml`, and the 4 `gateway`/`newsletters-api` YAML files (plus supporting DB/Redis/Broker/Auth pods).
- [ ] Verify `kubectl get deployments,pods,services,endpointslices -n parabolandust-lab10` shows `2/2` Ready replicas and `ClusterIP` Services (`80 -> 8080`).
- [ ] Port-forward `service/gateway 8080:80` and verify `GET http://localhost:8080/api/newsletters` returns `200 OK` with a valid token (and `401` without token).
- [ ] Verify `/health/live` and `/health/ready` respond in `Production` without authentication.

## V6–V7 — Recovery, Database Outage & ConfigMap/Secret Behavior (C3, C5, C6)
- [ ] **Pod replacement:** record 2 `newsletters-api` pod UIDs, delete 1 pod, verify replacement starts with a new UID and returns `2/2 Ready` while traffic continues.
- [ ] **Database outage & recovery:** stop PostgreSQL workload (keep PVC), confirm `newsletters-api` stays `Running` (restarts = `0`), `/health/live` returns `200`, `/health/ready` returns `503`, and `EndpointSlice` drops ready endpoints. Restart PostgreSQL and confirm same pod returns `Ready` without restarting.
- [ ] **ConfigMap rollout:** change `LAB10_CONFIG_MARKER` from `v1` to `v2`, confirm running pods still see `v1`, run `kubectl rollout restart deployment/gateway -n parabolandust-lab10`, confirm new pods see `v2` and return `2/2 Ready`.
- [ ] **Secret encoding:** demonstrate `base64` decode on a disposable non-sensitive Secret key only; never log or commit `Jwt__SecretKey`.
- [ ] Save screenshots under `docs/lab10/` and mark all checkboxes above with actual command outputs.
