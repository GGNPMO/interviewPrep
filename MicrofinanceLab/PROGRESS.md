# Microfinance Lab: Progress

| # | Section | Lesson | Exercise | Review |
|---|---|---|---|---|
| 01 | Domain discovery | ✅ [lesson](docs/01-domain-discovery.md) | ⬜ Savings glossary | ⬜ |
| 02 | Rich domain model | ✅ [lesson](docs/02-rich-domain-model.md) | ⬜ `SavingsAccount` aggregate | ⬜ |
| 03 | Domain events | ⬜ | ⬜ | ⬜ |
| 04 | Result vs exceptions | ⬜ | ⬜ | ⬜ |
| 05 | Clean / Onion architecture | ⬜ | ⬜ | ⬜ |
| 06 | Application layer: use cases | ⬜ | ⬜ | ⬜ |
| 07 | Persistence (EF Core) | ⬜ | ⬜ | ⬜ |
| 08 | Web API design | ⬜ | ⬜ | ⬜ |
| 09 | Security | ⬜ | ⬜ | ⬜ |
| 10 | Cross-cutting concerns | ⬜ | ⬜ | ⬜ |
| 11 | Integration between contexts (outbox) | ⬜ | ⬜ | ⬜ |
| 12 | Testing strategy | ⬜ | ⬜ | ⬜ |
| 13 | React architecture | ⬜ | ⬜ | ⬜ |
| 14 | React forms and validation | ⬜ | ⬜ | ⬜ |
| 15 | React auth and routing | ⬜ | ⬜ | ⬜ |
| 16 | Read models and reporting | ⬜ | ⬜ | ⬜ |
| 17 | Resilience and scale | ⬜ | ⬜ | ⬜ |
| 18 | Modular monolith vs microservices | ⬜ | ⬜ | ⬜ |

Legend: ⬜ not started · 🟡 in progress · ✅ done

## Watch list (recurring mistakes)
From the review of `interviewPractice/src/MyProject.Domain/Loan/Loan.cs` (2026-12-09):
- Public setters on domain classes (anemic model); empty behaviour methods.
- Wrong types: `int` for money, `bool` for a multi-state status.
- Naming: lowercase class name (`loan`), typos/inconsistent casing in methods (`LoanaReject`), redundant prefixes (`Loanapprove` → `Approve`).
- Missing domain data: borrower, branch, rate, term, dates, schedule.

## Notes
- 2026-12-09: Lessons 01 and 02 created. Reference code: `Loan` aggregate + `Money` (28 tests passing).
