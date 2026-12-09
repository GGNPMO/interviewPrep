# Microfinance Lab

Learn architecture patterns by building a **microfinance company** system, one small section at a time: a .NET 10 Web API and a React application. Each section explains **why** we do it, its **benefits and trade-offs**, and includes **interview questions with answers**, plus an exercise you write yourself and get reviewed.

## How to use it (with Claude Code)

This repo includes a Claude skill, `microfinance-architecture-coach` (in `.claude/skills/`). In Claude Code, just ask:

| You say | What happens |
|---|---|
| "next lesson" / "teach me domain events" | Claude writes the next small lesson in `docs/`, adds working code, and gives you an exercise |
| "review my SavingsAccount" | Claude builds and tests your code, then lists what's good and your mistakes (with severity, why, and fixes), plus related interview questions |
| "where am I?" | Progress summary from [PROGRESS.md](PROGRESS.md) |

You can also type `/microfinance-architecture-coach` to start it explicitly.

## Lessons so far

1. [Domain discovery](docs/01-domain-discovery.md): the business areas (bounded contexts) of a microfinance company
2. [Rich domain model](docs/02-rich-domain-model.md): entities, value objects, aggregates, with the `Loan` example. **Your exercise: `SavingsAccount`.**

## Layout

```
MicrofinanceLab/
├─ docs/                      lessons (one file per section) + exercises/
├─ backend/
│   ├─ src/Microfinance.Domain/       domain model (no framework dependencies)
│   └─ tests/Microfinance.Domain.Tests/
├─ frontend/                  (React app, from lesson 13)
└─ PROGRESS.md
```

```bash
cd MicrofinanceLab/backend
dotnet test
```
