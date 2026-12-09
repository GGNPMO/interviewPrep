# 01. Domain Discovery: What Does a Microfinance Company Do?

> **Pattern:** Domain-Driven Design (DDD), strategic part: subdomains, bounded contexts, ubiquitous language · **Builds:** the map of the system · **Time:** ~40 min

## 1. The problem

A team starts coding a "Microfinance System" with one big `Loan` class and one big database. Six months later:

- The **loan officer** thinks a "loan" starts when the borrower applies. **Accounting** thinks it starts when money leaves the bank. **Collections** only cares about loans that are late. One `Loan` class tries to serve all three, grows 3,000 lines long, and every change breaks someone.
- Nobody agrees on what "overdue" means: one day late, or 30 days?
- Changing the SMS reminder code requires retesting loan approval, because everything is tangled.

Before designing classes, we need a **map**: what are the different areas of the business, who owns them, and what words do they use?

## 2. The idea

**Domain** = the business area the software is for, here microfinance: small loans and savings for people and small businesses who don't have access to regular banks, often through field officers and borrower groups.

The domain is split into **subdomains**: separate areas of the business, each with its own experts, rules and vocabulary.

A **bounded context** is the software boundary around one model. Inside it, every word has exactly one meaning. "Loan" can mean slightly different things in different contexts, and that's fine, as long as each context is consistent inside.

**Ubiquitous language** = the shared vocabulary that business experts and developers both use, in conversations *and in code*. If loan officers say "disburse", the method is `Disburse()`, not `SendMoney()` or `UpdateStatus(4)`.

Subdomains are classified by business value:

| Type | Meaning | How to build it |
|---|---|---|
| **Core** | What makes this company different and successful | Build it yourself, with the best people and the richest design |
| **Supporting** | Needed for the core, specific to this business, but not a differentiator | Build simply, or customise something |
| **Generic** | Every company needs it; solved problems | **Buy or use an existing product/service**: don't reinvent |

## 3. The subdomains of a microfinance company

| # | Subdomain / bounded context | Type | What it does | Key concepts (future classes) | Example business rules |
|---|---|---|---|---|---|
| 1 | **Loan Origination** | Core | From application to approval | `LoanApplication`, `CreditAssessment`, `ApprovalDecision` | Approval limits per role; max loans per borrower; repayment capacity check |
| 2 | **Loan Servicing** (portfolio) | Core | Disbursement, repayment schedule, repayments, prepayment, rescheduling | `Loan`, `Installment`, `Repayment`, `RepaymentSchedule` | Payments clear the oldest installment first; a loan closes when fully repaid |
| 3 | **Collections & Recovery** | Core | Following up late payments, field visits, promises to pay, write-offs | `Delinquency`, `CollectionVisit`, `PromiseToPay` | A loan is in the "PAR30" bucket when 30+ days late; escalate after 3 missed visits |
| 4 | **Borrower (Client) Management** | Supporting | Onboarding, KYC (know your customer), household and business information | `Borrower`, `KycDocument`, `Household` | No disbursement without verified KYC; one borrower cannot be registered twice |
| 5 | **Groups & Centers** | Supporting | Group lending: joint-liability groups (JLG) or self-help groups (SHG) that meet at a "center" | `Group`, `GroupMember`, `Center`, `Meeting` | A group has 5–10 members; members guarantee each other's loans |
| 6 | **Savings & Deposits** | Supporting (core for some MFIs) | Savings accounts, recurring deposits, compulsory savings linked to loans | `SavingsAccount`, `Deposit`, `Withdrawal` | Minimum balance; frozen accounts can't withdraw |
| 7 | **Loan Products & Pricing** | Supporting | The catalogue of loan types and their terms | `LoanProduct`, `InterestMethod` (flat or declining), `Fee` | Each product has min/max amount, term and rate |
| 8 | **Branch & Field Operations** | Supporting | Branches, field (loan) officers, routes, daily cash | `Branch`, `FieldOfficer`, `CashBook` | An officer sees only their branch's borrowers |
| 9 | **Accounting / General Ledger** | Generic | Double-entry bookkeeping for every money movement | `JournalEntry`, `Account` | Debits equal credits; closed periods can't change |
| 10 | **Payments** | Generic | Bank transfers, mobile money, payment gateways, reconciliation | `PaymentInstruction`, `PaymentReceipt` | The same payment must never be recorded twice (idempotency) |
| 11 | **Credit Bureau & Risk** | Generic integration + core scoring | Bureau checks, risk scores, portfolio risk | `BureauReport`, `RiskScore` | Reject if the borrower already has too many active loans elsewhere |
| 12 | **Notifications** | Generic | SMS, WhatsApp and email reminders | `Notification`, `Template` | Reminder 3 days before each due date |
| 13 | **Identity & Access** | Generic | Staff login, roles (loan officer, branch manager, auditor) | `User`, `Role` | Use an identity provider (Entra ID, Keycloak…), don't build it |
| 14 | **Regulatory Reporting & Compliance** | Supporting | Reports for the regulator, anti-money-laundering checks, audit trail | `Report`, `AuditEntry` | Every change to a loan is audited |

### Context map: how the contexts talk

```
                 ┌──────────────────┐   approved   ┌────────────────────┐  overdue   ┌──────────────┐
  Borrower ────► │ Loan Origination │ ───────────► │  Loan Servicing    │ ─────────► │ Collections  │
  Management     └──────────────────┘   loan       │ (Loan, Installment)│  installments└──────────────┘
  (KYC ok?)               ▲                         └─────────┬──────────┘
                          │ product terms                     │ LoanDisbursed, RepaymentRecorded (events)
                 ┌────────┴─────────┐                         ▼
                 │  Loan Products   │               ┌────────────────────┐      ┌───────────────┐
                 └──────────────────┘               │    Accounting      │      │ Notifications │
                                                    │ (journal entries)  │      │ (SMS reminders)│
                                                    └────────────────────┘      └───────────────┘
```

