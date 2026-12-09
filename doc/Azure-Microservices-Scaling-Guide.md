# Scaling Microservices on Azure: A Practical Guide and FAQ

A reference for designing, building, and operating scalable microservice applications on Microsoft Azure. It is organized as a decision guide followed by a question-and-answer section covering the questions that typically come up in design reviews, interviews, and production incidents.

> **Note:** Azure limits, SKUs, and pricing change often. Treat any numbers here as illustrative and confirm against current Azure documentation and your subscription quotas before committing to a design.
>
> **Last reviewed: November 2026.** Notable platform changes since earlier drafts: Kubernetes `ingress-nginx` reached end of life (March 2026) and AKS stops supporting its managed NGINX ingress after November 2026, so new designs should use the **Gateway API**; **Azure Cache for Redis** is retiring in favour of **Azure Managed Redis**; and **.NET 8 and 9 reached end of support on 10 November 2026** (.NET 10 is the current LTS). See [§18A](#18a-whats-new-2025-2026) for the full list.

---

## Table of Contents

1. [Scaling Fundamentals](#1-scaling-fundamentals)
2. [Choosing a Compute Platform](#2-choosing-a-compute-platform)
3. [Reference Architecture](#3-reference-architecture)
4. [Scaling the Compute Layer](#4-scaling-the-compute-layer)
5. [Scaling the Data Layer](#5-scaling-the-data-layer)
6. [Messaging and Asynchronous Scaling](#6-messaging-and-asynchronous-scaling)
7. [Caching](#7-caching)
8. [Networking, Ingress and API Management](#8-networking-ingress-and-api-management)
9. [Resilience Patterns](#9-resilience-patterns)
10. [High Availability and Disaster Recovery](#10-high-availability-and-disaster-recovery)
11. [Observability](#11-observability)
12. [Load Testing and Capacity Planning](#12-load-testing-and-capacity-planning)
13. [CI/CD and Safe Deployment at Scale](#13-cicd-and-safe-deployment-at-scale)
14. [Security at Scale](#14-security-at-scale)
15. [Cost Optimization](#15-cost-optimization)
16. [Team and Organizational Scaling](#16-team-and-organizational-scaling)
17. [Anti-Patterns](#17-anti-patterns)
18. [Frequently Asked Questions](#18-frequently-asked-questions)
    - [18A. What's New (2025-2026)](#18a-whats-new-2025-2026)
19. [Checklists](#19-checklists)
20. [Glossary](#20-glossary)

---

## 1. Scaling Fundamentals

### 1.1 What "scale" means

| Dimension | Question it answers |
|---|---|
| **Throughput** | How many requests or messages per second can we handle? |
| **Latency** | How fast is each response at p50, p95, p99? |
| **Concurrency** | How many users or connections at once? |
| **Data volume** | How much data can we store and query efficiently? |
| **Availability** | What percentage of time are we serving correctly? |
| **Team scale** | How many teams can ship independently? |

### 1.2 Vertical vs. horizontal scaling

- **Vertical (scale up):** bigger instance, more CPU/RAM. Simple, but has a ceiling, often needs downtime, and keeps a single point of failure.
- **Horizontal (scale out):** more instances behind a load balancer. This is the default for microservices and requires **stateless** services.

### 1.3 Core principles

1. **Stateless services.** Keep session and state in Redis, a database, or a token, never in instance memory.
2. **Scale each service independently** based on its own bottleneck.
3. **Find the real bottleneck first.** Scaling pods does nothing if the database is saturated.
4. **Prefer asynchronous communication** for anything that does not need an immediate answer.
5. **Design for failure.** At scale, something is always failing.
6. **Measure, then scale.** Use SLOs, not guesses.
7. **Automate.** Autoscaling, infrastructure as code, and automated rollbacks.

### 1.4 Scale cube (AKF)

- **X-axis:** clone the service and load balance.
- **Y-axis:** split by function (microservices).
- **Z-axis:** split by data (sharding/partitioning by tenant, region, or key).

---

## 2. Choosing a Compute Platform

| Option | Best for | Scaling model | Trade-offs |
|---|---|---|---|
| **Azure Kubernetes Service (AKS)** | Many services, full control, complex networking, service mesh | HPA, KEDA, cluster autoscaler / node auto-provisioning | Highest operational overhead (reduced by **AKS Automatic**, which pre-configures node provisioning, scaling, security and upgrades) |
| **Azure Container Apps** | Microservices without managing Kubernetes, event-driven apps | Built-in KEDA-based scaling, scale to zero, revisions | Less control than AKS |
| **Azure App Service** | Web apps and APIs with simple needs | Scale up/out, autoscale rules | Less granular for many small services |
| **Azure Functions** | Event-driven, bursty, short-running work | Event-driven scaling per trigger, scale to zero | Cold starts (mitigate with Premium plan), execution limits |
| **Azure Service Fabric** | Stateful services, existing SF workloads | Cluster scaling | Declining new adoption; evaluate carefully |
| **Azure Virtual Machines / VMSS** | Legacy or special workloads | Scale sets with autoscale | You manage OS and patching |

**Rule of thumb**

- Small to mid-size team, want speed: **Container Apps**.
- Large platform, many teams, need Kubernetes ecosystem (service mesh, operators, custom networking): **AKS**.
- Event-driven glue and spiky jobs: **Functions**.
- Mix them: it is common to run core services on AKS or Container Apps and glue logic on Functions.

---

## 3. Reference Architecture

```
                         Users / Clients
                               |
                       Azure Front Door (WAF, CDN, global LB)
                               |
                  API Management (auth, throttling, versioning)
                               |
        Application Gateway for Containers / Gateway API ingress
                               |
        +----------------------+-----------------------+
        |                      |                       |
   Orders Service        Catalog Service         Payments Service
   (AKS / ACA)           (AKS / ACA)              (AKS / ACA)
        |                      |                       |
   Azure SQL            Cosmos DB                 Azure SQL
        \                      |                       /
         +----------- Azure Service Bus / Event Hubs --+
                               |
                      Background workers / Functions
                               |
                     Redis Cache, Blob Storage

   Cross-cutting: Entra ID, Key Vault, Azure Monitor, App Insights,
   Log Analytics, Container Registry, Private Link, Azure DevOps/GitHub Actions
```

Key ideas:

- **Database per service** (or at least a schema per service with strict ownership).
- **Edge to core layering:** global entry, API gateway, internal ingress, services.
- **Async backbone** for integration events.
- **Shared platform services** for identity, secrets, and observability.

---

## 4. Scaling the Compute Layer

### 4.1 AKS

**Three layers of autoscaling**

1. **Horizontal Pod Autoscaler (HPA):** scales pod replicas on CPU, memory, or custom metrics.
2. **KEDA:** scales on event sources (Service Bus queue length, Event Hubs lag, Kafka lag, HTTP rate, cron, Prometheus queries), including scale to zero.
3. **Cluster Autoscaler (or node auto-provisioning):** adds or removes nodes when pods cannot be scheduled or nodes are underused.

Optionally, **Vertical Pod Autoscaler (VPA)** recommends right-sized requests and limits.

**Example HPA**

```yaml
apiVersion: autoscaling/v2
kind: HorizontalPodAutoscaler
metadata:
  name: orders-api
spec:
  scaleTargetRef:
    apiVersion: apps/v1
    kind: Deployment
    name: orders-api
  minReplicas: 3
  maxReplicas: 50
  metrics:
    - type: Resource
      resource:
        name: cpu
        target:
          type: Utilization
          averageUtilization: 65
  behavior:
    scaleUp:
      stabilizationWindowSeconds: 0
      policies:
        - type: Percent
          value: 100
          periodSeconds: 30
    scaleDown:
      stabilizationWindowSeconds: 300
```

**Example KEDA ScaledObject (Service Bus queue)**

```yaml
apiVersion: keda.sh/v1alpha1
kind: ScaledObject
metadata:
  name: order-processor
spec:
  scaleTargetRef:
    name: order-processor
  minReplicaCount: 0
  maxReplicaCount: 100
  triggers:
    - type: azure-servicebus
      metadata:
        queueName: orders
        messageCount: "20"   # target messages per replica
      authenticationRef:
        name: sb-auth   # TriggerAuthentication using workload identity (provider: azure-workload), not a connection string
```

**AKS practices**

- Set **resource requests and limits** on every container (scheduler and HPA depend on requests).
- Use **multiple node pools**: system pool, general pool, memory-optimized, GPU, spot for batch.
- Spread across **availability zones**; use **pod topology spread constraints** and **PodDisruptionBudgets**.
- Define **readiness, liveness, and startup probes** correctly; a bad readiness probe causes cascading failures during scale-out.
- Use **graceful shutdown** (handle SIGTERM, drain in-flight requests, `terminationGracePeriodSeconds`).
- Use a **max surge / max unavailable** rolling update strategy sized for your capacity.
- Watch **IP exhaustion** (Azure CNI Overlay or Cilium-based options help at large pod counts).
- Keep pod startup fast; slow startup makes autoscaling ineffective for spikes.

### 4.2 Azure Container Apps

- Scale rules: HTTP concurrent requests, TCP, CPU/memory, custom KEDA scalers (queues, event hubs, cron).
- `minReplicas` of 0 saves cost; set to 1 or more for latency-sensitive services to avoid cold starts.
- Use **revisions** for blue/green and traffic splitting.
- Use **Dapr** (optional) for service invocation, pub/sub, and state abstraction.

```bash
az containerapp create \
  --name orders-api --resource-group rg-prod \
  --environment cae-prod --image myacr.azurecr.io/orders:1.4.2 \
  --min-replicas 2 --max-replicas 40 \
  --scale-rule-name http-rule --scale-rule-type http \
  --scale-rule-http-concurrency 100
```

### 4.3 App Service

- **Scale up:** change plan tier. **Scale out:** more instances (manual or autoscale on metrics or schedule).
- Use **deployment slots** for zero-downtime swaps.
- Enable **zone redundancy** on supported plans.
- Disable ARR affinity if the app is stateless.

### 4.4 Azure Functions

- **Flex Consumption (recommended serverless plan):** event-driven, scale to zero, per-instance concurrency, optional always-ready instances, VNet integration. The older Linux Consumption plan is on a retirement path; plan new apps on Flex Consumption.
- **Premium:** pre-warmed instances, VNet integration, minimal cold start.
- **.NET:** use the **isolated worker model**. The in-process model reached end of support on 10 November 2026.
- Scaling per trigger: HTTP scales on load; queue triggers scale on queue depth; Event Hubs scales with partitions.
- Tune `host.json` concurrency (`maxConcurrentCalls`, `batchSize`, etc.) to protect downstream systems.
- Use **Durable Functions** for orchestrations and fan-out/fan-in.

---

## 5. Scaling the Data Layer

The database is the most common scaling bottleneck. Plan this early.

### 5.1 Choosing a store

| Need | Azure option |
|---|---|
| Relational, transactions, strong consistency | **Azure SQL Database** (including **Hyperscale**), **Azure Database for PostgreSQL / MySQL (Flexible Server)** |
| Globally distributed, low latency, flexible schema | **Azure Cosmos DB** |
| Cache, sessions, rate limiting, leaderboards | **Azure Managed Redis** (Azure Cache for Redis is retiring: Enterprise tiers in 2027, Basic/Standard/Premium on 30 Sept 2028) |
| Blob/file/object data | **Blob Storage** |
| Search and vector/RAG retrieval | **Azure AI Search**, or the built-in vector search in Cosmos DB, Azure SQL / SQL Server 2025 and PostgreSQL (pgvector) |
| Analytics / warehouse | **Microsoft Fabric / Synapse**, Data Explorer |
| Time series / telemetry | **Azure Data Explorer** |

### 5.2 Azure SQL scaling toolkit

- **Scale up** compute tiers (vCore), or serverless for intermittent workloads.
- **Hyperscale:** large databases, fast scale, multiple read replicas.
- **Read replicas / readable secondaries:** offload read traffic (`ApplicationIntent=ReadOnly`).
- **Elastic pools:** share resources across many tenant databases.
- **Sharding** (elastic database tools or application-level) for multi-tenant or very large data sets.
- **Query tuning first:** indexes, execution plans, Query Store, avoiding N+1 queries and `SELECT *`.
- **Connection pooling** and limits. Many pods times many connections can exhaust the database; cap pool size per instance.
- **Retry with backoff** for transient errors (error 40613, 40501, 49918, etc.).

```csharp
// EF Core: resilient SQL connection
services.AddDbContext<OrdersDbContext>(o =>
    o.UseSqlServer(connString, sql =>
        sql.EnableRetryOnFailure(maxRetryCount: 5,
                                 maxRetryDelay: TimeSpan.FromSeconds(10),
                                 errorNumbersToAdd: null)));
```

### 5.3 Cosmos DB scaling toolkit

- **Partition key** is the most important decision: high cardinality, even distribution, and used in most queries. A bad key causes hot partitions.
- **Throughput modes:** provisioned (manual or **autoscale**), **serverless**, and shared throughput at database level.
- **Request Units (RU/s)** are the currency; monitor 429s (rate limiting) and normalized RU consumption.
- **Multi-region writes** and **consistency levels** (Strong, Bounded staleness, Session, Consistent prefix, Eventual). Session is the common default.
- Use the **point read** (id + partition key) wherever possible; it is the cheapest operation.
- Use **change feed** to drive projections, integration events, and materialized views.

### 5.4 General data patterns

| Pattern | Purpose |
|---|---|
| **CQRS** | Separate write model from read model so each scales independently |
| **Event sourcing** | Append-only event log, rebuild state, audit |
| **Materialized views** | Precompute query shapes for fast reads |
| **Outbox pattern** | Reliably publish events with the same transaction as the data change |
| **Sharding / partitioning** | Spread data and load across nodes |
| **Archival / tiering** | Move cold data to cheaper storage |
| **Read-through / cache-aside** | Reduce database reads |

### 5.5 Distributed transactions

Avoid two-phase commit across services. Use **sagas** (orchestrated or choreographed) with **compensating actions**, and make handlers **idempotent**.

---

## 6. Messaging and Asynchronous Scaling

### 6.1 Which service

| Service | Use for |
|---|---|
| **Azure Service Bus** | Enterprise messaging: queues, topics/subscriptions, sessions (ordering), dead-lettering, transactions, scheduled delivery |
| **Azure Event Hubs** | High-throughput event streaming and telemetry, partitions, consumer groups, Kafka-compatible endpoint |
| **Azure Event Grid** | Reactive event routing (resource events, lightweight pub/sub, webhooks) |
| **Azure Storage Queues** | Simple, cheap, large queues |

### 6.2 Scaling consumers

- **Competing consumers:** multiple instances read from the same queue.
- Scale on **queue length / lag** (KEDA) instead of CPU.
- In Event Hubs, **max parallelism = number of partitions**; plan partition count up front.
- Use **prefetch** and **batching** carefully.
- Use **sessions** or partition keys when ordering matters per entity.

### 6.3 Reliability rules

- **At-least-once delivery** is the norm, so handlers must be **idempotent** (dedupe by message ID or business key).
- Configure **dead-letter queues**, max delivery count, and alerting on DLQ depth.
- Use the **outbox/inbox** pattern to avoid lost or duplicated messages.
- Apply **backpressure** and **rate limiting** to protect downstream dependencies.
- Use **load leveling**: queue absorbs bursts and consumers drain at a sustainable rate.

---

## 7. Caching

### 7.1 Layers

1. **Browser and CDN** (Azure Front Door / CDN) for static and cacheable API responses.
2. **API gateway cache** (API Management policies).
3. **Distributed cache** (Redis) for hot data and sessions.
4. **In-process cache** (`IMemoryCache`) for tiny, hot, rarely-changing data.

### 7.2 Patterns and pitfalls

- **Cache-aside** is the default.
- Set sensible **TTLs**; add **jitter** to avoid synchronized expiry.
- Prevent **cache stampede** with locking, request coalescing, or stale-while-revalidate.
- Plan **invalidation** (event-driven invalidation from change events).
- Do not treat the cache as the source of truth.
- Watch memory, evictions, connection count, and hit ratio.

```csharp
// Cache-aside with stampede protection: HybridCache (Microsoft.Extensions.Caching.Hybrid, GA since .NET 9)
// combines L1 in-memory + L2 distributed (Redis) and coalesces concurrent misses for the same key.
var value = await hybridCache.GetOrCreateAsync(key, async ct =>
{
    return await repository.LoadAsync(id, ct);
}, new HybridCacheEntryOptions { Expiration = TimeSpan.FromMinutes(5) });
```

---

## 8. Networking, Ingress and API Management

- **Azure Front Door:** global anycast entry, WAF, TLS offload, CDN, multi-region failover and latency-based routing.
- **Application Gateway (with WAF):** regional L7 load balancing for VMs and App Service.
- **Kubernetes ingress:** prefer the **Gateway API** (`Gateway` / `HTTPRoute`) over the legacy `Ingress` resource. On AKS the main options are **Application Gateway for Containers** (managed L7, successor to AGIC), the **Application Routing add-on in Gateway API mode** (Istio/Envoy-based), or a self-managed Gateway API implementation. Community `ingress-nginx` was retired in March 2026; migrate with `ingress2gateway`.
- **Azure Load Balancer:** L4.
- **API Management (APIM):** authentication, **rate limiting and quotas**, request/response transformation, caching, versioning, developer portal. Use per-subscription and per-IP throttles.
- **Private endpoints / Private Link** for PaaS services; **VNet integration** for compute.
- **Service mesh** (Istio-based add-on or Linkerd) for mTLS, retries, traffic shifting, and telemetry when needed. Istio **ambient mode** (sidecar-less: per-node ztunnel for L4 mTLS, optional waypoint proxies for L7) cuts the per-pod overhead. Do not adopt a mesh without a clear need.
- **gRPC** for efficient internal calls; **REST** for external APIs; **GraphQL/BFF** to shape data per client.
- **DNS and connection reuse:** use `HttpClientFactory`, avoid socket exhaustion, and be mindful of **SNAT port exhaustion** (use NAT Gateway for heavy outbound traffic).

---

## 9. Resilience Patterns

| Pattern | What it solves |
|---|---|
| **Timeouts** | Never wait forever |
| **Retry with exponential backoff and jitter** | Transient failures |
| **Circuit breaker** | Stop calling a failing dependency |
| **Bulkhead** | Isolate resource pools so one failure does not sink everything |
| **Rate limiting / throttling** | Protect services from overload |
| **Load shedding** | Reject low-priority work under pressure |
| **Fallback / graceful degradation** | Return cached or reduced results |
| **Idempotency keys** | Safe retries |
| **Health checks** | Drive routing and restarts |
| **Back pressure** | Slow producers when consumers lag |

```csharp
// .NET resilience (Microsoft.Extensions.Http.Resilience)
services.AddHttpClient("payments")
    .AddStandardResilienceHandler(options =>
    {
        options.Retry.MaxRetryAttempts = 3;
        options.CircuitBreaker.FailureRatio = 0.5;
        options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(10);
    });
```

**Warning:** retries multiply load. Without a circuit breaker and budgets, retries can turn a partial outage into a full one (retry storm).

---

## 10. High Availability and Disaster Recovery

### 10.1 Definitions

- **SLA/SLO:** availability target (for example 99.9% allows roughly 8.8 hours of downtime per year; 99.99% roughly 53 minutes).
- **RTO:** how long recovery may take.
- **RPO:** how much data loss is acceptable.

Composite SLA is the product of dependency SLAs, so more dependencies in the critical path means lower availability.

### 10.2 Layers of resilience

1. **Within a datacenter:** multiple instances, health probes.
2. **Availability Zones:** zone-redundant AKS node pools, databases, Service Bus, Redis, storage (ZRS).
3. **Multi-region:** active-active or active-passive, with Front Door or Traffic Manager steering.

### 10.3 Multi-region strategies

| Strategy | RTO / RPO | Cost | Notes |
|---|---|---|---|
| **Backup and restore** | Hours | Low | Simple, slow |
| **Pilot light** | Tens of minutes | Low to medium | Minimal footprint in secondary |
| **Warm standby** | Minutes | Medium | Scaled-down copy running |
| **Active-active** | Near zero | High | Requires data replication strategy, conflict handling |

Data replication options: Azure SQL **auto-failover groups**, Cosmos DB **multi-region replication**, geo-redundant storage (GRS/GZRS), Service Bus **Geo-Disaster Recovery / geo-replication**.

### 10.4 Practice

- **Test failover regularly** (game days). An untested DR plan is a hope.
- Use **Azure Chaos Studio** for fault injection.
- Keep IaC for the entire environment so a region can be rebuilt.
- Document runbooks and ownership.

---

## 11. Observability

You cannot scale what you cannot see.

### 11.1 Three pillars plus

- **Logs:** structured (JSON), correlation IDs, no secrets or PII.
- **Metrics:** RED (Rate, Errors, Duration) for services; USE (Utilization, Saturation, Errors) for resources.
- **Traces:** distributed tracing with **OpenTelemetry** exported to **Application Insights / Azure Monitor** (use the **Azure Monitor OpenTelemetry Distro**; the classic Application Insights SDKs are being superseded by OTel-based ones).
- **Profiles and dumps** for deep investigation.

### 11.2 Azure tooling

- **Azure Monitor** and **Application Insights** (APM, Application Map, live metrics).
- **Log Analytics** with KQL.
- **Container Insights** / **managed Prometheus** and **managed Grafana** for AKS.
- **Alerts** with action groups; alert on **symptoms** (SLO burn rate, error rate, latency) rather than only causes (CPU).

### 11.3 Golden signals to track

- Latency (p50/p95/p99), traffic, errors, saturation.
- Queue depth and age of oldest message.
- Database DTU/vCore, CPU, locks, deadlocks, slow queries, connection count.
- Cosmos DB 429 rate and normalized RU.
- Cache hit ratio and evictions.
- Pod restarts, OOM kills, pending pods, node pressure.
- Dependency call duration and failure rate.

```kusto
// Example: p95 request duration per service over 1h
requests
| where timestamp > ago(1h)
| summarize p95 = percentile(duration, 95), failures = countif(success == false)
    by cloud_RoleName, bin(timestamp, 5m)
| render timechart
```

---

## 12. Load Testing and Capacity Planning

### 12.1 Process

1. Define **SLOs** (for example p95 < 300 ms at 2,000 RPS with < 0.1% errors).
2. Model **realistic traffic** (mix of endpoints, think time, data distribution).
3. Test in a **production-like** environment.
4. Run test types:
   - **Load:** expected peak.
   - **Stress:** beyond peak to find the breaking point.
   - **Spike:** sudden surge.
   - **Soak:** hours or days for leaks and degradation.
   - **Scalability:** step up load and confirm linear behavior.
5. Find the **first bottleneck**, fix it, repeat.
6. Record the **capacity per instance** and use it for headroom planning.

### 12.2 Tools

**Azure Load Testing** (managed, JMeter and Locust based), k6, JMeter, Locust, NBomber, Gatling.

### 12.3 Capacity planning formula (rough)

```
Instances needed = (Peak RPS x Avg CPU-seconds per request) / (Target utilization x vCPUs per instance)
```

Add headroom (for example 30 to 50%) for failures, deployments, and growth. Re-validate after significant code changes.

### 12.4 Little's Law

`Concurrency = Throughput x Latency`. If latency doubles at the same throughput, you need twice the concurrent capacity (threads, connections, pods).

---

## 13. CI/CD and Safe Deployment at Scale

- **One pipeline per service**, independent versioning and deployment.
- **Local development:** **Aspire** (formerly .NET Aspire) models the app (services, databases, brokers, Redis) in code, runs it locally with an OpenTelemetry dashboard, and can generate deployment artifacts for Container Apps or Kubernetes.
- **Infrastructure as Code:** Bicep or Terraform; **GitOps** (Flux or Argo CD) for AKS.
- **Container best practices:** small images, non-root, pinned base images, vulnerability scanning, SBOM.
- **Deployment strategies:**
  - **Rolling update:** default.
  - **Blue/green:** instant rollback, double capacity temporarily.
  - **Canary:** release to a small percentage, watch SLOs, promote or roll back automatically.
  - **Feature flags** (Azure App Configuration) to decouple deploy from release.
- **Database migrations:** use **expand/contract** (backward-compatible steps) so old and new versions can run together.
- **Contract testing** (Pact or similar) and **API versioning** to avoid breaking consumers.
- **Quality gates:** unit, integration, contract, security scans, performance smoke tests.

---

## 14. Security at Scale

- **Identity:** Microsoft Entra ID, **managed identities** for service-to-service (no secrets in config), **workload identity** on AKS.
- **Secrets:** Azure Key Vault with RBAC; rotate regularly.
- **Zero trust:** authenticate and authorize every call; mTLS inside the cluster where needed.
- **Edge protection:** WAF, DDoS Protection, APIM policies, rate limits.
- **Network:** private endpoints, NSGs, Azure Firewall, egress control, network policies in Kubernetes.
- **Policy and governance:** Azure Policy, Defender for Cloud, Defender for Containers, image signing and admission control.
- **Data:** encryption at rest and in transit, customer-managed keys if required, data classification.
- **Supply chain:** dependency scanning, trusted registries, signed artifacts (Notation/Notary Project or Sigstore), SBOM and build provenance attestations (SLSA). Software supply chain failures are now **A03 in the OWASP Top 10:2025**.
- **Audit and compliance:** centralized logs, immutable retention where required.

---

## 15. Cost Optimization

Scaling without cost control becomes expensive quickly.

- **Right-size** based on measured usage (VPA recommendations, Azure Advisor).
- **Autoscale down** aggressively where latency allows; scale to zero for non-critical workloads.
- **Spot node pools** for batch and fault-tolerant jobs.
- **Reservations and savings plans** for steady baseline usage.
- **Serverless tiers** for intermittent databases and functions.
- **Cosmos DB:** autoscale or serverless where fits; tune partition design and indexing policy to cut RU cost.
- **Cache and CDN** to reduce origin and database load.
- **Data lifecycle:** tier or delete old logs, blobs, and backups; control Log Analytics ingestion (sampling, filters, basic logs).
- **Egress costs:** keep chatty services in the same region or zone.
- **Tagging, budgets, alerts, and FinOps reviews** per team and per service.
- Track **unit economics** (cost per order, per thousand requests, per tenant).

---

## 16. Team and Organizational Scaling

- **Align services to business domains** (Domain-Driven Design, bounded contexts), not technical layers.
- **You build it, you run it:** teams own services including on-call and SLOs.
- **Platform engineering:** a paved road (templates, pipelines, golden paths) so teams do not reinvent infrastructure.
- **Conway's Law:** architecture mirrors communication structure; design teams intentionally.
- **Documentation:** architecture decision records (ADRs), service catalog, runbooks, API docs (OpenAPI).
- **Avoid a distributed monolith:** if services must deploy together, you have the costs of microservices without the benefits.

---

## 17. Anti-Patterns

| Anti-pattern | Why it hurts |
|---|---|
| Shared database across services | Tight coupling, cannot scale or deploy independently |
| Chatty synchronous call chains | Latency adds up, availability multiplies down |
| Stateful instances with sticky sessions | Blocks horizontal scaling and failover |
| No timeouts or unbounded retries | Cascading failures, retry storms |
| Scaling compute while ignoring the database | Moves the bottleneck, increases connection pressure |
| Missing resource requests/limits | Noisy neighbors, poor autoscaling |
| Hot partition key | One partition throttles while others idle |
| Unbounded queues without DLQ monitoring | Silent data loss or infinite poison-message loops |
| Premature microservices | Operational complexity with no benefit; start with a modular monolith if unsure |
| Autoscaling on CPU only | Misses I/O-bound and queue-driven load |
| No load testing before launch | Surprises in production |
| Treating the cache as a database | Data loss and inconsistency |
| Manual deployments and snowflake environments | Drift, slow recovery |

---

## 18. Frequently Asked Questions

### Architecture and Strategy

**Q1. Should we start with microservices?**
Not always. A **modular monolith** is often the best start for small teams and unclear domains. Move to microservices when you need independent scaling, independent deployment, team autonomy, or fault isolation, and when you have the DevOps maturity (CI/CD, observability, automation).

**Q2. How many microservices is too many?**
There is no number. Signs of too many: constant cross-service changes, long call chains, teams unable to understand the system, and operational cost exceeding benefits. Size services around a bounded context and a team's cognitive load.

**Q3. How do we decide service boundaries?**
Use Domain-Driven Design: find bounded contexts, data ownership, and rates of change. Split where data and behavior naturally separate and where teams can own end-to-end.

**Q4. How do we scale a legacy monolith to Azure microservices?**
Use the **Strangler Fig** pattern: put a facade (APIM/Front Door) in front, extract one capability at a time, route traffic gradually, and retire monolith pieces. Start with capabilities that have clear boundaries or distinct scaling needs.

**Q5. Synchronous or asynchronous communication?**
Use synchronous (REST/gRPC) when the caller needs an immediate answer. Use asynchronous messaging for workflows, integration events, long-running work, and anything that benefits from decoupling and load leveling. Prefer async by default between services where feasible.

### Compute and Autoscaling

**Q6. AKS or Container Apps?**
Container Apps for faster delivery and lower operational burden (including scale to zero and KEDA built in). AKS when you need Kubernetes-level control, custom operators, advanced networking, service mesh, or a standardized Kubernetes platform across teams.

**Q7. What should we autoscale on?**
Match the metric to the bottleneck: CPU/memory for compute-bound services, requests per second or concurrency for web APIs, **queue length or lag** for consumers, custom business or latency metrics when appropriate. Combine with scheduled scaling for predictable peaks.

**Q8. Why isn't autoscaling reacting fast enough?**
Common causes: metric scrape delay, long stabilization windows, slow pod startup (large images, heavy initialization), insufficient node capacity (nodes take minutes to add), and quota limits. Fixes: keep warm minimum replicas, over-provision slightly (headroom pods), pre-pull images, optimize startup, use predictive or scheduled scaling, and request quota increases early.

**Q9. How do we handle cold starts?**
Set minimum replicas above zero for latency-sensitive services, use Functions Premium or pre-warmed instances, use readiness/startup probes properly, reduce initialization work (lazy loading, ReadyToRun or AOT in .NET), and keep images small.

**Q10. How do we avoid thrashing (scale up and down repeatedly)?**
Use stabilization windows, scale-down delays, and sensible thresholds with hysteresis. Scale up quickly, scale down slowly.

**Q11. How many replicas should a service have at minimum?**
At least **2 to 3** across zones for production services so that a failure or deployment does not cause an outage. Use PodDisruptionBudgets.

### Data

**Q12. Our database is the bottleneck. What do we do?**
In order: (1) find slow queries and fix indexes and access patterns, (2) add caching, (3) offload reads to replicas, (4) reduce chattiness and N+1 queries, (5) scale up or use Hyperscale/serverless where appropriate, (6) introduce CQRS or materialized views, (7) shard or partition, (8) move suitable data to a store that fits (Cosmos DB, search, or analytics).

**Q13. SQL or Cosmos DB?**
SQL for relational data, complex joins, and strong transactional needs. Cosmos DB for globally distributed, high-throughput, key/partition-oriented access with predictable latency. Many systems use both (polyglot persistence), chosen per service.

**Q14. How do we choose a Cosmos DB partition key?**
High cardinality, even request and storage distribution, appears in most queries (to avoid cross-partition fan-out), and keeps a logical partition within size limits. Consider synthetic or hierarchical partition keys for skewed workloads.

**Q15. How do we handle transactions across services?**
Avoid distributed transactions. Use sagas with compensating actions, the outbox pattern for reliable event publishing, and idempotent consumers. Accept eventual consistency where the business allows it.

**Q16. How do we keep connection counts under control with many pods?**
Cap pool sizes per instance, use `Max Pool Size`, consider connection-proxy options where available, scale replicas with the database's connection limit in mind, and prefer fewer, more efficient connections.

**Q17. How do we run schema migrations with zero downtime?**
Use expand/contract: add new structures first (backward compatible), deploy code that supports both, migrate data, switch, then remove old structures later. Never couple a destructive migration with the deployment that depends on it.

**Q18. How do we support multi-tenancy at scale?**
Options: shared database with tenant ID, schema per tenant, database per tenant (elastic pools), or a hybrid. Trade off isolation, cost, and operational complexity. Also plan noisy-neighbor protection, per-tenant throttling, and tenant-aware observability.

### Messaging

**Q19. Service Bus or Event Hubs?**
Service Bus for command and business-event messaging with reliable delivery semantics (DLQ, sessions, transactions). Event Hubs for high-volume streaming and telemetry with replay and partitioned consumption.

**Q20. How do we guarantee message ordering?**
Use Service Bus **sessions** (ordering per session ID) or Event Hubs **partition keys** (ordering per partition). Global ordering does not scale; design for per-entity ordering.

**Q21. How do we deal with duplicate messages?**
Assume at-least-once delivery. Make handlers idempotent using message IDs, natural business keys, or an inbox table with unique constraints.

**Q22. What about poison messages?**
Limit delivery attempts, send to a dead-letter queue, alert on DLQ depth, store diagnostic context, and build a safe replay tool.

### Performance and Latency

**Q23. How do we reduce latency in a microservices call chain?**
Reduce hops (aggregate with a BFF or compose data), parallelize independent calls, cache, use gRPC, keep connections warm, co-locate services, set tight timeouts, and move non-critical work to async.

**Q24. How do we protect the system from traffic spikes?**
Rate limiting at the edge (Front Door, APIM), autoscaling with headroom, queues for load leveling, caching and CDN, circuit breakers, load shedding for low-priority traffic, and capacity reserved for critical flows.

**Q25. How do we handle a thundering herd or cache stampede?**
Use request coalescing/locking, jittered TTLs, stale-while-revalidate, pre-warming, and backoff with jitter on client retries.

### Reliability

**Q26. How do we prevent cascading failures?**
Timeouts, circuit breakers, bulkheads, bounded queues, retry budgets, load shedding, and graceful degradation. Test them with fault injection.

**Q27. What availability can we realistically promise?**
Calculate the composite SLA of the critical-path dependencies, then design redundancy (zones, regions) and operations (automation, on-call, runbooks) to meet the SLO. Do not promise more than your weakest dependency plus your own operational maturity supports.

**Q28. Do we need multi-region?**
Only if your availability, latency, or compliance requirements demand it. Multi-zone is usually the first and most cost-effective step. Multi-region adds significant complexity in data replication, consistency, and operations.

**Q29. Active-active or active-passive?**
Active-active gives the best RTO/RPO and user latency but is the most complex and costly (conflict resolution, global data). Active-passive (warm standby) is simpler and often sufficient.

### Operations

**Q30. How do we debug issues across dozens of services?**
Distributed tracing with correlation IDs (OpenTelemetry), centralized structured logs, service maps, and consistent health metrics. Standardize instrumentation through shared libraries or a platform template.

**Q31. How do we deploy without downtime?**
Rolling, blue/green, or canary deployments, readiness probes, graceful shutdown, backward-compatible APIs and schemas, and automated rollback on SLO regression.

**Q32. How do we manage configuration and secrets across many services?**
Azure App Configuration for settings and feature flags, Key Vault for secrets, managed identities for access, and environment-specific overlays through IaC/GitOps. Avoid secrets in images or repos.

**Q33. How do we handle API versioning?**
Version at the gateway (URL, header, or media type), keep backward compatibility, deprecate with timelines, and use consumer-driven contract tests.

**Q34. How do we test microservices?**
Test pyramid: many unit tests, fewer integration tests (with real dependencies via containers), contract tests between services, a small number of end-to-end tests, plus load, chaos, and resilience tests in pre-production.

### Security and Compliance

**Q35. How do we secure service-to-service calls?**
Managed identities or workload identity with Entra ID tokens, mTLS (mesh or platform), network segmentation with private endpoints and network policies, and least-privilege RBAC.

**Q36. How do we protect public APIs at scale?**
Front Door with WAF and DDoS protection, APIM with authentication, quotas, and throttling, input validation, and bot management.

**Q37. How do we meet data residency requirements?**
Choose regions accordingly, partition data by geography, control replication and backups, and use policy to restrict resource locations.

### Cost

**Q38. How do we control costs as we scale?**
Right-size, autoscale down, use spot for fault-tolerant work, reservations for baseline, optimize data and logging volume, set budgets and alerts, and track unit costs per service and per tenant.

**Q39. Is scale to zero worth it?**
Yes for dev/test, internal tools, and spiky event-driven workloads. Not for latency-critical services unless cold start is acceptable.

### Process

**Q40. How do we know when to scale?**
Define SLOs and watch saturation signals (CPU, queue age, connection usage, RU consumption, p95 latency). Combine reactive autoscaling with proactive load testing and scheduled scaling for known events (sales, launches, month-end).

**Q41. How do we prepare for a big launch or seasonal peak?**
Forecast traffic, load test beyond forecast, request quota increases early, pre-scale (raise minimum replicas and database tier), freeze risky changes, prepare runbooks and an incident team, enable extra monitoring and dashboards, and rehearse failure scenarios.

**Q42. What are Azure quota and limit gotchas?**
vCPU quotas per region and VM family, IP address availability in subnets, public IP and load balancer limits, SNAT ports, Service Bus and Event Hubs throughput units/partitions, Cosmos DB account and partition limits, API Management tier limits, and Key Vault request throttling. Check and raise early; some increases take time.

**Q43. How do we handle a noisy neighbor?**
Resource requests/limits and quotas in Kubernetes, separate node pools or namespaces, per-tenant throttling, separate queues, and bulkheads.

**Q44. How do we keep services consistent without slowing teams?**
Provide templates, shared libraries for logging, tracing, resilience, and auth, golden-path pipelines, and guardrails with Azure Policy, while letting teams choose their implementation details.

**Q45. What metrics prove the architecture is working?**
DORA metrics (deployment frequency, lead time, change failure rate, time to restore), SLO attainment, cost per transaction, incident count and MTTR, and developer satisfaction.

---

## 18A. What's New (2025-2026)

Recent platform changes that interviewers and design reviews now expect you to know.

| Area | Change | What to do |
|---|---|---|
| **Kubernetes ingress** | `ingress-nginx` reached end of life on 24 March 2026. AKS patches its managed NGINX (Application Routing add-on) only until 30 November 2026. | Move to the **Gateway API**: Application Gateway for Containers, Application Routing in Gateway API mode, or Istio. Use `ingress2gateway` to convert manifests. |
| **AKS** | **AKS Automatic** (opinionated, production-ready defaults) and **node auto-provisioning** (Karpenter-based) are mainstream. | Start with AKS Automatic unless you need custom node and networking control. |
| **Redis** | **Azure Managed Redis** replaces Azure Cache for Redis. Enterprise tiers retire in 2027; Basic/Standard/Premium on 30 Sept 2028. | Plan migrations now. Clients need only an endpoint change, but test clustering-policy differences. |
| **Functions** | Flex Consumption is the recommended serverless plan. The .NET in-process model reached end of support on 10 Nov 2026. | Use isolated worker apps on Flex Consumption. |
| **.NET** | .NET 8 and 9 reached end of support on 10 Nov 2026. **.NET 10 is the LTS** (supported to Nov 2028), and **.NET 11** (STS, C# 15) shipped on 10 Nov 2026. | Standardise services on .NET 10. Adopt .NET 11 only if you accept the shorter STS support window. |
| **Local dev** | **Aspire** gives code-first app composition, service discovery and an OTel dashboard. | Use it for inner-loop development and integration tests. |
| **AI workloads** | Many microservices now call LLMs (Azure OpenAI / Microsoft Foundry models). | See the AI scaling notes below. |

### Scaling services that call LLMs

- **Capacity units differ:** model throughput is measured in **tokens per minute (TPM)**. Pay-as-you-go deployments are rate-limited and can return 429s. **Provisioned throughput (PTU)** gives predictable latency for steady load.
- **AI gateway in APIM:** use the token-limit policies (`llm-token-limit` / `azure-openai-token-limit`) for per-consumer token quotas, plus token metrics emission. Load-balance across multiple model deployments or regions with circuit breaking, and spill over from PTU to pay-as-you-go.
- **Semantic caching:** cache responses for semantically similar prompts (APIM semantic cache with Redis vector search) to cut cost and latency. Never share cached answers across tenants or permission boundaries.
- **Async by default:** long generations, batch summarisation and document extraction belong on queues (Service Bus), with streaming (SSE) only for interactive UX.
- **Observability:** record tokens in and out, model and deployment, latency to first token, and cost per request. OpenTelemetry has GenAI semantic conventions for this.
- **Safety and security:** treat model output as untrusted input. Apply content filters, prompt-injection defences and least-privilege tool access for agents (see the Auth guide, §9.4).

**Q46. How would you scale a feature that calls an LLM for every request?**
Measure tokens per request and requests per second to get TPM. Put an AI gateway (APIM) in front of multiple deployments with token quotas and failover. Cache aggressively, including semantic caching where it is safe. Move non-interactive work to queues with KEDA-scaled workers. Use PTU for the steady baseline and pay-as-you-go for burst. Treat model 429s like any other throttled dependency: back off with jitter, use a circuit breaker, and degrade gracefully.

**Q47. Ingress-nginx is retired. How do you migrate an AKS cluster?**
Inventory Ingress resources and the NGINX-specific annotations they use (rewrites, auth, rate limits), since those annotations do not carry over. Pick a Gateway API implementation, then convert manifests with `ingress2gateway` and review the output by hand. Run both controllers in parallel, shift DNS or traffic gradually, and validate TLS, timeouts, body-size limits and WAF behaviour before removing the old controller.

---

## 19. Checklists

### 19.1 Production readiness (per service)

- [ ] Stateless; state externalized
- [ ] Health endpoints (liveness, readiness, startup)
- [ ] Graceful shutdown implemented
- [ ] Resource requests and limits set
- [ ] Minimum 2 to 3 replicas across zones; PodDisruptionBudget
- [ ] Autoscaling configured and tested (including scale-down)
- [ ] Timeouts, retries with backoff and jitter, circuit breaker
- [ ] Idempotent handlers and safe retries
- [ ] Structured logging, metrics, tracing with correlation IDs
- [ ] SLOs and alerts defined; runbook written
- [ ] Secrets in Key Vault; managed identity used
- [ ] Dependencies scanned; image signed
- [ ] Load tested at expected peak and beyond
- [ ] Rollback tested
- [ ] Cost and ownership tags applied

### 19.2 Data layer

- [ ] Right store for the workload
- [ ] Indexes and query plans reviewed
- [ ] Connection pooling and limits configured
- [ ] Read scaling plan (replicas, cache, CQRS)
- [ ] Partition strategy documented (for Cosmos DB or sharded data)
- [ ] Backup, restore, and geo-redundancy tested
- [ ] Migration strategy is backward compatible

### 19.3 Launch readiness

- [ ] Capacity forecast and load test results reviewed
- [ ] Quotas raised in all required regions
- [ ] Pre-scaling plan in place
- [ ] Dashboards and alerts verified
- [ ] On-call schedule and escalation path confirmed
- [ ] DR and failover tested recently
- [ ] Communication plan and status page ready

---

## 20. Glossary

| Term | Meaning |
|---|---|
| **AKS** | Azure Kubernetes Service |
| **ACA** | Azure Container Apps |
| **APIM** | Azure API Management |
| **HPA** | Horizontal Pod Autoscaler |
| **KEDA** | Kubernetes Event-Driven Autoscaling |
| **RU/s** | Request Units per second (Cosmos DB throughput) |
| **SLO / SLA / SLI** | Service level objective / agreement / indicator |
| **RTO / RPO** | Recovery time objective / recovery point objective |
| **CQRS** | Command Query Responsibility Segregation |
| **DLQ** | Dead-letter queue |
| **Saga** | Sequence of local transactions coordinated by events or an orchestrator, with compensation |
| **Outbox** | Pattern storing outgoing messages in the same transaction as data changes |
| **Bulkhead** | Isolation of resources to contain failures |
| **IaC** | Infrastructure as Code |
| **GitOps** | Declarative operations driven from Git |
| **WAF** | Web Application Firewall |
| **mTLS** | Mutual TLS |
| **DORA** | DevOps Research and Assessment metrics |
| **Gateway API** | Kubernetes' successor to the Ingress resource (`Gateway`, `HTTPRoute`) |
| **PTU / TPM** | Provisioned throughput units / tokens per minute (LLM capacity) |

---

## Recommended Further Reading

- Azure Well-Architected Framework (Reliability, Security, Cost Optimization, Operational Excellence, Performance Efficiency)
- Azure Architecture Center: microservices, AKS baseline, and cloud design patterns
- Microsoft's .NET microservices architecture guidance
- Site Reliability Engineering (Google) for SLOs and alerting philosophy
- Designing Data-Intensive Applications (Martin Kleppmann) for data and distributed systems fundamentals
