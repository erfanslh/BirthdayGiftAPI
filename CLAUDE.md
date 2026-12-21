# CLAUDE.md — BirthdayGiftAPI

Instructions for coding agents (Claude Code) working in this repository. Read this file fully before any change.

## Project

ASP.NET Core 8 Web API for a birthday wishlist app: users add wishes, friends see them and book a gift so nobody buys the same thing twice.

**The surprise rule (core product rule):** the owner of a wish must never be able to find out whether it is booked or by whom — not through a field, an error message, a count, a sort order or any other side channel.

Layers (one direction only):

```
Controllers  →  Services  →  Repositories  →  ApplicationDbContext (EF Core)
```

Repository layout: the API project is in `src/BirthdayApp/`, the tests are in `tests/BirthdayApp.Tests/`, and `BirthdayApp.sln` sits at the root. The folders below are relative to `src/BirthdayApp/`.

| Folder | Holds |
| --- | --- |
| `Controllers/` | HTTP only: read the user id from claims, call a service, return a result. No business logic, no DbContext. |
| `Services/` | Business rules and authorization checks ("is this user allowed to do this?"). |
| `Repository/` | Data access only. No business rules. |
| `Model/` | EF Core entities. Never returned from the API. |
| `DTO/` | Request and response shapes. Every endpoint uses DTOs. |
| `AutoMapper/` | Mapping profiles between entities and DTOs. |
| `FluentValidation/` | Input validators for request DTOs. |
| `Middlewares/` | Cross-cutting HTTP concerns (error handling). |
| `Migrations/` | EF Core migrations (generated, see rules below). |

Stack: .NET 8, EF Core 9, ASP.NET Core Identity, JWT bearer auth, AutoMapper, FluentValidation, Swagger.
Database: PostgreSQL via Docker (migration from SQL Server is ticket B-Postgres; until it is merged the code still uses SQL Server).

## Commands

Run from the repository root:

```bash
docker compose up -d                                              # start PostgreSQL + Mailpit (needs .env, copy from .env.example)
docker compose --profile api up -d --build                        # also the API in a container (needs JWT_KEY, GOOGLE_CLIENT_ID in .env), http://localhost:8080
dotnet build                                                      # builds BirthdayApp.sln
dotnet run --project src/BirthdayApp                              # Swagger at /swagger
dotnet run --project src/BirthdayApp -- seed                      # Development only: add demo users (see Seed/DemoDataSeeder.cs), then exit
dotnet test                                                       # runs tests/BirthdayApp.Tests via BirthdayApp.sln (Docker must be running)
dotnet ef migrations add <PascalCaseName> --project src/BirthdayApp
dotnet ef migrations list --project src/BirthdayApp
dotnet ef database update --project src/BirthdayApp
dotnet user-secrets list --project src/BirthdayApp
```

## Workflow

