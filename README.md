# Birthday Gift API

[![CI](https://github.com/erfanslh/BirthdayGiftAPI/actions/workflows/ci.yml/badge.svg)](https://github.com/erfanslh/BirthdayGiftAPI/actions/workflows/ci.yml)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![PostgreSQL 17](https://img.shields.io/badge/PostgreSQL-17-4169E1)

Backend for a birthday wishlist app. Users keep a wishlist, friends see it and book a gift so the same gift isn't
bought twice. The owner of a wish never finds out whether it is booked.

ASP.NET Core 10, EF Core 10, PostgreSQL, ASP.NET Core Identity with JWT, FluentValidation, AutoMapper, MailKit.
Tested with xUnit, Testcontainers and `WebApplicationFactory`.

## Try it with Docker

Requires Docker only.

```bash
git clone https://github.com/erfanslh/BirthdayGiftAPI.git
cd BirthdayGiftAPI
cp .env.example .env
```

In `.env`, set `POSTGRES_PASSWORD`, a `JWT_KEY` of at least 32 characters, and a `GOOGLE_CLIENT_ID`
(any value ending in `.apps.googleusercontent.com` works if you don't use Google sign-in). Then:

```bash
docker compose --profile api up -d --build
docker compose --profile api run --rm api seed    # creates the schema and adds demo data
```

The API doesn't apply migrations on startup, so the seed step is needed on a fresh database.

- Swagger: http://localhost:8080/swagger
- Mailpit (catches sign-up emails): http://localhost:8025
- Health: http://localhost:8080/health

Log in through `POST /api/auth/login` as `alice@demo.local` / `Demo!Pass123`, then use **Authorize** in Swagger.
Alice has friends, pending requests, upcoming birthdays and bookings. Other demo users: `bob`, `carol`, `dan`, `eve`
(all `@demo.local`, same password).

## Run locally

Requires the .NET 10 SDK (version pinned in `global.json`) and Docker.

```bash
docker compose up -d     # PostgreSQL and Mailpit only
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=birthdaygift;Username=birthday;Password=<POSTGRES_PASSWORD>" --project src/BirthdayApp
dotnet user-secrets set "Jwt:Key" "<at least 32 characters>" --project src/BirthdayApp
dotnet user-secrets set "Google:ClientId" "<client id>" --project src/BirthdayApp
dotnet run --project src/BirthdayApp -- seed     # migrations and demo data, then exits
dotnet run --project src/BirthdayApp
```

Swagger is at http://localhost:5072/swagger by default; the console prints the actual address on startup.
Configuration is validated at startup, so a missing setting stops the app with a clear message. Secrets stay in
user-secrets or `.env`, never in tracked files.

## Architecture

```mermaid
flowchart LR
    Client -->|HTTP + JWT| C[Controllers]
    C --> S[Services]
    S --> R[Repositories]
    R --> DB[(PostgreSQL)]
    S --> E[Email sender] --> SMTP[(SMTP)]
```

Controllers handle HTTP only. Services hold business rules and authorization checks. Repositories do data access
and return `null` when something isn't found. Entities never leave the API; every endpoint uses DTOs, and request
DTOs are validated with FluentValidation.

## Engineering challenges

**Two friends booking the same gift at once.** Loading the wish, checking `IsBooked` and saving leaves a window where
both requests pass the check. Booking is a single conditional update instead
(`UPDATE ... WHERE Id = @id AND NOT IsBooked`, via `ExecuteUpdateAsync`), so the database picks the winner and the
other request gets `409`.

```mermaid
sequenceDiagram
    participant A as Friend A
    participant B as Friend B
    participant API
    participant DB as PostgreSQL
    A->>API: book wish 7
    B->>API: book wish 7
    API->>DB: UPDATE ... WHERE Id = 7 AND NOT IsBooked
    DB-->>API: 1 row
    API-->>A: booked
    API->>DB: UPDATE ... WHERE Id = 7 AND NOT IsBooked
    DB-->>API: 0 rows
    API-->>B: 409 Conflict
```

The tests reproduce the race deterministically: two DbContexts read the wish first, then both write, so the second
write runs against stale state. They also cover an owner edit during a booking and a late unbook.
[Implementation](src/BirthdayApp/Repository/WishItemRepository.cs) ·
[Tests](tests/BirthdayApp.Tests/Repository/BookingConcurrencyTests.cs)

**Keeping bookings hidden from the owner.** Hiding a field in the UI isn't enough; the API must not leak it through
a field, an error or a status code. The owner's response type has no booking fields at all. Booking or unbooking your
own wish returns the same `403` whether it is booked or not, and the tests compare both responses apart from the
trace id. Someone else's wish answers `404`, the same as a missing one.
[Owner DTO](src/BirthdayApp/DTO/MyWishDTO.cs) · [Friend DTO](src/BirthdayApp/DTO/FriendWishDTO.cs) ·
[Tests](tests/BirthdayApp.Tests/Integration/OwnerPrivacyTests.cs)

**One active friendship per pair.** Two users sending each other a request at the same moment could create two rows.
A unique index on the ordered pair (lower id, higher id) makes the database reject the second one, in either direction.
Rejected requests are excluded from the index, so a new request is possible after a rejection. Unfriending releases bookings between the two users in the same transaction.
[Model](src/BirthdayApp/ApplicationDbContext.cs) ·
[Tests](tests/BirthdayApp.Tests/Repository/FriendshipRepositoryTests.cs) ·
[Unfriend tests](tests/BirthdayApp.Tests/Integration/UnfriendBookingsTests.cs)

**Deleting a wish someone already booked.** A hard delete would make the gift disappear from the booker's list.
Wishes are soft deleted (`DeletedAt`) with a global query filter; the booker still sees the item, marked as removed.
[Tests](tests/BirthdayApp.Tests/Integration/DeleteBookedTests.cs)

**Keeping the API contract honest.** Frontends generate their clients from the OpenAPI spec, so the spec must match
the code. It is generated from the code and committed, and a snapshot test fails when they drift apart. Contract tests
check that every response is typed, every error except `401` is declared as ProblemDetails, and `401` is declared
without a body.
[Snapshot test](tests/BirthdayApp.Tests/Integration/OpenApiSnapshotTests.cs) ·
[Contract tests](tests/BirthdayApp.Tests/Integration/OpenApiContractTests.cs) · [Spec](openapi/swagger.json)

## Authentication

1. `POST /api/auth/register` creates the account and emails a 6-digit code.
2. `POST /api/auth/verify` confirms the email and returns a JWT. After that, `POST /api/auth/login` returns one.
3. Send the token as `Authorization: Bearer <token>`.

`POST /api/auth/google` accepts a Google ID token and returns the same JWT. Codes are stored hashed, expire after
15 minutes and allow 5 attempts. Five failed logins lock the account for 15 minutes. The public auth routes are rate
limited per IP. Register and resend answer the same way for new and existing emails, and failed logins share one error message.

Every endpoint requires a token unless it opts out; a test calls every route without one to check this
([AuthorizationTests](tests/BirthdayApp.Tests/Integration/AuthorizationTests.cs)). Application errors are
ProblemDetails (`application/problem+json`). A request without a valid token gets a plain `401` with a
`WWW-Authenticate` header.

## Tests

```bash
dotnet test    # Docker must be running
```

- **Unit** (`Services/`, `FluentValidation/`, `Options/`): fakes with NSubstitute, a fixed `TimeProvider` for
  birthday edge cases such as year end and 29 February.
- **Repository** (`Repository/`): queries, constraints, migrations and concurrency against PostgreSQL in a
  Testcontainers container.
- **Integration** (`Integration/`): the API over HTTP with `WebApplicationFactory`, PostgreSQL and Mailpit.

After an API change, refresh the spec with `UPDATE_OPENAPI=1 dotnet test --filter OpenApiSnapshotTests`.
Client generation is described in [openapi/README.md](openapi/README.md).

## Development practices

- Each change starts as a GitHub issue and is done on its own branch and pull request.
- Test-first: a failing test, then the change.
- CI runs on every pull request: build with warnings as errors, then the full test suite.
- Migrations are generated with `dotnet ef`, and migrations already on `main` are never edited.

## Project status

The backend is feature complete for the first version. Next:

- Angular frontend
- Deployment
- Password reset

Known limitations: no refresh tokens (JWTs are valid for 7 days), and CI doesn't build the Docker image yet.
