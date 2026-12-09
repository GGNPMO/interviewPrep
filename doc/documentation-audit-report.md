# Documentation Audit Report

## Scope

This audit covers the four documents named for this task. The documents were kept separate and were not merged. The pasted master prompt was used as the audit specification.

| Document | Focus |
|---|---|
| [Auth-Architecture-Guide.md](./Auth-Architecture-Guide.md) | Authentication, authorization and security architecture |
| [cleanArch.md](./cleanArch.md) | CQRS, event sourcing and event-driven design |
| [MvcAuthentcationFlow.md](./MvcAuthentcationFlow.md) | ASP.NET Core MVC authentication and microservice communication |
| [SQL-Complex-Query-Interview-Guide.md](./SQL-Complex-Query-Interview-Guide.md) | Advanced SQL Server queries, performance and interviews |

## Findings and corrections

| Document | Issue identified | Severity | Recommended correction | Status |
|---|---|---:|---|---|
| Auth-Architecture-Guide.md | The authorization example treated `scope` as one exact claim value. Many OAuth providers emit scopes as a space-delimited value, so the example could deny a valid token or encourage provider-specific assumptions. | High | Parse all `scope` claim values into individual scopes, or use a tested custom authorization requirement/claim transformation. | Completed |
| Auth-Architecture-Guide.md | The guide had strong protocol coverage but did not show a systematic authorization test matrix or sufficiently explain claim freshness after role/revocation changes. | Medium | Added authorization matrix examples and revocation/claim-freshness trade-offs. | Completed |
| MvcAuthentcationFlow.md | Multiple policy examples used exact `RequireClaim("scope", "...")` checks without explaining provider claim shape. | High | Updated the examples to split space-delimited scope values and added the implementation caveat. | Completed |
| MvcAuthentcationFlow.md | Async-message guidance described claims as being embedded in message headers, which can be misread as trusted authorization data. | High | Replaced it with verifiable metadata and consumer-side re-authorization guidance. | Completed |
| MvcAuthentcationFlow.md | `AddStandardResilienceHandler` was presented as a generic retry/timeout solution without warning that default retries must be reviewed for non-idempotent operations. | Medium | Added package/version and idempotency caveats. | Completed |
| cleanArch.md | Event schema metadata and user authorization context needed a clearer trust boundary. | High | Clarified that message headers are non-authoritative unless authenticated/integrity-protected, and that consumers re-authorize sensitive actions. | Completed |
| cleanArch.md | The outbox relay example acknowledged multiple relays but did not sufficiently distinguish row locking from durable work claiming. | High | Added lease/claim-state guidance and reiterated that duplicate delivery remains possible after publish-before-mark. | Completed |
| SQL-Complex-Query-Interview-Guide.md | The guide covered query tuning and concurrency but lacked a dedicated SQL Server HA, backup/restore and RPO/RTO section. | Medium | Added HA/DR boundaries, backup examples and restore-validation questions. | Completed |
| All four documents | Current examples are conceptual interview material, not a buildable application or executable test suite. | Medium | Keep examples clearly labeled as conceptual and manually compile/test snippets before using them in production training. | Requires manual verification |

## Accuracy notes

- `AddStandardResilienceHandler` is a real `Microsoft.Extensions.Http.Resilience` extension available as a package for modern .NET versions, including .NET 8. Its defaults still require review per client and operation.
- ASP.NET Core authorization policies, fallback policies and scheme selection are framework behaviors that should be checked against the target ASP.NET Core version when converting examples into code.
- Data Protection key persistence, shared key rings and deployment-slot behavior depend on hosting configuration and must be verified in the actual environment.
- Scope claim shape is provider-dependent; the updated examples deliberately avoid assuming a single universal claim representation.

## Remaining gaps

1. No repository-wide audit beyond the four named documents was performed in this task.
2. Code snippets were statically reviewed but not compiled against a specific `.csproj`, package version or identity provider.
3. Mermaid diagrams, if present in the source documents, still require rendering validation in the target Markdown viewer.
4. Provider-specific OAuth/OIDC behavior, SQL Server edition features and cloud service configuration require environment-specific verification.
5. Personal project metrics and STAR examples remain intentionally absent; the candidate must replace placeholders with truthful experience.

---