- Work on **exactly one ticket at a time**. The ticket key (e.g. `B-Postgres`) is given in the task. Only change what that ticket needs.
- Ticket keys look like `B-<ShortName>`. The GitHub issue number is separate (e.g. `B-Postgres` = issue #2).
- **Branch name = ticket key**, created from `main`: `B-Postgres`.
- If you notice a bug or improvement outside the ticket, **do not fix it**. List it at the end of your answer so it can become its own ticket.
- Before adding, removing or upgrading a NuGet package, ask first and say why.
- When done: list every file you changed, explain each change in one or two lines, and say how to verify it.
- **Do not commit or push** unless explicitly asked. The developer reviews the diff and commits.

## Test-first (TDD)

Every feature or bug-fix ticket follows red → green:

1. **Red:** first write tests for the behavior the ticket asks for, in `tests/BirthdayApp.Tests/`. Run `dotnet test` and confirm the new tests **fail** for the expected reason (not a compile error or a broken setup). Show the failing output.
2. **Green:** then change the production code until all tests pass. Do not edit or weaken the new tests just to make them pass; if a test turns out to be wrong, say so and explain the change.
3. **Refactor** only while the tests stay green.

- A bug fix starts with a test that reproduces the bug.
- Unit tests (fakes, no database) go next to the code they test (`Services/`, `FluentValidation/`, `Options/`). Tests that need a real database go in `Repository/`; HTTP tests against the running API go in `Integration/`. Both join `[Collection(DatabaseCollection.Name)]`, call `PostgresFixture.ResetDatabaseAsync()` before each test, and HTTP tests use `BirthdayApiFactory` (`CreateUserAsync`, `CreateClientFor(user)`). Docker must be running.
- Tickets that change no behavior (docs, chore, ci, pure refactor) need no new failing test, but existing tests must still pass.

## Commit messages

Format:

```
<type>: <TICKET>. <message>
```

Examples:

```
refactor: B-Postgres. switch EF Core provider to Npgsql
chore: B-Compose. add docker-compose with postgres and mailpit
fix: B-RegisterErrors. return 400 with identity errors on failed registration
docs: B-AgentRules. add CLAUDE.md with agent rules
```

- `type` is one of: `feat`, `fix`, `refactor`, `chore`, `docs`, `test`, `ci`, `build`, `perf`.
- `message`: imperative, lowercase, no period at the end, whole line ≤ 72 characters.
- One logical change per commit. Pull request titles use the same format; PR description contains `Closes #<issue number>`.

## Code rules

- Async all the way (`async`/`await`, `...Async` method names). No `.Result` or `.Wait()`.
- The current user id always comes from the JWT claims (`ClaimTypes.NameIdentifier`), never from the request body or route.
- Authorization checks (owner, receiver, booker, friend) live in services, and every one of them needs a test.
- Return DTOs, never entities. A DTO for the owner of a wish must not contain booking fields at all (surprise rule).
- Repositories return `null` when something is not found; services decide what that means. `SaveChangesAsync` is called in services. One deliberate exception: booking writes (`TryBookAsync` / `TryUnbookAsync`) are atomic conditional updates (`ExecuteUpdateAsync`) that run immediately, so two concurrent requests can never both succeed. Never load-check-save booking fields, and never call `Update()` on a tracked entity (it overwrites every column).
- Validate request DTOs with FluentValidation, not with ad-hoc checks in controllers.
- Errors: throw specific exceptions that the error middleware maps to correct status codes (400/401/403/404/409). Do not throw plain `Exception` in new code.
- Follow the existing naming and folder structure. No new architectural patterns without asking.
- Keep methods small and readable; no commented-out code.

## Database and migrations

- Never edit or delete a migration that is already in `main`, except inside ticket B-Postgres (fresh `InitialCreate`).
- Generate migrations with `dotnet ef migrations add`; never hand-write them. Use a descriptive PascalCase name.
- Always read the generated migration. If EF scaffolds `DropTable`/`DropColumn` + create for what is really a rename (data loss), correct the `Up`/`Down` to `RenameTable`/`RenameColumn` (keep the generated Designer and snapshot), explain it in a comment, and add a test that upgrades an existing database and checks the data survives (see `Repository/MigrationTests.cs`).
- Do not run `dotnet ef database drop` or anything that deletes data without asking.

## Secrets and configuration

- **Never** write a secret into any tracked file: JWT key, connection strings with passwords, SMTP passwords, AutoMapper license key, Google client secrets.
- Secrets live in `dotnet user-secrets` locally and in `.env` for Docker (`.env` is git-ignored; `.env.example` holds placeholders).
- `appsettings.json` contains structure and non-secret defaults only; `appsettings.Development.json` contains local, non-secret values.
- Before finishing, check your diff for anything that looks like a key, token or password.

## Definition of done

- The ticket's acceptance criteria are met.
- `dotnet build` passes with no new warnings.
- Tests pass and new behavior has a test.
- Swagger still loads and the changed endpoints work there.
- No secrets in the diff; no changes outside the ticket.