Contexts communicate through **IDs** and **events** ("a loan was disbursed"), not by sharing classes or database tables. Lesson 03 (domain events) and lesson 11 (integration) build this.

### The same word, different meanings

| Word | In Loan Origination | In Loan Servicing | In Accounting |
|---|---|---|---|
| **Loan** | An application being assessed | A disbursed contract with a schedule | A receivable account balance |
| **Customer** | An applicant | A borrower with a repayment history | A sub-ledger account |
| **Overdue** | (not used) | An installment past its due date | An aged receivable bucket |

This is exactly why we draw boundaries: three small, clear models instead of one confused one.

### Starter glossary (ubiquitous language)

| Term | Meaning |
|---|---|
| **Borrower** | A person (or small business) who takes a loan |
| **Principal** | The amount lent |
| **Disbursement** | Paying the loan money out to the borrower |
| **Installment** | One scheduled repayment (amount + due date) |
| **Flat interest** | Interest calculated on the original principal for the whole term; simple, common in microfinance |
| **Declining-balance interest** | Interest calculated on what is still owed; fairer and cheaper for the borrower |
| **Tenure / term** | Length of the loan, e.g. 12 months |
| **Prepayment** | Paying back early |
| **Moratorium** | A period where repayments are paused (e.g. after a disaster) |
| **PAR30** | Portfolio at risk: % of outstanding loan money where a payment is 30+ days late. The key health metric of a microfinance institution (MFI) |
| **JLG** | Joint-liability group: borrowers who guarantee each other's loans |
| **Center meeting** | Regular meeting where a field officer meets groups and collects repayments |
| **Write-off** | Accepting that a loan won't be repaid, and removing it from the books |
| **KYC** | Know Your Customer: verifying identity and address |

## 4. Why we do this (benefits)

| Benefit | What it means here |
|---|---|
| **Focus effort where it matters** | Rich design for Loan Servicing and Collections; simple CRUD for branches; buy accounting and identity |
| **Smaller, clearer models** | `Loan` in Servicing doesn't need credit-scoring fields; each class stays understandable |
| **Teams can work independently** | The Collections team changes its rules without breaking Origination |
| **Shared language reduces bugs** | When code says `Disburse` and the business says "disburse", misunderstandings show up early |
| **A path to scale** | Each bounded context is a candidate module, and later possibly a microservice |

## 5. Trade-offs and when not to do it

- **Up-front thinking time.** For a small internal tool with a few CRUD screens, a full context map is overkill.
- **Boundaries can be wrong at first.** That's normal. Start as a **modular monolith** (one deployable app, separated modules), which is cheap to change, before splitting into microservices.
- **Duplication across contexts** (a borrower's name appears in several) is intentional, but needs a way to keep copies in sync (events).

**Our plan:** one ASP.NET Core application (a modular monolith). We start with **Loan Servicing** (the `Loan` aggregate, lesson 02), then **Savings** (your exercise), and add other contexts gradually.

## 6. Your exercise

Write the glossary for the **Savings & Deposits** context in `MicrofinanceLab/docs/exercises/01-savings-glossary.md`:
- 8–12 terms (for example: savings account, deposit, withdrawal, minimum balance, frozen account, compulsory savings, interest posting, dormant account).
- For each: meaning in one sentence, and one business rule that uses it.
- Mark which words mean something **different** in another context.

Then ask: **"review my savings glossary"**.

## 7. Interview questions

**Q1. What is a bounded context?**
A boundary inside which one domain model and its vocabulary are consistent. The same word can mean different things in different contexts. For example, "Loan" is an application in Origination and a repayment contract in Servicing. Each context has its own model, often its own data, and talks to others through explicit contracts (APIs, events).

**Q2. What's the difference between a subdomain and a bounded context?**
A subdomain is part of the **business** (problem space). A bounded context is part of the **software** (solution space). Ideally they align one to one, but a legacy system might have one context covering several subdomains.

**Q3. Core vs supporting vs generic subdomains: why does it matter?**
It decides where to invest. Core subdomains (loan servicing, collections, risk) get the best engineers and the richest design, because that's where the business competes. Generic ones (accounting, identity, SMS) should be bought or reused. Building your own identity provider is risk without advantage.

**Q4. What is ubiquitous language, and how do you see it in code?**
A shared vocabulary between business experts and developers, used everywhere: conversations, documents, class and method names, tests. In code, `loan.Disburse(date)` and a test named `A_loan_cannot_be_disbursed_before_it_is_approved`, instead of `loan.Status = 4`.

**Q5. How do bounded contexts communicate?**
Through well-defined contracts: synchronous APIs for queries, and asynchronous **integration events** for things that happened ("LoanDisbursed"), usually with a transactional outbox for reliability. Never by sharing database tables or domain classes. Context-map relationships include customer/supplier, conformist and an anti-corruption layer (a translation layer to protect your model from an external model, such as a credit bureau's API).

**Q6. Would you build this as microservices from day one?**
No. I'd start with a **modular monolith**: one deployable, with modules aligned to bounded contexts, separate schemas, and communication through interfaces and events. It's cheaper to change while the boundaries are still being learned. I'd split a module out when there's a concrete reason: independent scaling, a separate team, a different release cadence, or isolating a risky integration.

**Q7. How do you discover the boundaries?**
Talk to domain experts: event storming workshops (sticky notes of business events like "Loan Disbursed", "Installment Missed"), listening for where vocabulary changes, looking at different teams and processes, and noticing which data changes together.

## 8. Key takeaway

**Understand the business areas and their language before writing classes. Each area gets its own small, consistent model.**
