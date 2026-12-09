# 02. Rich Domain Model: Entities, Value Objects and Aggregates

> **Pattern:** DDD tactical design: entity, value object, aggregate, invariants, factory method, strongly typed ID · **Builds:** the `Loan` aggregate and `Money` · **Time:** ~60 min + exercise

## 1. The problem

The most common way people write this class is an **anemic model**: just data, with the rules somewhere else.

```csharp
// ❌ Anemic: a bag of properties
public class Loan
{
    public Guid Id { get; set; }
    public Guid BorrowerId { get; set; }
    public double Amount { get; set; }        // double for money!
    public int Status { get; set; }           // what does 4 mean?
    public List<Installment> Installments { get; set; } = new();
}

// The rules live in a service...
public class LoanService
{
    public void Disburse(Loan loan)
    {
        if (loan.Status != 2) throw new Exception("Not approved");
        loan.Status = 4;
        // build schedule...
    }
}
```

What goes wrong:
- **Anyone can break the rules:** `loan.Status = 4;` anywhere in the code skips approval. `loan.Installments.Clear()` deletes the schedule.
- **Rules are scattered:** the controller checks the amount, the service checks the status, the import job checks neither.
- **`double` for money:** `0.1 + 0.2 != 0.3`. Over thousands of repayments, the books stop balancing.
- **Magic numbers and swapped IDs:** `Status = 4`; passing a `loanId` where a `borrowerId` is expected compiles fine.

## 2. The idea

Put the **data and the rules that protect it together**, in the same class. The class guarantees it is **always valid**.

**Entity:** an object with an **identity** that stays the same over time. A loan is the same loan after a repayment. Equal if the IDs are equal.

**Value object:** an object defined only by its **values**, with no identity. 500 INR is 500 INR; it doesn't matter "which" 500 INR. **Immutable** and equal if the values are equal. Examples: `Money`, `InterestRate`, `PhoneNumber`, `Address`, `DateRange`.

**Invariant:** a rule that must **always** be true. "Installments add up to the total repayable", "a closed loan has no outstanding balance".

**Aggregate:** a cluster of objects that must stay consistent together, treated as one unit, with one **aggregate root** as its only entry point. The `Loan` (root) plus its `Installment`s form an aggregate. Outside code calls `loan.RecordRepayment(...)`; it never changes an installment directly. One aggregate is saved in **one transaction**.

```
            ┌───────────────── Loan aggregate ─────────────────┐
 outside ──►│  Loan (root)                                     │
 code       │   - Status, Principal (Money), BorrowerId (ID)   │
            │   - Approve(), Disburse(), RecordRepayment()     │
            │        │ owns                                    │
            │        ▼                                         │
            │  Installment 1..n  (internal changes only)       │
            └──────────────────────────────────────────────────┘
                       │ refers by ID only
                       ▼
                 BorrowerId  ──► (Borrower is a different aggregate)
```

## 3. Why we do it (benefits)

| Benefit | What it means here |
|---|---|
| **Always valid** | A `Loan` object cannot exist with a negative amount or a disbursed status without a schedule |
| **One place for each rule** | "Can't disburse before approval" lives in `Loan.Disburse`; API, batch jobs and imports all go through it |
| **Readable, business-shaped code** | `loan.Approve(); loan.Disburse(date);` reads like the business process |
| **Easy, fast unit tests** | No database or web server needed; [LoanTests.cs](../backend/tests/Microfinance.Domain.Tests/LoanTests.cs) runs 28 tests in under a second |
| **Fewer bugs from types** | `Money` prevents currency mixing; `LoanId` vs `BorrowerId` can't be swapped |
| **Safe to change** | Logic isn't copied in five places, so changing a rule means changing one method |

## 4. Trade-offs and when not to use it

- **More code up front** than a class with public setters.
- **Persistence needs care:** EF Core must be configured to handle private setters, value objects and private collections (lesson 07 shows how; it works well).
- **Not for simple CRUD.** A `Branch` with a name and address, edited in an admin screen, doesn't need an aggregate with methods. Use rich models where there are **real business rules** (loans, savings, collections).
- **Aggregate size matters.** Too big (Borrower containing all their Loans containing all Repayments) means slow loading and locking conflicts. Keep aggregates small, and refer to other aggregates by ID.

## 5. The code

Files in [backend/src/Microfinance.Domain](../backend/src/Microfinance.Domain):

