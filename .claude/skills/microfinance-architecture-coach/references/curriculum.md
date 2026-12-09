# Curriculum

Each section is small: one pattern or concept, about 30–60 minutes for the learner, including the exercise.

| # | Section | Pattern / concept | Builds | Learner exercise |
|---|---|---|---|---|
| 01 | Domain discovery | DDD strategic design: subdomains, bounded contexts, ubiquitous language, core vs supporting vs generic | `docs/01-domain-discovery.md` | Write the glossary for one bounded context |
| 02 | Rich domain model | Entities, value objects, aggregates, invariants, factory methods, strongly typed IDs | `Loan` aggregate + `Money` | Write the `SavingsAccount` aggregate |
| 03 | Domain events | Raising events inside aggregates; why not call services from the domain | `LoanDisbursed`, `RepaymentRecorded` events | Events for `SavingsAccount` |
| 04 | Result vs exceptions | Expected failures (business rules) vs bugs; `Result<T>` pattern | Refactor one rule to `Result` | Apply to `SavingsAccount.Withdraw` |
| 05 | Clean / Onion architecture | Layers and the dependency rule: Domain ← Application ← Infrastructure / Api | Solution structure + architecture tests | Explain the dependency direction for a new feature |
| 06 | Application layer: use cases | Commands, queries, handlers (CQRS-lite), no MediatR | `ApplyForLoan`, `GetLoanById` | `OpenSavingsAccount` command |
| 07 | Persistence | Repository + Unit of Work with EF Core 10; mapping value objects and owned types; optimistic concurrency | `LoanRepository`, `MicrofinanceDbContext` | Map `SavingsAccount` |
| 08 | Web API design | Minimal APIs vs controllers, DTOs, validation, ProblemDetails, status codes, idempotency keys for payments | `/loans` endpoints | `/savings-accounts` endpoints |
| 09 | Security | Authentication (OIDC/JWT), role- and policy-based authorization (loan officer, branch manager), resource-based checks (only your branch) | Policies + tests | Policy for approving loans above a limit |
| 10 | Cross-cutting concerns | Logging, OpenTelemetry tracing, global error handling, decorators for handlers | Logging/validation decorators | Audit decorator |
| 11 | Integration between contexts | Integration events, transactional outbox, idempotent consumers | Outbox for `LoanDisbursed` → Accounting | Consumer that posts a journal entry |
| 12 | Testing strategy | Unit tests for domain, integration tests with `WebApplicationFactory` + Testcontainers, architecture tests | Test projects | Integration test for an endpoint |
| 13 | React architecture | Feature folders, API client from OpenAPI, server state with TanStack Query vs client state | Loan list + details pages | Savings account page |
| 14 | React forms and validation | React Hook Form + Zod; mapping API ProblemDetails to form errors | Loan application form | Deposit form |
| 15 | React auth and routing | OIDC login, protected routes, role-based UI (UI hides, API enforces) | Login + guarded routes | Branch-manager-only page |
| 16 | Read models and reporting | CQRS read side, projections, PAR (portfolio at risk) dashboard | PAR30 query + chart | Collection efficiency report |
| 17 | Resilience and scale | Caching, rate limiting, retries with Polly, background jobs (daily overdue calculation) | Overdue job | Reminder SMS job design |
| 18 | Modular monolith vs microservices | When to split; module boundaries; data ownership | Architecture decision record (ADR) | Write an ADR for splitting Collections |

## PROGRESS.md template

```markdown
# Microfinance Lab: Progress

| # | Section | Lesson | Exercise | Review |
|---|---|---|---|---|
| 01 | Domain discovery | ⬜ | ⬜ | ⬜ |
| 02 | Rich domain model | ⬜ | ⬜ | ⬜ |
| ... | | | | |

Legend: ⬜ not started · 🟡 in progress · ✅ done

## Watch list (recurring mistakes)
- (none yet)

## Notes
```