# Currency Audit - November 2026

## Scope

All eight content documents were reviewed for outdated versions, retired products and missing recent concepts: the four above plus [Azure-Microservices-Scaling-Guide.md](./Azure-Microservices-Scaling-Guide.md), [DesignEclaim.md](./DesignEclaim.md), [README-react-interview.md](./README-react-interview.md) and [pythonredme.md](./pythonredme.md). Release dates for .NET 11, Python 3.15, React 19.3, Next.js 16, SQL Server 2025, the OWASP Top 10:2025, the ingress-nginx retirement and the Azure Cache for Redis retirement were checked against web sources on 29 Nov 2026.

## Findings and corrections

| Document | Outdated or missing | Severity | Correction |
|---|---|---:|---|
| All .NET documents | ".NET 8+" baseline; .NET 8 and 9 reached end of support on 10 Nov 2026 | High | Baseline moved to .NET 10 LTS; .NET 11 STS noted |
| Auth-Architecture-Guide.md | OWASP Top 10 listed the 2021 categories | High | Replaced with Top 10:2025 table (A03 supply chain, A10 exceptional conditions, SSRF in A01) plus LLM/agentic lists |
| Auth, MVC | Password guidance pre-dated NIST 800-63B-4; Identity sample used 12-char + composition | Medium | 15+ chars single-factor, no composition or rotation; sample updated |
| Auth, MVC | Passkeys described as needing extra libraries | Medium | Built-in ASP.NET Core Identity passkeys (.NET 10) |
| Auth, MVC | OAuth guidance referenced only the OAuth 2.1 draft | Medium | Added RFC 9700, PAR (automatic in .NET 9+), RFC 9068, RFC 8707, RFC 9728 |
| Auth | MCP/agent authorization described as an emerging direction | Medium | Concrete MCP authorization rules (resource server, no token pass-through, CIMD) |
| Azure guide | AGIC/NGINX ingress recommended; ingress-nginx retired Mar 2026 | High | Gateway API, Application Gateway for Containers, migration FAQ |
| Azure guide, DesignEclaim | Azure Cache for Redis as primary cache | Medium | Azure Managed Redis with retirement dates |
| Azure guide | Functions plans/in-process model outdated | Medium | Flex Consumption; isolated worker (in-process out of support) |
| Azure guide | No guidance on LLM-backed workloads | Medium | Added TPM/PTU, APIM AI gateway, semantic caching, Q46 |
| cleanArch, MVC, DesignEclaim | Licensing caveat was vague | Medium | MediatR, AutoMapper, MassTransit v9 commercial; mediator-free CQRS example |
| cleanArch | Broker details pre-dated Kafka 4 / RabbitMQ 4 | Low | KRaft-only, share groups, quorum queues, CloudEvents, AsyncAPI 3 |
| React | Stopped at React 19.0; no Compiler 1.0, 19.2/19.3, Next.js 16, CRA deprecation | High | Added Activity, useEffectEvent, View Transitions, Compiler status, Next 16, React Router 7 |
| React | No RSC security guidance | High | CVE-2025-55182 (React2Shell), CVE-2025-29927, npm supply-chain worms |
| Python | Stopped at 3.11/3.12 features | High | Added 3.13-3.15: free-threading, t-strings, deferred annotations, subinterpreters, lazy imports, PEP 695/TypeIs, uv/Ruff/pylock.toml |
| SQL | Primary stack 2019/2022; no 2022/2025 syntax | Medium | New Part 9: IS DISTINCT FROM, GENERATE_SERIES, WINDOW, regex, JSON/vector types, optimized locking, PSP/OPPO |
| MVC, DesignEclaim | RFC 7807, Swashbuckle assumptions | Low | RFC 9457, built-in OpenAPI, Deprecation header |

## Remaining verification

- The Python 3.14 t-string example was reviewed but not executed (only Python 3.13 is available locally).
- C# and T-SQL snippets using .NET 10 / EF Core 10 / SQL Server 2025 features were not compiled or run.
- Preview-status features (SQL Server 2025 vector index and fuzzy matching, AKS Gateway API mode) should be rechecked before use.
- MassTransit v8 support-window dates and Azure Functions plan retirement dates should be confirmed on vendor pages before quoting them in an interview.