| File | What it shows |
|---|---|
| [Common/Money.cs](../backend/src/Microfinance.Domain/Common/Money.cs) | Value object: immutable, validated, same-currency maths, rounding rule |
| [Common/Entity.cs](../backend/src/Microfinance.Domain/Common/Entity.cs) | Base class: equality by ID |
| [Common/DomainException.cs](../backend/src/Microfinance.Domain/Common/DomainException.cs) | Business-rule failures vs bugs |
| [Borrowers/BorrowerId.cs](../backend/src/Microfinance.Domain/Borrowers/BorrowerId.cs), [Loans/LoanId.cs](../backend/src/Microfinance.Domain/Loans/LoanId.cs) | Strongly typed IDs |
| [Loans/LoanStatus.cs](../backend/src/Microfinance.Domain/Loans/LoanStatus.cs) | The allowed life cycle |
| [Loans/Loan.cs](../backend/src/Microfinance.Domain/Loans/Loan.cs) | **The aggregate root, the main reference for your exercise** |
| [Loans/Installment.cs](../backend/src/Microfinance.Domain/Loans/Installment.cs) | Entity inside the aggregate, changed only through the root |

### Walkthrough of the key decisions in `Loan`

**1. Private constructor + a factory method named in business language**

```csharp
private Loan(...) : base(id) { ... Status = LoanStatus.Applied; }

public static Loan Apply(BorrowerId borrowerId, Money principal, decimal annualInterestRatePercent,
                         int termInMonths, DateOnly appliedOn)
{
    if (principal.IsZero) throw new DomainException("The loan amount must be greater than zero.");
    ...
    return new Loan(LoanId.New(), ...);
}
```

*Why:* nobody can create a half-filled loan with `new Loan { }`. All validation happens before the object exists. And `Loan.Apply(...)` says what's happening in business terms.

**2. No public setters: state changes through business methods**

```csharp
public LoanStatus Status { get; private set; }

public void Disburse(DateOnly disbursedOn)
{
    EnsureStatus(LoanStatus.Approved, "disburse");   // guard the state transition
    if (disbursedOn < AppliedOn) throw new DomainException("...");
    DisbursedOn = disbursedOn;
    BuildSchedule(disbursedOn);                      // the invariant: disbursed ⇒ has a schedule
    Status = LoanStatus.Disbursed;
}
```

*Why:* the only way to reach `Disbursed` is through this method, so the rules can't be skipped. Notice the order: **check everything first, then change state.** If a check fails, nothing has changed.

**3. The collection is private; outside code gets a read-only view**

```csharp
private readonly List<Installment> _installments = [];
public IReadOnlyList<Installment> Installments => _installments.AsReadOnly();
```

*Why:* returning the `List` would let callers `Add` or `Clear` installments. `AsReadOnly()` returns a wrapper, so even casting it back to `List` doesn't work (there's a test for this).

**4. Child entities are changed only by the root**

```csharp
internal Money ApplyPayment(Money available, DateOnly paidOn)   // in Installment: internal, not public
```

*Why:* the rule "pay the oldest installment first, close the loan when everything is paid" belongs to the loan as a whole. If code could pay installment 5 directly, the loan's status could become wrong.

**5. Other aggregates by ID, not by object**

```csharp
public BorrowerId BorrowerId { get; }      // ✅ not: public Borrower Borrower { get; set; }
```

*Why:* the borrower has their own rules and life cycle. Holding the whole object would tempt code to change the borrower inside a loan transaction, and loading a loan would drag in the borrower and everything attached to them.

**6. Dates come in as parameters**

*Why:* `DateTime.Now` inside the domain makes tests depend on the clock, and causes time-zone bugs (when is "today" for a branch in another time zone?). The application layer decides "now", or uses `TimeProvider`.

**7. `Money` instead of `decimal`, `decimal` instead of `double`**

*Why:* `decimal` stores 0.1 exactly; `double` doesn't. `Money` adds the currency and the rounding rule, in one place.

### Run the tests

```bash
cd MicrofinanceLab/backend
dotnet test          # 28 tests pass
```

Read [LoanTests.cs](../backend/tests/Microfinance.Domain.Tests/LoanTests.cs). The test names are the business rules in plain sentences.

## 6. Your exercise: the `SavingsAccount` aggregate

Microfinance clients often save small amounts weekly. Build the **SavingsAccount** aggregate, following the `Loan` example.

**Where:**
- `backend/src/Microfinance.Domain/Savings/` for `SavingsAccount.cs`, `SavingsAccountId.cs`, `SavingsAccountStatus.cs`, and a `SavingsTransaction` type for the history.
- `backend/tests/Microfinance.Domain.Tests/SavingsAccountTests.cs` for your tests.

**Business rules:**

