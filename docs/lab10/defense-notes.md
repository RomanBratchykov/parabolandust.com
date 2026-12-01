# Lab 10 Defense Notes (9 Control Questions)

1. **Aspirate pros and cons vs handwritten Kubernetes manifests?**
   Aspirate quickly generates manifests for the whole Aspire graph (databases, RabbitMQ, Redis, APIs, Gateway) from `AppHost`. Handwritten manifests are cleaner, git-reviewable, and give exact control over `replicas`, `imagePullPolicy`, probe timings, and external secret boundaries.
2. **Difference between a `Deployment` and a `Service`?**
   A `Deployment` manages pod lifecycle, replica count (`2`), rolling updates, and self-healing (replacing deleted/crashed pods). A `Service` (`ClusterIP`) provides a stable virtual IP and DNS name (`newsletters-api`) that load-balances across healthy ready pods.
3. **How do `selector` labels and `ClusterIP` Services work together?**
   `Service.spec.selector` (`app: newsletters-api`) matches `Pod.metadata.labels`. Kubernetes updates `EndpointSlices` automatically to include only pod IPs that pass `/health/ready`, keeping internal APIs unreachable from outside the cluster.
4. **Difference between `/health/live` (liveness) and `/health/ready` (readiness)?**
   Liveness checks only that the process is alive; if it fails, kubelet restarts the container. Readiness checks database/Redis/RabbitMQ dependencies; when PostgreSQL stops, the pod stays `Running` (0 restarts) and is removed from `EndpointSlices` until DB recovers.
5. **`ConfigMap` vs `Secret`?**
   `ConfigMap` stores non-sensitive settings (`ASPNETCORE_ENVIRONMENT=Production`, service URLs). `Secret` holds credentials (`ConnectionStrings__*`, `Jwt__SecretKey`) created outside Git via `kubectl create secret`; Base64 in `Secret` is encoding, not encryption.
6. **How does DNS service discovery work inside Kubernetes?**
   CoreDNS resolves `<service-name>` within the same namespace (`http://newsletters-api`, `http://accounts-api`). `configmap.yaml` injects `services__<name>__http__0` so YARP and `ServiceDiscovery` work without changing C# routing code.
7. **Why did Gateway code stay unchanged between local Aspire and Kubernetes?**
   YARP destinations use `https+http://newsletters-api` with `AddServiceDiscoveryDestinationResolver()`. Locally, Aspire injects localhost ports; in Kubernetes, `platform-config` overrides those same `services__*` environment variables with ClusterIP DNS names.
8. **Why `imagePullPolicy: IfNotPresent` and local Docker images?**
   Images `gateway:lab10-v1` and `newsletters-api:lab10-v1` are built locally in Docker Desktop's daemon without a remote registry. `IfNotPresent` tells kubelet to use the local image instead of failing to pull from Docker Hub.
9. **Trace the complete request path `curl http://localhost:8080/api/newsletters`:**
   `kubectl port-forward` forwards `localhost:8080` → `gateway` Service (`:80`) → ready `gateway` pod (`:8080`) → Gateway validates JWT (`gateway-secrets`) → YARP resolves `http://newsletters-api` via `platform-config` → `newsletters-api` Service (`:80`) → ready `newsletters-api` pod (`:8080`) → validates JWT + `[RequirePermission("products:read")]` → queries PostgreSQL/Redis → returns `200 OK`.
