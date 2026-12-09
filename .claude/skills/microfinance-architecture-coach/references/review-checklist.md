# Review checklist

Check the items relevant to the section being practised first, then the general ones. Only report real findings.

## Domain model (sections 02–04)

| Check | Typical mistake | Why it matters |
|---|---|---|
| Encapsulation | `public set` on properties; public mutable `List<T>` | Anyone can put the object into an invalid state (negative balance, paid installment set back to unpaid) |
| Invariants enforced | Rules checked in the controller/service, not in the class | Rules get duplicated or forgotten; the domain object can't be trusted |
| Valid on creation | Public parameterless constructor + setters | Half-built objects exist; use a constructor or static factory that validates |
| State transitions guarded | `Withdraw` works on a closed account; `Approve` works twice | Real money moves in the wrong state |
| Money type | `double`/`float` for money; `decimal` without currency; no rounding rule | Rounding errors; mixing currencies |
| Value objects | Primitive obsession: `string phone`, `decimal amount`, `Guid id` everywhere | Validation scattered; parameters easy to swap (`borrowerId` passed as `loanId`) |
| Strongly typed IDs | `Guid` for every ID | Compiler can't catch wrong-ID bugs |
| Time | `DateTime.Now` / `DateTime.UtcNow` inside the domain | Untestable; time zone bugs. Pass the date in or use `TimeProvider` |
| Collections | Exposing `List<T>` | Callers bypass the aggregate's rules. Expose `IReadOnlyList<T>`, mutate through methods |
| Aggregate boundary | Holding another aggregate's object (`Borrower Borrower`) instead of its ID | Huge object graphs, transactions across aggregates, loading problems |
| Anemic model | Class with only properties; logic in a `...Service` | Not object-oriented; rules spread around |
| Ubiquitous language | Names like `Data`, `Info`, `Process()`, `Update()` | Business people and code don't speak the same language; use `Disburse`, `RecordRepayment` |
| Framework dependencies | EF Core, ASP.NET or JSON attributes in the domain | The core of the system is tied to frameworks; harder to test and change |
| Exceptions | `throw new Exception("error")`; generic messages | Callers can't distinguish business-rule failures from bugs. Use `DomainException` (or `Result`) with clear messages |
| Domain events | Calling email/SMS/accounting directly from the domain | Domain depends on infrastructure; side effects happen even if the transaction fails |
| Null safety | Nullable warnings ignored; `null!` | Hidden `NullReferenceException`s |
| Tests | No tests, or only happy path | Rules aren't proven; refactoring is risky |

## Application / API (sections 05–12)

| Check | Typical mistake |
|---|---|
| Thin endpoints/controllers | Business logic in controllers |
| DTOs | Returning domain entities or EF entities directly from the API |
| Validation | Only on the client; or duplicated domain rules with different limits |
| Errors | 500 for business-rule failures; no ProblemDetails |
| Status codes | 200 for create (should be 201 + Location); 404 vs 403 confusion |
| Transactions | Saving in multiple places in one use case; no Unit of Work |
| Async | `.Result`, `async void`, missing `CancellationToken` |
| Security | Authorization only in the UI; no resource check (other branch's loans); IDs guessable without checks |
| Idempotency | Repayment endpoint that double-charges on retry |
| Concurrency | No concurrency token; two officers update the same loan |
| Logging | Logging personal data (national ID, phone) or secrets |
| Dependency direction | Domain/Application referencing Infrastructure |

## React (sections 13–15)

| Check | Typical mistake |
|---|---|
| Server state | `useEffect` + `useState` fetching instead of TanStack Query (no caching, race conditions) |
| Folder structure | Everything in `components/`; no feature folders |
| Types | `any`; hand-written API types that drift from the API |
| Forms | Uncontrolled validation; error messages not linked to inputs (accessibility) |
| Money display | Floating-point maths in JS; not using `Intl.NumberFormat` |
| Auth | Tokens in `localStorage` without considering XSS; role checks only in UI |
| Components | Giant components; prop drilling where composition or context fits |

## General

- Naming, readability, small methods.
- No dead code or commented-out code.
- Consistent with the reference code style in the workspace.
- Builds without warnings; tests pass.