| # | Rule |
|---|---|
| 1 | An account is **opened** for a borrower with an **opening deposit** of at least **100** (in the account's currency) and an opening date. |
| 2 | A new account is **Active**, and its **balance** equals the opening deposit. |
| 3 | **Deposit:** amount greater than zero, same currency as the account. Allowed when Active **or Frozen** (a frozen account can still receive money). |
| 4 | **Withdraw:** amount greater than zero, same currency, only when **Active**. The balance after withdrawal must stay at or above the **minimum balance of 100**. |
| 5 | **Freeze** (e.g. KYC problem or court order) needs a reason and is only allowed when Active. **Unfreeze** is only allowed when Frozen. |
| 6 | **Close** is only allowed when Active. It pays out the whole remaining balance (return it as `Money`), sets the balance to zero, and the account becomes **Closed**. A closed account allows nothing. |
| 7 | Every deposit, withdrawal and closure is recorded in a **transaction history** (type, amount, date, balance after). The history is read-only from outside. |
| 8 | Transactions cannot be dated before the opening date. |

**Acceptance criteria (write these as tests):**
- Opening with 99 fails; with 100 succeeds and the history has one deposit.
- Deposit to a frozen account works; withdrawal from a frozen account fails.
- Withdrawing so that the balance would drop below 100 fails, and the balance is unchanged.
- Withdrawing in USD from an INR account fails.
- Close returns the full balance, sets it to zero, and further deposits fail.
- The history cannot be modified from outside.
- At least one test for each rule in the table.

<details>
<summary>Hints (open only if stuck)</summary>

- Copy the *shape* of `Loan`: private constructor, `public static SavingsAccount Open(...)`, `EnsureStatus` helper, `private readonly List<...>` + `IReadOnlyList` property.
- `SavingsTransaction` is a good candidate for a **value object** (a `record`): a past transaction never changes.
- Put the 100 minimum in a `public static readonly Money`? Careful: Money has a currency. Consider a `decimal` constant and create the `Money` in the account's currency.
- Check everything **before** changing the balance.

</details>

When your tests pass, ask: **"review my SavingsAccount"**.

## 7. Interview questions

**Q1. What's the difference between an entity and a value object?**
An entity has an identity that persists while its data changes. A loan stays the same loan after a repayment, and two loans are equal only if they have the same ID. A value object has no identity: it's defined by its values, is immutable, and two are equal if their values are equal. `Money(500, INR)` equals any other `Money(500, INR)`. Prefer value objects where possible: they are simpler, thread-safe and easy to test.

**Q2. What is an aggregate, and why have an aggregate root?**
A group of objects that must be consistent together, changed and saved as one unit in one transaction. The root is the only entry point, so it can enforce all the invariants. For example, the Loan decides how a repayment is spread over installments and when the loan closes. If outside code could change installments directly, the loan's status and balance could become inconsistent.

**Q3. What is an anemic domain model, and why is it considered an anti-pattern?**
Classes that only hold data (public getters and setters), with all logic in service classes. It throws away the main benefit of object orientation, keeping data and behaviour together. Rules get duplicated or skipped, and objects can be put into invalid states. It's fine for simple CRUD; it's a problem where there are real business rules.

**Q4. How do you decide aggregate boundaries?**
By what must be **immediately consistent** in one transaction. Installments must always match their loan, so they're in the Loan aggregate. A borrower's details and their loans don't need to change atomically, so they're separate aggregates linked by ID. Keep aggregates small: large aggregates cause slow loading and concurrency conflicts. Use domain events for consistency *between* aggregates (eventual consistency).

**Q5. Why reference other aggregates by ID?**
It keeps aggregates small and independent. It prevents one transaction from changing two aggregates, avoids loading large object graphs, and makes it possible to later move an aggregate into another service or database.

**Q6. Why use a static factory method instead of a public constructor?**
It can have a business name (`Loan.Apply`), validate before creating, return different types or a `Result`, and keep the constructor private so no invalid object can be created. EF Core can still use the private constructor when loading from the database.

**Q7. Why not use `double` for money? Why a `Money` value object?**
`double` is binary floating point and can't represent most decimal fractions exactly, so rounding errors accumulate. `decimal` is exact for base-10 amounts. A `Money` value object adds the currency (so you can't add INR to USD), a single rounding rule, and validation, instead of repeating them everywhere.

**Q8. Where should validation happen: API, application or domain?**
All three, for different reasons. The API validates **shape** (required fields, formats) to give quick, friendly errors. The domain enforces **business invariants**, because it's the only place that can't be bypassed: imports, batch jobs and future APIs all go through it. The application layer checks things that need other data, such as "does this borrower exist and have verified KYC?".

**Q9. What are strongly typed IDs, and what's the cost?**
Small wrapper types such as `LoanId(Guid)` instead of raw `Guid`. The compiler then catches swapped IDs. The cost is a little mapping code for EF Core (value converters) and JSON. That cost is small, and it prevents a whole class of bugs.

## 8. Key takeaway

**Put the rules inside the objects that own the data, make invalid states impossible to create, and let the aggregate root be the only way in.**
