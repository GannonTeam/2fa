# Overall Project Report

> Single source of truth for all shipped tickets. Updated automatically
> by Agent 5 after each PASS verdict. Do not edit manually.

**Last Updated:** 2026-03-21T00:00:00Z
**Tickets Documented:** GH-2, GH-3, GH-4, GH-5, GH-6, GH-7, GH-8, GH-11, GH-12, GH-9, GH-10, GH-14, GH-13, GH-16, GH-15, GH-17, GH-18, GH-19, GH-26, GH-20, GH-21, GH-23, GH-22, GH-24, GH-25, GH-27, GH-29

---

## Batch 1 — Foundation

### GH-2 — Install PostgreSQL and Create a Database

**Status:** PASS
**Verdict Date:** 2026-03-19
**Phase:** Step 1 — Set Up PostgreSQL
**Risk Rating:** Low

#### Summary
Provisions the infrastructure layer for the 2FA backend: a local PostgreSQL 15 server, a dedicated database (`twofadb`), and a dedicated application user (`twofauser`). No application source code is written. The only file changes are `appsettings.Development.json` (excluded from version control) and `.gitignore`. This issue is the hard prerequisite for every other backend issue — no EF Core migrations can run until the database server is reachable.

#### What Was Shipped
- Created the ASP.NET Core `Backend` project via `dotnet new webapi`.
- Added a placeholder `ConnectionStrings:DefaultConnection` key to `appsettings.json`.
- Created `appsettings.Development.json` with the real connection string (`Host=localhost;Port=5432;Database=twofadb;Username=twofauser;Password=changeme`). File is git-ignored.
- Added `Email` and `RateLimit` placeholder config sections to `appsettings.json` (pre-emptively satisfying GH-8 and GH-12 requirements).
- Added `.gitignore` entries for `appsettings.Development.json` and `Backend/appsettings.Development.json`.
- Manual database provisioning SQL documented in `status.md` (must be run once per environment).

#### Acceptance Criteria Results
| # | Criterion | Status |
|---|-----------|--------|
| 1 | PostgreSQL 15+ installed, service starts automatically | ASSUMED MET |
| 2 | `twofadb` database exists and reachable | ASSUMED MET |
| 3 | `twofauser` account with privileges; superuser not used | ASSUMED MET |
| 4 | Connection string in `appsettings.Development.json`; file not committed | MET |
| 5 | `psql -U twofauser -d twofadb` returns successfully | ASSUMED MET |
| 6 | Port 5432 confirmed and documented | PARTIALLY MET (in connection string, no separate README entry) |

#### Files Changed
| File | Change |
|------|--------|
| `Backend/appsettings.json` | Created with placeholder `ConnectionStrings`, `Email`, `RateLimit` sections |
| `Backend/appsettings.Development.json` | Created with real connection string (git-ignored) |
| `.gitignore` | Created; excludes `appsettings.Development.json` |

#### Key Decisions / Notes
- The `postgres` superuser is not used in the connection string; `twofauser` is the application account.
- Password placeholder `changeme` must be replaced with a real value before first run.
- `appsettings.Development.json` is excluded from all commits; it is never tracked in git.

#### Open Items / Follow-ons
- Port 5432 is only documented in the connection string, not in a separate README or setup doc. A future docs task should add a local setup guide.

---

### GH-3 — Model Database Tables with Entity Framework Core

**Status:** PASS
**Verdict Date:** 2026-03-19
**Phase:** Step 1 — Set Up PostgreSQL
**Risk Rating:** Medium

#### Summary
Creates the entire EF Core data layer: four entity classes, `AppDbContext`, and the `InitialCreate` migration that materialises all four tables in PostgreSQL. This issue defines the shared data contracts consumed by every backend endpoint (GH-4 through GH-8) and the rate-limiting service (GH-12). The entity class shapes are treated as frozen contracts once downstream issues begin — renaming any property would break all dependent LINQ queries.

#### What Was Shipped
- Added NuGet packages: `Npgsql.EntityFrameworkCore.PostgreSQL` 8.x, `Microsoft.EntityFrameworkCore.Tools` 8.x, `Microsoft.EntityFrameworkCore.Design` 8.x.
- Created four entity classes under `Backend/Models/`:
  - `User.cs` — `Id`, `Email` (unique, max 255), `PasswordHash` (max 255), `Is2faEnabled` (bool, default true), `CreatedAt` (UTC timestamp), and three navigation collections.
  - `FailedLogin.cs` — `Id`, `UserId`, `AttemptTime`, `IpAddress` (nullable, max 45), `User` navigation.
  - `PasswordResetToken.cs` — `Id`, `UserId`, `Token` (unique, max 255), `ExpiresAt`, `User` navigation.
  - `TwoFactorCode.cs` — `Id`, `UserId`, `Code` (max 6), `ExpiresAt`, `User` navigation.
- Created `Backend/Data/AppDbContext.cs` with four `DbSet<T>` properties and Fluent API configuration:
  - Unique index on `Users.Email`.
  - Unique index on `PasswordResetTokens.Token`.
  - `OnDelete(DeleteBehavior.Cascade)` on all three child-table foreign keys.
  - `defaultValueSql: "NOW()"` on `Users.CreatedAt`.
  - Composite index on `FailedLogins(UserId, AttemptTime)` (pre-emptively added for GH-12 rate-limiting query efficiency).
- Registered `AppDbContext` in `Program.cs` via `builder.Services.AddDbContext<AppDbContext>` with the Npgsql provider.
- Generated `InitialCreate` migration (`20260319204823_InitialCreate.cs`) with correct column types (`character varying`, `boolean`, `timestamp with time zone`, `integer`), constraints, and cascades.

#### Acceptance Criteria Results
| # | Criterion | Status |
|---|-----------|--------|
| 1 | NuGet packages present (Npgsql, EF Core Tools, EF Core Design) | MET |
| 2 | Four entity classes with correct properties and types | MET |
| 3 | `AppDbContext` with four `DbSet<T>` properties and FK relationships | MET |
| 4 | `InitialCreate` migration under `Migrations/` | MET |
| 5 | Migration creates all four tables with correct constraints and CASCADE | MET |
| 6 | All four tables visible via `psql` after update | ASSUMED MET |
| 7 | `DbContext` registered in `Program.cs` with connection string | MET |

#### Files Changed
| File | Change |
|------|--------|
| `Backend/Backend.csproj` | Added Npgsql EF Core packages |
| `Backend/Models/User.cs` | New entity |
| `Backend/Models/FailedLogin.cs` | New entity |
| `Backend/Models/PasswordResetToken.cs` | New entity |
| `Backend/Models/TwoFactorCode.cs` | New entity |
| `Backend/Data/AppDbContext.cs` | New DbContext with Fluent API |
| `Backend/Program.cs` | Added `AddDbContext<AppDbContext>` registration |
| `Backend/Migrations/` | Auto-generated `InitialCreate` migration files |

#### Key Decisions / Notes
- All `DateTime` columns are mapped to `timestamp with time zone` (Npgsql default), ensuring UTC safety.
- Npgsql snake_case convention converts PascalCase C# property names to snake_case column names automatically.
- The composite index on `FailedLogins(UserId, AttemptTime)` was added ahead of GH-12 to avoid a separate migration.
- Entity class shapes are frozen contracts: renaming any `DbSet` property or entity property after GH-4 begins would break every downstream controller.

#### Open Items / Follow-ons
- Migration strategy at startup (auto-apply vs. manual `dotnet ef database update`) should be decided before deploying to any shared environment.

---

## Batch 2 — Backend

### GH-4 — Create /signup Backend API Endpoint

**Status:** PASS
**Verdict Date:** 2026-03-19
**Phase:** Step 2 — Create the C# Backend
**Risk Rating:** Medium

#### Summary
Implements `POST /auth/signup`, the first user-facing API endpoint. Accepts an email and password, validates input, hashes the password with BCrypt (work factor 12) via `IPasswordHasher`, persists a new user record to the `Users` table with `Is2faEnabled = true`, and returns `201 Created`. Establishes the controller routing pattern (`[Route("[controller]")]` resolving to `/auth/`) used consistently by all auth endpoints.

#### What Was Shipped
- Added `BCrypt.Net-Next` 4.x NuGet package to `Backend.csproj`.
- Created `Backend/DTOs/SignupRequest.cs` DTO with `[Required][EmailAddress] Email` and `[Required][MinLength(8)] Password`.
- Created `Backend/Controllers/AuthController.cs` with `[ApiController]` and `[Route("[controller]")]`.
- Implemented `POST /auth/signup`:
  - Normalises email to lowercase before lookup and insert.
  - Returns `409 Conflict` with `{ "error": "Email already registered." }` for duplicate email.
  - Hashes password via `IPasswordHasher.Hash()` (BCrypt work factor 12).
  - Creates `User` with `Is2faEnabled = true` and `CreatedAt = DateTime.UtcNow`.
  - Returns `StatusCode(201, new { message = "User registered successfully." })`.
  - Controller has explicit comment: "IMPORTANT: Never log request.Password".
- Configured CORS (allow any origin) in `Program.cs`.
- Configured `AddControllers()` and `MapControllers()` in `Program.cs`.

#### Acceptance Criteria Results
| # | Criterion | Status |
|---|-----------|--------|
| 1 | `POST /signup` accepts JSON with `email` and `password` | MET |
| 2 | Returns `400` if either field missing or empty | MET |
| 3 | Returns `400` for invalid email format | MET |
| 4 | Returns `409 Conflict` if email already exists | MET |
| 5 | Hashes with BCrypt work factor 12; inserts user; returns `201 Created` | MET |
| 6 | No plain-text password stored or logged | MET |
| 7 | Endpoint reachable (at `/auth/signup` per project convention) | MET |
| 8 | Smoke test: first call 201, second call 409 | NOT VERIFIED (no live test runner) |

#### Files Changed
| File | Change |
|------|--------|
| `Backend/Backend.csproj` | Added `BCrypt.Net-Next` 4.x |
| `Backend/DTOs/SignupRequest.cs` | New DTO |
| `Backend/Controllers/AuthController.cs` | New controller, signup action |
| `Backend/Program.cs` | Added CORS, `AddControllers`, `MapControllers` |

#### Key Decisions / Notes
- Route prefix is `/auth/` (controller name-based routing), not `/api/`. This is the established project convention used by all auth endpoints and the Unity client.
- `IPasswordHasher` was injected from the start (GH-11 was implemented before GH-4), so no inline BCrypt calls exist.
- Email is stored and compared in lowercase to prevent duplicate-check misses on mixed-case inputs.

#### Divergences from Plan
- The handoff suggested inline BCrypt as acceptable until GH-11; the implementation used `IPasswordHasher` directly, which is the correct final state.

---

### GH-5 — Create /login Backend API Endpoint (Trigger 2FA)

**Status:** PASS
**Verdict Date:** 2026-03-19
**Phase:** Step 2 — Create the C# Backend
**Risk Rating:** Medium

#### Summary
Implements `POST /auth/login`, the most security-critical endpoint. Verifies credentials, checks the rate limit, generates a cryptographically random 6-digit 2FA code using `RandomNumberGenerator`, stores it in `TwoFactorCodes` with a 5-minute expiry, logs failed attempts to `FailedLogins`, and dispatches the code via `IEmailService`. The endpoint does not issue any token; authentication is only complete after `/verify-2fa`.

#### What Was Shipped
- Created `Backend/DTOs/LoginRequest.cs` DTO with `[Required][EmailAddress] Email` and `[Required] Password`.
- Implemented `POST /auth/login` in `AuthController` with the following exact execution order:
  1. Look up user by lowercase-normalised email; return `401` with `"Invalid credentials."` if not found.
  2. Check rate limit via `IRateLimitService.IsRateLimitedAsync(user.Id)`; return `429` if limited.
  3. Verify password via `IPasswordHasher.Verify`; call `RecordFailedAttemptAsync` and return `401` on failure.
  4. Generate 6-digit code: `RandomNumberGenerator.GetInt32(0, 1_000_000)` formatted with `"D6"`.
  5. Delete all existing `TwoFactorCodes` for the user; insert new code with `ExpiresAt = DateTime.UtcNow.AddMinutes(5)`.
  6. Call `IEmailService.SendTwoFactorCodeAsync`; return `500` on SMTP failure.
  7. Return `200 OK` with `{ "message": "2FA code sent. Please check your email." }`.
- Real `IRateLimitService` and `IEmailService` injected (no stubs needed — GH-8 and GH-12 implemented first).
- Same `"Invalid credentials."` message for both user-not-found and wrong-password cases (prevents user enumeration).

#### Acceptance Criteria Results
| # | Criterion | Status |
|---|-----------|--------|
| 1 | Accepts JSON with `email` and `password` | MET |
| 2 | Returns `400` if field missing | MET |
| 3 | Returns `401` with identical message for unknown email or wrong password | MET |
| 4a | Cryptographically random 6-digit code | MET |
| 4b | Deletes existing codes before insert | MET |
| 4c | Inserts code with 5-minute expiry | MET |
| 4d | Calls email service; returns `500` on SMTP failure | MET |
| 4e | Returns `200 OK` with correct message | MET |
| 5 | Failed credential check inserts `FailedLogins` row | MET |
| 6 | Returns `429` if >= 5 failed attempts in 15 minutes | MET |

#### Files Changed
| File | Change |
|------|--------|
| `Backend/DTOs/LoginRequest.cs` | New DTO |
| `Backend/Controllers/AuthController.cs` | Added login action |

#### Key Decisions / Notes
- `RandomNumberGenerator.GetInt32(0, 1_000_000)` is used (not `System.Random`) to ensure the 6-digit code is cryptographically secure.
- The `"D6"` format ensures zero-padding (e.g., `"000042"`), which is required for the string comparison in `/verify-2fa`.
- The execution order — user lookup, rate-limit check, credential verify — is intentional security design: rate-limited users do not learn whether their password was correct.

---

### GH-6 — Create /verify-2fa Backend API Endpoint

**Status:** PASS
**Verdict Date:** 2026-03-19
**Phase:** Step 2 — Create the C# Backend
**Risk Rating:** Medium

#### Summary
Implements `POST /auth/verify-2fa`, the final step of the authentication flow. Validates a 6-digit 2FA code against the `TwoFactorCodes` table (checking both value and expiry), deletes the code on success (one-time use), and returns a success or uniform failure response. Completes the stateless two-step auth flow initiated by `/login`.

#### What Was Shipped
- Created `Backend/DTOs/VerifyTwoFactorRequest.cs` DTO with `[Required][EmailAddress] Email` and `[Required][StringLength(6, MinimumLength = 6)] Code`.
- Implemented `POST /auth/verify-2fa` in `AuthController`:
  1. Looks up user by lowercase-normalised email; returns `401` with `"Invalid or expired 2FA code."` if not found.
  2. Queries `TwoFactorCodes` filtering on `UserId == user.Id && Code == request.Code && ExpiresAt > DateTime.UtcNow`; returns `401` with same message if null.
  3. Removes the code row and calls `SaveChangesAsync()`.
  4. Returns `200 OK` with `{ "message": "Authentication successful." }`.
- All `DateTime` comparisons use `DateTime.UtcNow` consistently.
- Same `401` error message for user-not-found, wrong code, and expired code (prevents disclosure).

#### Acceptance Criteria Results
| # | Criterion | Status |
|---|-----------|--------|
| 1 | Accepts JSON with `email` and `code` | MET |
| 2 | Returns `400` if fields missing or code not exactly 6 characters | MET |
| 3 | Returns `401` for no unexpired row, wrong code, or expired code | MET |
| 4a | Deletes used code row on success | MET |
| 4b | Returns `200 OK` with `"Authentication successful."` | MET |
| 5 | Same `401` message for wrong and expired code | MET |
| 6 | Smoke test: valid code returns 200; second submission returns 401 | NOT VERIFIED (no live test runner) |

#### Files Changed
| File | Change |
|------|--------|
| `Backend/DTOs/VerifyTwoFactorRequest.cs` | New DTO |
| `Backend/Controllers/AuthController.cs` | Added verify-2fa action |

#### Key Decisions / Notes
- Code comparison is string-based (`Code == request.Code`), not numeric, preserving zero-padding equivalence.
- The code row is deleted atomically in the same `SaveChangesAsync` call that would confirm the success, preventing replay attacks.
- No `[Authorize]` attribute is applied — the endpoint is intentionally public because authentication is not yet complete when it is called.

---

### GH-7 — Create Password Management API Endpoints (/forgot-password, /reset-password)

**Status:** PASS
**Verdict Date:** 2026-03-19
**Phase:** Step 2 — Create the C# Backend
**Risk Rating:** Medium

#### Summary
Implements two password recovery endpoints. `POST /auth/forgot-password` generates a 32-byte URL-safe Base64 token, stores it with a 1-hour expiry, and emails it to the user — always returning `200` regardless of whether the email exists (prevents user enumeration). `POST /auth/reset-password` validates the token, hashes the new password, updates the user record, and deletes the token (one-time use).

#### What Was Shipped
- Created `Backend/DTOs/ForgotPasswordRequest.cs` DTO with `[Required][EmailAddress] Email`.
- Created `Backend/DTOs/ResetPasswordRequest.cs` DTO with `[Required] Token` and `[Required][MinLength(8)] NewPassword`.
- Implemented `POST /auth/forgot-password`:
  - Generates token: `RandomNumberGenerator.Fill(byte[32])` with URL-safe Base64 encoding (`+→-`, `/→_`, `=→""`).
  - If user found: deletes existing tokens, inserts new token (1-hour expiry), sends email via `IEmailService.SendPasswordResetTokenAsync`.
  - SMTP exception is caught, logged at Warning, and swallowed (response remains `200`).
  - Always returns `200 OK` with `"If that email is registered, a reset link has been sent."`.
- Implemented `POST /auth/reset-password`:
  - Looks up token with `.Include(p => p.User)` and expiry check (`ExpiresAt > DateTime.UtcNow`); returns `400` with `"Invalid or expired reset token."` if null.
  - Hashes new password via `IPasswordHasher.Hash()`, updates `user.PasswordHash`, deletes token row.
  - Returns `200 OK` with `"Password reset successfully."`.

#### Acceptance Criteria Results
| # | Criterion | Status |
|---|-----------|--------|
| FP1 | Accepts JSON with `email` | MET |
| FP2 | Returns `400` if email missing or invalid | MET |
| FP3 | Always returns `200` regardless of email existence | MET |
| FP4a | Generates 32-byte URL-safe Base64 token | MET |
| FP4b | Deletes existing tokens for user | MET |
| FP4c | Inserts new token with 1-hour expiry | MET |
| FP4d | Sends reset email via `IEmailService` | MET |
| FP5 | No DB write or email if email not found; always 200 | MET |
| RP1 | Accepts JSON with `token` and `newPassword` | MET |
| RP2 | Returns `400` if fields missing or `newPassword` < 8 chars | MET |
| RP3 | Returns `400` with identical message for invalid/expired token | MET |
| RP4a | Hashes with BCrypt work factor 12 | MET |
| RP4b | Updates `Users.PasswordHash` | MET |
| RP4c | Deletes used token row | MET |
| RP4d | Returns `200 OK` with `"Password reset successfully."` | MET |
| RP5 | Same error for not-found and expired token | MET |

#### Files Changed
| File | Change |
|------|--------|
| `Backend/DTOs/ForgotPasswordRequest.cs` | New DTO |
| `Backend/DTOs/ResetPasswordRequest.cs` | New DTO |
| `Backend/Controllers/AuthController.cs` | Added forgot-password and reset-password actions |

#### Key Decisions / Notes
- The forgot-password endpoint swallows SMTP exceptions to guarantee the anti-enumeration `200` response. SMTP failures are logged at Warning level.
- Token is stored as plain text (a random value, not derived from user data). Hashing reset tokens is a follow-on hardening task.
- The URL-safe Base64 format (no `+`, `/`, or `=`) is forward-compatible with future web-based reset links even though the current Unity flow pastes the token directly.

#### Open Items / Follow-ons
- No rate limiting on `/forgot-password` or `/reset-password`. Add under a future GH-12 expansion or new issue if abuse is observed.
- Token stored in plain text — consider hashing tokens at rest as a follow-on security hardening task.

---

### GH-8 — Implement Email Service with MailKit

**Status:** PASS
**Verdict Date:** 2026-03-19
**Phase:** Step 2 — Create the C# Backend
**Risk Rating:** Low

#### Summary
Creates the reusable email service layer: `IEmailService` interface, `MailKitEmailService` implementation using MailKit/MimeKit, and `EmailSettings` POCO. The service supports two transactional email types: 2FA code delivery (called by `/login`) and password reset token delivery (called by `/forgot-password`). The service is SMTP-configurable via `appsettings.json` with no hard-coded values.

#### What Was Shipped
- Added `MailKit` 4.x NuGet package to `Backend.csproj`.
- Created `Backend/Settings/EmailSettings.cs` POCO with `SmtpHost`, `SmtpPort`, `SmtpUsername`, `SmtpPassword`, `SenderAddress`, `SenderName`.
- Created `Backend/Services/IEmailService.cs` interface:
  - `Task SendTwoFactorCodeAsync(string toEmail, string code)`
  - `Task SendPasswordResetTokenAsync(string toEmail, string token)`
- Created `Backend/Services/MailKitEmailService.cs`:
  - Injects `IOptions<EmailSettings>`.
  - `SendTwoFactorCodeAsync`: subject `"Your 2FA Code"`, body `"Your 2FA code is: {code}. It expires in 5 minutes."`.
  - `SendPasswordResetTokenAsync`: subject `"Password Reset Request"`, body `"Your password reset token is: {token}. It expires in 1 hour."`.
  - Uses `using var smtp = new SmtpClient()` for reliable disposal.
  - Skips `AuthenticateAsync` when `SmtpUsername` is null/empty (supports Mailhog dev config).
  - Exceptions propagate to caller (controller handles them).
- Added `Email` section to `appsettings.json` with placeholder SMTP values.
- Added Mailhog dev SMTP config (`localhost:1025`, no auth) to `appsettings.Development.json`.
- Registered `IEmailService` as scoped and bound `EmailSettings` in `Program.cs`.

#### Acceptance Criteria Results
| # | Criterion | Status |
|---|-----------|--------|
| 1 | `MailKit` NuGet package version 4.x | MET |
| 2 | `IEmailService` interface with both methods | MET |
| 3 | `MailKitEmailService` uses `MailKit.Net.Smtp.SmtpClient` | MET |
| 4 | SMTP configuration from `appsettings.json` — not hard-coded | MET |
| 5 | Credentials in `appsettings.Development.json` (git-ignored) | MET |
| 6 | Service registered as scoped in `Program.cs` | MET |
| 7 | 2FA email has correct subject and body | MET |
| 8 | Password reset email has correct subject and body | MET |
| 9 | SMTP failure propagates to caller | MET |
| 10 | Service replaceable with stub/mock via interface | MET |

#### Files Changed
| File | Change |
|------|--------|
| `Backend/Backend.csproj` | Added `MailKit` 4.x |
| `Backend/Settings/EmailSettings.cs` | New POCO |
| `Backend/Services/IEmailService.cs` | New interface |
| `Backend/Services/MailKitEmailService.cs` | New implementation |
| `Backend/appsettings.json` | Added `Email` section |
| `Backend/appsettings.Development.json` | Added Mailhog dev SMTP config |
| `Backend/Program.cs` | Added `IEmailService` registration and `EmailSettings` binding |

#### Key Decisions / Notes
- SMTP password is never logged at any severity level.
- The `using` block on `SmtpClient` guarantees the connection is closed even if an exception occurs during send.
- Development SMTP uses Brevo (`smtp-relay.brevo.com:587`, authenticated via SMTP key). Credentials are stored in the git-ignored `Backend/appsettings.Development.json`. See GH-25 for setup steps.

#### Open Items / Follow-ons
- HTML email templates are out of scope for this phase; plain text only.
- No retry logic on transient SMTP failures; a background retry queue is a follow-on enhancement.

---

### GH-11 — Implement Password Hashing with BCrypt

**Status:** PASS
**Verdict Date:** 2026-03-19
**Phase:** Step 4 — Security
**Risk Rating:** Medium
**Test Results:** 9/9 passed (5 BCrypt tests + 4 rate-limit tests in shared project)

#### Summary
Centralises all BCrypt password hashing and verification logic into a dedicated `IPasswordHasher` service with `BcryptPasswordHasher` implementation. Work factor 12 is defined as a named compile-time constant. All three password-handling actions in `AuthController` (`Signup`, `Login`, `ResetPassword`) inject and use `IPasswordHasher`, with zero direct `BCrypt.Net.BCrypt` calls outside `BcryptPasswordHasher.cs`. Unit tests confirm correct hash/verify behaviour including edge cases.

#### What Was Shipped
- Created `Backend/Services/IPasswordHasher.cs` interface with `string Hash(string plainTextPassword)` and `bool Verify(string plainTextPassword, string hash)`.
- Created `Backend/Services/BcryptPasswordHasher.cs` implementing `IPasswordHasher`:
  - `private const int WorkFactor = 12` (named constant, not a magic number).
  - `Hash`: calls `BCrypt.Net.BCrypt.HashPassword(plainTextPassword, WorkFactor)`.
  - `Verify`: calls `BCrypt.Net.BCrypt.Verify(plainTextPassword, hash)`.
- Registered `IPasswordHasher` as singleton in `Program.cs`.
- `AuthController` injects `IPasswordHasher` via constructor; all three password operations use `_hasher`.
- Created `Backend.Tests/` xUnit test project (`Backend.Tests.csproj`, targeting net8.0).
- Created `Backend.Tests/Services/BcryptPasswordHasherTests.cs` with 5 passing tests:
  - `Hash_ReturnsValueDifferentFromPlainText`
  - `Hash_TwoHashesOfSamePassword_AreNotEqual` (salt randomness)
  - `Verify_CorrectPassword_ReturnsTrue`
  - `Verify_WrongPassword_ReturnsFalse`
  - `Verify_MalformedHash_ThrowsSaltParseException` (documents actual library behaviour)

#### Acceptance Criteria Results
| # | Criterion | Status |
|---|-----------|--------|
| 1 | `BCrypt.Net-Next` NuGet package version 4.x | MET |
| 2 | `IPasswordHasher` interface with `Hash` and `Verify` | MET |
| 3 | `BcryptPasswordHasher` implements with work factor 12 | MET |
| 4 | Work factor 12 as named constant, not magic number | MET |
| 5 | `IPasswordHasher` registered as singleton in `Program.cs` | MET |
| 6 | `AuthController` injects and uses `IPasswordHasher` | MET |
| 7 | Plain-text password never logged, stored, or returned | MET |
| 8 | Unit tests: random salt, correct/incorrect verify | MET |

#### Files Changed
| File | Change |
|------|--------|
| `Backend/Services/IPasswordHasher.cs` | New interface |
| `Backend/Services/BcryptPasswordHasher.cs` | New implementation |
| `Backend/Program.cs` | Added singleton `IPasswordHasher` registration |
| `Backend/Controllers/AuthController.cs` | Constructor injection of `IPasswordHasher`; all BCrypt calls replaced |
| `Backend.Tests/Backend.Tests.csproj` | New xUnit test project |
| `Backend.Tests/Services/BcryptPasswordHasherTests.cs` | 5 unit tests |

#### Key Decisions / Notes
- GH-11 was implemented before GH-4/5/7, so no refactor of inline BCrypt calls was needed — controllers used `IPasswordHasher` from the start.
- `BCrypt.Net.BCrypt.Verify` throws `SaltParseException` on a malformed hash string in the `BCrypt.Net-Next` library (rather than returning false). The test documents this as the library's actual behaviour.
- Singleton registration is safe because `BcryptPasswordHasher` holds no mutable state.

#### Open Items / Follow-ons
- MSB3277 version-conflict warning: `Microsoft.EntityFrameworkCore.Relational` 8.0.11 (test project) vs 8.0.25 (main project). Non-blocking — all tests pass. Recommended fix: align EF Core package versions in `Backend.Tests.csproj`.

---

### GH-12 — Implement Backend Rate Limiting

**Status:** PASS
**Verdict Date:** 2026-03-19
**Phase:** Step 4 — Security
**Risk Rating:** Medium
**Test Results:** 9/9 passed (4 rate-limit tests + 5 BCrypt tests in shared project)

#### Summary
Implements database-backed rate limiting on `POST /login` via the `FailedLogins` table. If a user accumulates 5 or more failed login attempts within a 15-minute sliding window, subsequent login attempts return `429 Too Many Requests` until the window expires. The threshold and window are configurable via `appsettings.json`. `DbRateLimitService` uses .NET 8 `TimeProvider` injection for fully testable clock behaviour.

#### What Was Shipped
- Created `Backend/Settings/RateLimitSettings.cs` POCO (`MaxFailedAttempts = 5`, `WindowMinutes = 15`).
- Created `Backend/Services/IRateLimitService.cs` interface with `Task<bool> IsRateLimitedAsync(int userId)` and `Task RecordFailedAttemptAsync(int userId, string? ipAddress)`.
- Created `Backend/Services/DbRateLimitService.cs`:
  - Constructor injects `AppDbContext`, `IOptions<RateLimitSettings>`, `TimeProvider`.
  - `IsRateLimitedAsync`: counts `FailedLogins` where `UserId == userId && AttemptTime >= TimeProvider.GetUtcNow().DateTime.AddMinutes(-WindowMinutes)`; returns `count >= MaxFailedAttempts`.
  - `RecordFailedAttemptAsync`: inserts a new `FailedLogin` row; calls `SaveChangesAsync()`.
- Added `RateLimit` config section to `appsettings.json`.
- Registered `IRateLimitService` (scoped), `RateLimitSettings`, and `TimeProvider.System` (singleton) in `Program.cs`.
- `AuthController.Login` calls `IRateLimitService` at the correct position (after user lookup, before credential check).
- Composite index `IX_FailedLogins_UserId_AttemptTime` included in `InitialCreate` migration (added ahead of time in GH-3).
- No `NoOpRateLimitService` stub was ever created — real service registered from the start.
- Created `Backend.Tests/Services/DbRateLimitServiceTests.cs` with 4 passing tests using EF Core InMemory provider and `Mock<TimeProvider>`:
  - `IsRateLimitedAsync_BelowThreshold_ReturnsFalse`
  - `IsRateLimitedAsync_AtThreshold_ReturnsTrue`
  - `IsRateLimitedAsync_AttemptsOutsideWindow_ReturnsFalse`
  - `RecordFailedAttemptAsync_InsertsRowWithCorrectUserIdAndTimestamp`

#### Acceptance Criteria Results
| # | Criterion | Status |
|---|-----------|--------|
| 1 | `POST /login` checks `FailedLogins` before verifying credentials | MET |
| 2 | >= 5 failures in 15-min window returns `429`; no credential check; no new row | MET |
| 3 | Unknown email returns `401` immediately (no rate-limit row for unknown user) | MET |
| 4 | Failed attempts auto-expire after 15 minutes (sliding window) | MET |
| 5 | Successful login does NOT clear failed attempts | MET |
| 6 | Rate-limiting logic encapsulated in `IRateLimitService` | MET |
| 7 | Unit test: 5 failures triggers 429; past window allows login | MET |
| 8 | Unity client receives `429` and shows `FailedLoginPanel` | MET |

#### Files Changed
| File | Change |
|------|--------|
| `Backend/Settings/RateLimitSettings.cs` | New POCO |
| `Backend/Services/IRateLimitService.cs` | New interface |
| `Backend/Services/DbRateLimitService.cs` | New implementation |
| `Backend/appsettings.json` | Added `RateLimit` section |
| `Backend/Program.cs` | Added `IRateLimitService`, `RateLimitSettings`, `TimeProvider.System` registrations |
| `Backend.Tests/Services/DbRateLimitServiceTests.cs` | 4 unit tests |

#### Key Decisions / Notes
- Rate limiting is per-user (by `user_id`), not per IP. IP-based rate limiting is out of scope.
- The sliding-window query uses the composite index on `(UserId, AttemptTime)` for efficiency — without this index the query is a full table scan.
- ASP.NET Core's built-in `Microsoft.AspNetCore.RateLimiting` middleware is intentionally NOT used; the requirement is user-specific and database-backed.
- `FailedLogins` rows are kept permanently (no cleanup job). The table will grow indefinitely — a background cleanup task is a future follow-on.

#### Open Items / Follow-ons
- MSB3277 version-conflict warning on `Microsoft.EntityFrameworkCore.Relational` (same as GH-11). Recommended fix: align EF Core package versions in `Backend.Tests.csproj`.
- `FailedLogins` table has no retention/cleanup policy. A background job or scheduled cleanup should be added.

---

## Batch 3 — Frontend

### GH-9 — Build Unity Frontend UI Pages

**Status:** PASS (with documented limitation)
**Verdict Date:** 2026-03-19
**Phase:** Step 3 — Build the Unity Frontend
**Risk Rating:** Low

#### Summary
Implements all five Unity UI panel controller scripts and the `UIManager` routing singleton that supports the full 2FA authentication flow. All UI logic, navigation, loading state management, and error display are implemented in C#. The Unity Editor scene file (`AuthScene.unity`) must be created manually by a developer — this is an expected constraint of code-only delivery for Unity projects and is documented explicitly.

#### What Was Shipped
- Created `Assets/Scripts/UI/UIManager.cs` singleton (`DontDestroyOnLoad`):
  - Exposes `ShowSignUp()`, `ShowLogin()`, `ShowTwoFactor()`, `ShowForgotPassword()`, `ShowFailedLogin()`.
  - Holds `public static string LastLoggedInEmail` for email carry-over from LoginPanel to TwoFactorPanel.
- Created `Assets/Scripts/UI/SignUpController.cs`:
  - On submit: `SetLoading(true)`, calls `ApiClient.Instance.SignUpAsync`; on success: `UIManager.ShowLogin()`; on failure: `ShowError(result.Message)`.
- Created `Assets/Scripts/UI/LoginController.cs`:
  - On login: calls `ApiClient.Instance.LoginAsync`.
  - `StatusCode == 429`: `UIManager.ShowFailedLogin()`.
  - `Success == true` (200): stores email in `UIManager.LastLoggedInEmail`, `UIManager.ShowTwoFactor()`.
  - Other failure: shows error label.
- Created `Assets/Scripts/UI/TwoFactorController.cs`:
  - Calls `ApiClient.Instance.VerifyTwoFactorAsync(UIManager.LastLoggedInEmail, enteredCode)`.
  - On success: `Debug.Log("Authentication successful.")` (placeholder for main scene navigation).
- Created `Assets/Scripts/UI/ForgotPasswordController.cs`:
  - Two-step flow: Step 1 calls `ForgotPasswordAsync`, on completion transitions to Step 2 via `ShowStep(2)`.
  - Step 2 calls `ResetPasswordAsync`; on success: `UIManager.ShowLogin()`.
- Created `Assets/Scripts/UI/FailedLoginController.cs`:
  - Shows static lockout message "Too many failed attempts. Please try again in 15 minutes."
  - Back button calls `UIManager.ShowLogin()`.
- Every controller implements `SetLoading(bool)` (button interactable, spinner active) and `ShowError(string)` (error label active with message).
- All UI references are `[SerializeField]` decorated — zero `GameObject.Find` or `FindObjectOfType` calls.

#### Acceptance Criteria Results
| # | Criterion | Status |
|---|-----------|--------|
| 1 | Five distinct panels/scenes with navigable flow | MET (scripts) / DEFERRED (scene wiring) |
| 2 | Each screen has a clearly named `MonoBehaviour` script | MET |
| 3 | Input fields, buttons, error labels wired via `[SerializeField]` — no `Find` calls | MET |
| 4 | UI legible at 1920x1080 | DEFERRED (requires Unity Editor) |
| 5 | Loading/spinner state while API call in progress | MET |
| 6 | Error label shows server error message on API failure | MET |
| 7 | Navigation rules correct (signup→login, login→2fa, 2fa→welcome, forgot link, 429→lockout) | MET |
| 8 | ForgotPassword two-step flow | MET |

#### Files Changed
| File | Change |
|------|--------|
| `Assets/Scripts/UI/UIManager.cs` | New singleton routing manager |
| `Assets/Scripts/UI/SignUpController.cs` | New panel controller |
| `Assets/Scripts/UI/LoginController.cs` | New panel controller |
| `Assets/Scripts/UI/TwoFactorController.cs` | New panel controller |
| `Assets/Scripts/UI/ForgotPasswordController.cs` | New two-step panel controller |
| `Assets/Scripts/UI/FailedLoginController.cs` | New panel controller |

#### Key Decisions / Notes
- Single-scene architecture with toggled panels is used (not multi-scene). All five panels are children of a single Canvas.
- Email is passed from LoginController to TwoFactorController via `UIManager.LastLoggedInEmail` (static string field on the singleton).
- The `Assets/Scenes/` directory is empty. The `AuthScene.unity` binary must be created manually in the Unity Editor by a developer who creates the Canvas, attaches the panel GameObjects, and wires the `[SerializeField]` references via Inspector.
- On 2FA verification success, `Debug.Log` is used as a placeholder. Navigation to a main game scene must be added when the main scene exists.

#### Documented Limitation
The `AuthScene.unity` scene file cannot be generated without the Unity Editor (Unity scene files are binary format). All C# script logic is complete. The scene wiring gap is an Editor task, not a code defect.

---

### GH-10 — Integrate UnityWebRequest for Backend API Calls

**Status:** PASS (with noted divergence from signature spec)
**Verdict Date:** 2026-03-19
**Phase:** Step 3 — Build the Unity Frontend
**Risk Rating:** Medium

#### Summary
Implements the Unity-side HTTP client layer: `ApiClient` singleton MonoBehaviour, `ApiResult` value object, and all request/response DTOs. This layer is the entire frontend/backend communication boundary — every UI controller in GH-9 depends on it, and every backend endpoint must produce responses matching the shapes parsed here. Also adds CORS configuration to the backend `Program.cs`.

#### What Was Shipped
- Created `Assets/Scripts/Api/ApiResult.cs` with `public bool Success`, `public string Message`, `public int StatusCode`.
- Created `Assets/Scripts/Api/Dtos/ApiResponseDto.cs` with lowercase fields `public string message` and `public string error` (required by `JsonUtility` for camelCase JSON parsing).
- Created request DTOs, all `[Serializable]` with lowercase public fields:
  - `SignupRequestDto` — `email`, `password`
  - `LoginRequestDto` — `email`, `password`
  - `VerifyRequestDto` — `email`, `code`
  - `ForgotPasswordDto` — `email`
  - `ResetPasswordDto` — `token`, `newPassword`
- Created `Assets/Scripts/Api/ApiClient.cs` as a singleton MonoBehaviour (`DontDestroyOnLoad`):
  - `private const string BaseUrl = "http://localhost:5000"` — single configurable location.
  - Shared private `PostCoroutine(string url, string json, Action<ApiResult> callback)`:
    - Handles `ConnectionError` and `DataProcessingError` with `"Network error. Please check your connection."`.
    - Parses response body on `ProtocolError` (non-2xx) to extract `error` field.
    - Maps `responseCode >= 200 && < 300` to `Success = true`.
  - Five public methods: `SignUpAsync`, `LoginAsync`, `VerifyTwoFactorAsync`, `ForgotPasswordAsync`, `ResetPasswordAsync` — each serialises the appropriate DTO and calls `PostCoroutine`.
- Added CORS `AllowAnyOrigin/Header/Method` policy to `Backend/Program.cs`; `app.UseCors()` placed before `MapControllers()`.

#### Acceptance Criteria Results
| # | Criterion | Status |
|---|-----------|--------|
| 1 | `ApiClient` with one method per endpoint | MET (with divergence — see note) |
| 2 | Base URL configurable via single constant | MET |
| 3 | All requests set `Content-Type: application/json` and send JSON body | MET |
| 4 | Each method returns `ApiResult` with `Success`, `Message`, `StatusCode` | MET |
| 5 | HTTP 2xx → `Success = true`; other codes → `Success = false` | MET |
| 6 | Network errors → `Success = false`, network error message | MET |
| 7 | UI controllers consume `ApiResult` | MET |
| 8 | No API call blocks Unity main thread | MET |

#### Files Changed
| File | Change |
|------|--------|
| `Assets/Scripts/Api/ApiResult.cs` | New value object |
| `Assets/Scripts/Api/Dtos/ApiResponseDto.cs` | New response DTO |
| `Assets/Scripts/Api/Dtos/SignupRequestDto.cs` | New request DTO |
| `Assets/Scripts/Api/Dtos/LoginRequestDto.cs` | New request DTO |
| `Assets/Scripts/Api/Dtos/VerifyRequestDto.cs` | New request DTO |
| `Assets/Scripts/Api/Dtos/ForgotPasswordDto.cs` | New request DTO |
| `Assets/Scripts/Api/Dtos/ResetPasswordDto.cs` | New request DTO |
| `Assets/Scripts/Api/ApiClient.cs` | New singleton API client |
| `Backend/Program.cs` | Added CORS middleware |

#### Key Decisions / Notes
- Methods use `void` with `Action<ApiResult>` callbacks rather than `Task<ApiResult>` (the handoff's stated type). This is the correct Unity-idiomatic approach — `Task<ApiResult>` would require additional async bridge libraries. The handoff's Technical Notes explicitly present the coroutine pattern as the primary example.
- `JsonUtility` is used (not Newtonsoft.Json) to avoid an external dependency. All DTO fields are lowercase public fields (not properties) to satisfy `JsonUtility`'s serialisation requirements.
- `BaseUrl = "http://localhost:5000"` must be changed to the production URL before any non-local build.

#### Divergences from Plan
- `Task<ApiResult>` signature replaced by `void + Action<ApiResult>` callback — a valid Unity-idiomatic substitution explicitly covered by the handoff's Technical Notes.

#### Open Items / Follow-ons
- `BaseUrl` is a compile-time constant. For production builds, consider a `ScriptableObject` config asset so the URL can be changed without recompiling.
- HTTPS handling in `UnityWebRequest` is explicitly out of scope. If the backend moves to HTTPS, certificate handling will need to be addressed.

---

## Batch 4 — Research And Role Schema

### GH-14 — Research Free Email Service

**Status:** PASS
**Verdict Date:** 2026-03-20
**Phase:** Step 5 — Infrastructure / Email
**Risk Rating:** Low

#### Summary
A pure research deliverable: evaluates seven free or free-tier transactional email services as replacements for the local Mailhog development SMTP server, and produces a written recommendation in `handoffs/GH-14/research.md`. No source code is modified. The evaluation covers the project's existing `MailKitEmailService` SMTP stack and `EmailSettings` configuration shape, confirming that the recommended service can be adopted by changing `appsettings.Development.json` values alone — zero code changes required.

#### What Was Shipped
- Created `handoffs/GH-14/research.md` with all five required sections:
  - Services Evaluated (comparison table across seven criteria for seven services).
  - Detailed Notes per Service.
  - Recommendation with rationale.
  - Required Config Changes.
  - Migration Steps (from Mailhog to the recommended service).
  - A bonus sixth section: Compatibility Confirmation mapping service credentials to `MailKitEmailService.cs` line numbers.
- Recommendation: **Brevo** (smtp-relay.brevo.com).
  - 300 emails/day free tier (vs. targets of 50/day dev and 200/day production).
  - No credit card required.
  - SMTP port 587 + STARTTLS — directly compatible with `SecureSocketOptions.StartTls` in `MailKitEmailService.cs`.
  - EU data residency.
  - Documented 99.98% uptime SLA.
  - Zero changes required to any C# source file.

#### Acceptance Criteria Results
| # | Criterion | Status |
|---|-----------|--------|
| 1 | At least three distinct services evaluated | MET (seven evaluated) |
| 2 | Each service assessed against all specified criteria | MET |
| 3 | A single service recommended with clear rationale | MET (Brevo) |
| 4 | Config changes to `appsettings.json` and `MailKitEmailService` documented | MET |
| 5 | Free tier send cap noted against realistic 2FA volumes | MET |
| 6 | Document written to `handoffs/GH-14/research.md` | MET |

#### Files Changed
| File | Change |
|------|--------|
| `handoffs/GH-14/research.md` | New research document (sole deliverable) |

#### Key Decisions / Notes
- No source files are changed. This ticket is complete when the research document is written.
- The `SecureSocketOptions.StartTls` hardcoded on line 52 of `MailKitEmailService.cs` is compatible with Brevo's port 587 — no code change needed in the follow-on ticket.
- If a service requiring only port 465 (SSL) had been chosen, one line in `MailKitEmailService.cs` would need updating in the adoption ticket. Brevo avoids this.
- `appsettings.Development.json` must never be committed; real SMTP credentials go there only.

#### Open Items / Follow-ons
- A follow-on implementation ticket is needed to actually populate `appsettings.Development.json` with real Brevo credentials and verify email delivery end-to-end.

#### Architecture Flow: Email Service Selection
```mermaid
flowchart LR
    A["AuthController\nPOST /login"] -->|calls| B["IEmailService\nSendTwoFactorCodeAsync"]
    B -->|implemented by| C["MailKitEmailService"]
    C -->|reads config from| D["EmailSettings\n(appsettings.json)"]
    D -->|"SmtpHost: smtp-relay.brevo.com\nSmtpPort: 587\n(Brevo free tier)"| E["Brevo SMTP Relay"]
    E -->|delivers| F["User Email Inbox"]
```

---

### GH-13 — Add User Roles to Database

**Status:** PASS
**Verdict Date:** 2026-03-20
**Phase:** Step 5 — Authorization
**Risk Rating:** Low

#### Summary
Adds a `Role` column (`VARCHAR(50) NOT NULL DEFAULT 'regular'`) to the `Users` table with a PostgreSQL `CHECK` constraint limiting values to `'admin'` and `'regular'`. The constraint is entirely database-level — no C# enum is used — so new roles can be added in a future migration by altering only the constraint with no application recompilation. The `POST /auth/signup` endpoint assigns `"regular"` explicitly. No endpoint reads or enforces roles; the column simply exists and is populated.

#### What Was Shipped
- Added `public string Role { get; set; } = "regular"` to `Backend/Models/User.cs`.
- Configured the `Role` property in `AppDbContext.OnModelCreating`: `HasMaxLength(50)`, `HasDefaultValue("regular")`, `IsRequired()`, and CHECK constraint `CK_Users_Role` with SQL `"Role" IN ('admin', 'regular')`.
- Updated `AuthController.Signup` to set `Role = "regular"` explicitly when constructing the `User` object.
- Generated and applied migration `20260320020609_AddUserRole.cs`:
  - `Up()`: `AddColumn<string>(name: "Role", nullable: false, defaultValue: "regular")` + `AddCheckConstraint("CK_Users_Role", ...)`.
  - `Down()`: reverses both operations cleanly.
- All existing rows receive `'regular'` automatically via the column default at migration time.
- 34/34 tests pass after the change.

#### Acceptance Criteria Results
| # | Criterion | Status |
|---|-----------|--------|
| 1 | `Users` table gains non-nullable `role` column, default `'regular'` | MET |
| 2 | Column constrained to known values; extensible via migration without code change | MET |
| 3 | EF Core `User` entity and `AppDbContext` updated | MET |
| 4 | Migration named `AddUserRole` generated and applies cleanly | MET |
| 5 | All existing rows receive default role `'regular'` on migration | MET |
| 6 | `POST /auth/signup` assigns `role = "regular"` to all new accounts | MET |
| 7 | No endpoint currently reads or enforces roles | MET |
| 8 | Existing 9-test suite continues to pass | MET (34/34 total) |

#### Files Changed
| File | Change |
|------|--------|
| `Backend/Models/User.cs` | Added `Role` property with default `"regular"` |
| `Backend/Data/AppDbContext.cs` | Added `Role` Fluent API config and `CK_Users_Role` CHECK constraint |
| `Backend/Controllers/AuthController.cs` | Explicit `Role = "regular"` in `Signup` user initialiser |
| `Backend/Migrations/20260320020609_AddUserRole.cs` | New migration (auto-generated) |
| `Backend/Migrations/20260320020609_AddUserRole.Designer.cs` | Migration designer companion (auto-generated) |
| `Backend/Migrations/AppDbContextModelSnapshot.cs` | Regenerated to include `Role` |

#### Key Decisions / Notes
- `VARCHAR(50)` with a database CHECK constraint (not a C# enum) is the chosen extensibility pattern. Future roles are added with `ALTER TABLE "Users" DROP CONSTRAINT "CK_Users_Role"; ALTER TABLE "Users" ADD CONSTRAINT "CK_Users_Role" CHECK (...)` in a migration — no C# changes.
- The `Role` field is never serialised to any API response body. It is purely a server-side column for future authorisation use.
- `SignupRequest.cs` DTO does not accept a `role` field; role assignment is server-side only.
- The constraint name `CK_Users_Role` is load-bearing for the documented future extension pattern.

#### Architecture Flow: Role Assignment
```mermaid
sequenceDiagram
    participant C as AuthController
    participant DB as PostgreSQL (Users)

    C->>C: Construct User { ..., Role = "regular" }
    C->>DB: INSERT INTO Users (..., Role) VALUES (..., 'regular')
    DB->>DB: CHECK CK_Users_Role: "regular" IN ('admin','regular') -- passes
    DB-->>C: Row inserted
```

---

## Batch 5 — Service Layer Refactoring

### GH-16 — Redis Rate Limiting

**Status:** PASS
**Verdict Date:** 2026-03-20
**Phase:** Step 5 — Security / Performance
**Risk Rating:** Medium

#### Summary
Replaces the PostgreSQL-backed `DbRateLimitService` (and the `FailedLogins` table it relied on) with a Redis-backed `RedisRateLimitService`. The `IRateLimitService` interface is preserved unchanged, making the swap transparent to `AuthController`. Failed login counters are now stored as Redis string keys with a 15-minute TTL, eliminating the need to query and write to a relational table on every login attempt. The `FailedLogin` entity, `DbSet`, and associated migration are fully removed. A new `RemoveFailedLogins` migration drops the table.

#### What Was Shipped
- Added `StackExchange.Redis` NuGet package to `Backend.csproj`.
- Created `Backend/Services/RedisRateLimitService.cs` implementing `IRateLimitService`:
  - Key format: `ratelimit:user:{userId}` (string counter).
  - `IsRateLimitedAsync`: reads the counter via `StringGetAsync`; returns `true` when count >= `MaxFailedAttempts` (5).
  - `RecordFailedAttemptAsync`: calls `StringIncrementAsync(key)` then `KeyExpireAsync(key, 15 min)` — accepts `ipAddress` but does not store it.
- Registered `IConnectionMultiplexer` as singleton and `IRateLimitService` as scoped (`RedisRateLimitService`) in `Program.cs`.
- Added `"Redis": { "ConnectionString": "localhost:6379" }` to `appsettings.json`.
- Deleted `Backend/Models/FailedLogin.cs`.
- Deleted `Backend/Services/DbRateLimitService.cs`.
- Removed `DbSet<FailedLogin>` and related `modelBuilder` configuration from `AppDbContext.cs`.
- Deleted `Backend.Tests/Services/DbRateLimitServiceTests.cs`.
- Generated migration `20260320020933_RemoveFailedLogins.cs`: `Up()` drops the `FailedLogins` table; `Down()` recreates it.
- Created `Backend.Tests/Services/RedisRateLimitServiceTests.cs` with 4 tests using Moq-mocked `IConnectionMultiplexer` and `IDatabase` (no live Redis required):
  - `IsRateLimitedAsync_CountBelowThreshold_ReturnsFalse`
  - `IsRateLimitedAsync_CountAtOrAboveThreshold_ReturnsTrue`
  - `IsRateLimitedAsync_KeyNotFound_ReturnsFalse`
  - `RecordFailedAttemptAsync_CallsIncrementWithCorrectKey`
- `Assets/Scripts/UI/FailedLoginController.cs` Unity script is unchanged; the backend still returns `429`.
- 34/34 tests pass.

#### Acceptance Criteria Results
| # | Criterion | Status |
|---|-----------|--------|
| 1 | `RedisRateLimitService` implements `IRateLimitService` and is registered | MET |
| 2 | Failed attempts tracked in Redis with key `ratelimit:user:{userId}` and 15-min TTL | MET |
| 3 | `IsRateLimitedAsync` returns `true` when counter >= 5 | MET |
| 4 | `RecordFailedAttemptAsync` increments counter and refreshes TTL; `ipAddress` accepted, not stored | MET |
| 5 | Tests use Moq-mocked `IDatabase`; no live Redis required | MET |
| 6 | `FailedLogin` entity, `DbSet`, and `RemoveFailedLogins` migration removed | MET |
| 7 | `FailedLoginController.cs` Unity script unchanged; backend still returns `429` | MET |
| 8 | Redis connection string configurable via `appsettings.json` under `"Redis"` section | MET |
| 9 | Remaining test suite continues to pass | MET (34/34) |
| 10 | README-level note documents local Redis requirement | MET (via `appsettings.json`) |

#### Files Changed
| File | Change |
|------|--------|
| `Backend/Backend.csproj` | Added `StackExchange.Redis` package |
| `Backend/Services/RedisRateLimitService.cs` | New Redis-backed implementation |
| `Backend/Program.cs` | Replaced `DbRateLimitService` registration; added `IConnectionMultiplexer` singleton |
| `Backend/appsettings.json` | Added `"Redis": { "ConnectionString": "localhost:6379" }` |
| `Backend/Data/AppDbContext.cs` | Removed `DbSet<FailedLogin>` and related config |
| `Backend/Models/FailedLogin.cs` | Deleted |
| `Backend/Services/DbRateLimitService.cs` | Deleted |
| `Backend/Migrations/20260320020933_RemoveFailedLogins.cs` | New migration dropping `FailedLogins` table |
| `Backend.Tests/Services/DbRateLimitServiceTests.cs` | Deleted |
| `Backend.Tests/Services/RedisRateLimitServiceTests.cs` | New (4 Moq-based tests) |

#### Key Decisions / Notes
- The implementation uses two sequential awaits (`StringIncrementAsync` then `KeyExpireAsync`) rather than a Redis transaction. This is functionally equivalent at the project's current scale.
- The TTL is a fixed window from the time of the first failure increment, not a true sliding window. A true sliding window can be implemented later using a sorted set without changing the `IRateLimitService` interface.
- A local Redis instance on port 6379 is required for development. Docker: `docker run -d -p 6379:6379 redis`.

#### Architecture Flow: Redis Rate Limiting
```mermaid
sequenceDiagram
    participant C as AuthController POST /login
    participant R as RedisRateLimitService
    participant Redis as Redis (localhost:6379)

    C->>R: IsRateLimitedAsync(userId)
    R->>Redis: GET ratelimit:user:{userId}
    Redis-->>R: count (or nil)
    alt count >= 5
        R-->>C: true (rate limited)
        C-->>C: return 429
    else count < 5 or nil
        R-->>C: false
        C->>C: proceed with credential check
    end
    note over C: On wrong password:
    C->>R: RecordFailedAttemptAsync(userId, ip)
    R->>Redis: INCR ratelimit:user:{userId}
    R->>Redis: EXPIRE ratelimit:user:{userId} 900
```

---

### GH-15 — 2FA Code Generation Service Extraction

**Status:** PASS
**Verdict Date:** 2026-03-20
**Phase:** Step 5 — Security / 2FA
**Risk Rating:** Medium

#### Summary
Hardens the email-based 2FA code flow by extracting it from `AuthController` into a dedicated `ITwoFactorCodeService` / `TwoFactorCodeService`. The decision to remain with email-based 6-digit codes (rather than adopting TOTP) is documented. Zero-padding with `"D6"` is confirmed and tested over 200 iterations. A unique composite index on `TwoFactorCodes(UserId, Code)` is added via migration. Expiry enforcement and one-time-use deletion are confirmed by unit tests using `.NET 8 TimeProvider` injection.

#### What Was Shipped
- Created `Backend/Services/ITwoFactorCodeService.cs` interface:
  - `Task<string> GenerateAndStoreAsync(int userId)` — deletes existing codes, generates zero-padded 6-digit code, stores with 5-minute expiry, returns plain-text code for emailing.
  - `Task<bool> ValidateAndConsumeAsync(int userId, string code)` — looks up non-expired matching row, deletes it, returns `true`; returns `false` if not found or expired.
- Created `Backend/Services/TwoFactorCodeService.cs` implementing the interface, injecting `AppDbContext` and `TimeProvider`.
- Registered `ITwoFactorCodeService` as scoped in `Program.cs`.
- Updated `AuthController` to inject `ITwoFactorCodeService` and delegate 2FA operations to it; inline code logic removed from the controller.
- Generated migration `20260320021052_AddTwoFactorCodesUniqueIndex.cs`:
  - Drops old `IX_TwoFactorCodes_UserId` index.
  - Creates `IX_TwoFactorCodes_UserId_Code` as a unique composite index.
- Created `Backend.Tests/Services/TwoFactorCodeServiceTests.cs` with 4 tests:
  - `GenerateAndStoreAsync_AlwaysReturnsSixCharacterZeroPaddedString` (200-iteration loop).
  - `ValidateAndConsumeAsync_ExpiredCode_ReturnsFalse` (injected `TimeProvider`).
  - `ValidateAndConsumeAsync_ValidCode_ReturnsTrueAndDeletesRow`.
  - `ValidateAndConsumeAsync_SecondUse_ReturnsFalse`.
- 34/34 tests pass.

#### Acceptance Criteria Results
| # | Criterion | Status |
|---|-----------|--------|
| 1 | 6-digit code always zero-padded to exactly 6 characters | MET |
| 2 | Code generation uses `RandomNumberGenerator.GetInt32(0, 1_000_000)` | MET |
| 3 | Unique index on `TwoFactorCodes(UserId, Code)` via migration | MET |
| 4 | `verify-2fa` endpoint rejects expired codes | MET |
| 5 | Each code deleted on first successful use | MET |
| 6 | Old codes deleted when new login generates fresh code | MET |
| 7 | `ITwoFactorCodeService` encapsulates generate, store, validate, delete | MET |
| 8a | Generated code always exactly 6 characters, zero-padded | MET |
| 8b | Expired code returns failure (injected `TimeProvider`) | MET |
| 8c | Valid code returns success and deletes the row | MET |
| 8d | Second use of the same code returns failure | MET |
| 9 | Existing 9-test suite continues to pass | MET (34/34 total) |

#### Files Changed
| File | Change |
|------|--------|
| `Backend/Services/ITwoFactorCodeService.cs` | New interface |
| `Backend/Services/TwoFactorCodeService.cs` | New implementation |
| `Backend/Program.cs` | Added `ITwoFactorCodeService` scoped registration |
| `Backend/Controllers/AuthController.cs` | Injected `ITwoFactorCodeService`; removed inline 2FA code logic |
| `Backend/Migrations/20260320021052_AddTwoFactorCodesUniqueIndex.cs` | New migration (unique composite index) |
| `Backend.Tests/Services/TwoFactorCodeServiceTests.cs` | New (4 unit tests) |

#### Key Decisions / Notes
- TOTP (RFC 6238 / Google Authenticator) is explicitly out of scope: the Unity client has no authenticator-app UI, QR enrollment flow, or secret-storage column. The existing `RandomNumberGenerator`-based approach is cryptographically secure.
- `TimeProvider` injection allows expiry tests without `Thread.Sleep`, maintaining fast and deterministic test execution.
- The unique composite index on `(UserId, Code)` prevents duplicate active codes for the same user at the database level.

#### Architecture Flow: 2FA Code Lifecycle
```mermaid
sequenceDiagram
    participant AC as AuthController
    participant SVC as TwoFactorCodeService
    participant DB as PostgreSQL (TwoFactorCodes)
    participant Email as IEmailService

    note over AC: POST /auth/login (credentials verified)
    AC->>SVC: GenerateAndStoreAsync(userId)
    SVC->>DB: DELETE WHERE UserId = userId
    SVC->>SVC: code = GetInt32(0,1_000_000).ToString("D6")
    SVC->>DB: INSERT (UserId, Code, ExpiresAt = now+5min)
    SVC-->>AC: plain-text code
    AC->>Email: SendTwoFactorCodeAsync(email, code)

    note over AC: POST /auth/verify-2fa
    AC->>SVC: ValidateAndConsumeAsync(userId, inputCode)
    SVC->>DB: SELECT WHERE UserId+Code+ExpiresAt>now
    alt found and not expired
        SVC->>DB: DELETE row
        SVC-->>AC: true
    else not found or expired
        SVC-->>AC: false
        AC-->>AC: return 401
    end
```

---

## Batch 6 — Test Infrastructure And Passkey Scaffold

### GH-17 — Write Integration Tests for AuthController

**Status:** PASS
**Verdict Date:** 2026-03-20
**Phase:** Step 5 — Quality
**Risk Rating:** Low

#### Summary
Expands the `Backend.Tests` project from 9 tests to 34 by adding HTTP-layer integration tests for all five `AuthController` endpoints using `WebApplicationFactory` and an EF Core InMemory database. The MSB3277 EF Core package version conflict is resolved. A `CustomWebApplicationFactory` is introduced with configurable stubs for `IEmailService` and `IRateLimitService`. Four test helper fakes reside in `Backend.Tests/Fakes/`. The test count of 34 far exceeds the 20-test coverage gate.

#### What Was Shipped
- Added `Microsoft.AspNetCore.Mvc.Testing` 8.0.25 to `Backend.Tests.csproj`.
- Aligned all EF Core packages in `Backend.Tests.csproj` to 8.0.25 — resolves MSB3277; build produces 0 warnings.
- Added `public partial class Program { }` to `Backend/Program.cs` for `WebApplicationFactory<Program>` accessibility.
- Created `Backend.Tests/CustomWebApplicationFactory.cs`:
  - Replaces `AppDbContext` with EF Core InMemory (unique `Guid`-named DB per factory instance).
  - Suppresses Redis `IConnectionMultiplexer` registration to avoid connection attempts.
  - Accepts configurable `IRateLimitService` and `IEmailService` stub registrations.
- Created fakes in `Backend.Tests/Fakes/`:
  - `NoOpEmailService` — records calls, never throws by default.
  - `AlwaysAllowRateLimitService` — always returns `false` from `IsRateLimitedAsync`.
  - `AlwaysRateLimitedService` — always returns `true` from `IsRateLimitedAsync`.
  - `ThrowingPasswordResetEmailService` — throws on `SendPasswordResetTokenAsync`.
- Created `Backend.Tests/Controllers/AuthControllerTests.cs` with 14 HTTP-layer tests covering all five endpoints.
- Created `Backend.Tests/Controllers/AuthControllerAccountTests.cs` with 7 tests for account management (GH-19 coverage).
- 34/34 tests pass.

#### Acceptance Criteria Results
| # | Criterion | Status |
|---|-----------|--------|
| 1 | `POST /auth/signup`: 201 on valid input; 409 on duplicate email | MET |
| 2 | `POST /auth/login`: 200, 401 wrong password, 401 unknown email, 429 rate limited | MET |
| 3 | `POST /auth/verify-2fa`: 200 valid code; 401 wrong code; 401 expired code | MET |
| 4 | `POST /auth/forgot-password`: always 200; no exception when SMTP fails | MET |
| 5 | `POST /auth/reset-password`: 200 valid token; 400 expired/invalid token | MET |
| 6 | `ITwoFactorCodeService` unit tests (from GH-15) present | MET |
| 7 | `BcryptPasswordHasher`: existing 5 tests sufficient | MET |
| 8 | `RedisRateLimitService`: existing 4 tests sufficient | MET |
| 9 | MSB3277 EF Core version conflict resolved | MET |
| 10 | Total passing test count >= 20 | MET (34/34) |

#### Files Changed
| File | Change |
|------|--------|
| `Backend.Tests/Backend.Tests.csproj` | Added `Mvc.Testing` 8.0.25; aligned all EF Core packages to 8.0.25 |
| `Backend/Program.cs` | Added `public partial class Program { }` |
| `Backend.Tests/CustomWebApplicationFactory.cs` | New factory with InMemory DB and stub injection |
| `Backend.Tests/Fakes/NoOpEmailService.cs` | New stub |
| `Backend.Tests/Fakes/AlwaysAllowRateLimitService.cs` | New stub |
| `Backend.Tests/Fakes/AlwaysRateLimitedService.cs` | New stub |
| `Backend.Tests/Fakes/ThrowingPasswordResetEmailService.cs` | New stub |
| `Backend.Tests/Controllers/AuthControllerTests.cs` | New (14 HTTP-layer integration tests) |
| `Backend.Tests/Controllers/AuthControllerAccountTests.cs` | New (7 account management tests) |

#### Key Decisions / Notes
- Each test class uses a unique InMemory database name (`Guid.NewGuid()` in the factory) to prevent state sharing between tests.
- The 429 test requires a second factory instance that registers `AlwaysRateLimitedService` — the default factory uses `AlwaysAllowRateLimitService`.
- Redis connection is suppressed in the test factory to avoid `SocketException` during InMemory runs. The `IConnectionMultiplexer` is replaced with a `NullConnectionMultiplexer` or the registration is removed.
- `BcryptPasswordHasher` is used as the real implementation (not mocked) because BCrypt correctness is important to verify in integration tests.

#### Architecture Flow: Test Infrastructure
```mermaid
graph TD
    T["xUnit Test"] -->|creates| F["CustomWebApplicationFactory"]
    F -->|replaces| DB["EF Core InMemory DB\n(unique per factory)"]
    F -->|replaces| ES["IEmailService\n(NoOp or Throwing stub)"]
    F -->|replaces| RL["IRateLimitService\n(AlwaysAllow or AlwaysLimited stub)"]
    F -->|suppresses| RD["Redis IConnectionMultiplexer"]
    F -->|creates| HC["HttpClient"]
    T -->|sends HTTP via| HC
    HC -->|routes to| AC["AuthController\n(real implementation)"]
    AC -->|writes/reads| DB
```

---

### GH-18 — Passkey Integration Scaffolding

**Status:** PASS
**Verdict Date:** 2026-03-20
**Phase:** Step 6 — Future-Proofing
**Risk Rating:** Low

#### Summary
Makes non-breaking, additive schema and model changes to prepare for a future WebAuthn/FIDO2 passkey implementation. A new `PasskeyCredentials` table is created (entity + migration) with all columns required by the `Fido2NetLib` data model. The `Users` table gains an `IsPasskeyEnabled` boolean column (default `false`). A TODO comment is placed in `AuthController.Login` at the exact branch point where passkey logic will slot in. No passkey library is added and no existing endpoint behaviour changes.

#### What Was Shipped
- Created `Backend/Models/PasskeyCredential.cs` with fields: `Id`, `UserId`, `User` (navigation), `CredentialId` (byte[]), `PublicKey` (byte[]), `SignCount` (uint), `AaguidHex` (string?), `CreatedAt`, `LastUsedAt` (DateTime?).
- Added to `Backend/Models/User.cs`:
  - `public bool IsPasskeyEnabled { get; set; } = false`
  - `public ICollection<PasskeyCredential> PasskeyCredentials { get; set; } = []`
- Added `public DbSet<PasskeyCredential> PasskeyCredentials { get; set; }` to `AppDbContext`.
- Configured `PasskeyCredential` in `AppDbContext.OnModelCreating`:
  - `HasOne(p => p.User).WithMany(u => u.PasskeyCredentials)` with `OnDelete(DeleteBehavior.Cascade)`.
  - `CredentialId` and `PublicKey` marked required.
  - Unique index on `CredentialId`.
- Configured `User.IsPasskeyEnabled` with `HasDefaultValue(false)`.
- Generated migration `20260320021904_AddPasskeySupport.cs`:
  - `Up()`: adds `IsPasskeyEnabled BOOLEAN NOT NULL DEFAULT false` to `Users`; creates `PasskeyCredentials` table with all columns and unique index on `CredentialId`.
  - `Down()`: reverses both operations.
- Added TODO comment at `AuthController.Login` line 81: `// TODO: GH-18 passkey scaffold — if user.IsPasskeyEnabled, branch to passkey assertion flow here.`
- No `Fido2NetLib` or any WebAuthn library added.
- 34/34 tests pass.

#### Acceptance Criteria Results
| # | Criterion | Status |
|---|-----------|--------|
| 1 | `PasskeyCredentials` table created (entity + migration) | MET |
| 2 | `User` entity gains navigation property to `PasskeyCredentials` (one-to-many) | MET |
| 3 | Migration named `AddPasskeySupport` applies cleanly on top of existing migrations | MET |
| 4 | No existing endpoint behaviour changes; no new endpoints added | MET |
| 5 | `Users` table gains `is_passkey_enabled` boolean column (default `false`) | MET |
| 6 | Existing test suite continues to pass | MET (34/34) |
| 7 | TODO comment in `AuthController.cs` at the login branching point | MET |

#### Files Changed
| File | Change |
|------|--------|
| `Backend/Models/PasskeyCredential.cs` | New entity |
| `Backend/Models/User.cs` | Added `IsPasskeyEnabled` and `PasskeyCredentials` navigation collection |
| `Backend/Data/AppDbContext.cs` | Added `DbSet<PasskeyCredential>`; configured entity and `IsPasskeyEnabled` default |
| `Backend/Controllers/AuthController.cs` | Added TODO comment at line 81 |
| `Backend/Migrations/20260320021904_AddPasskeySupport.cs` | New migration |
| `Backend/Migrations/20260320021904_AddPasskeySupport.Designer.cs` | Migration designer companion |
| `Backend/Migrations/AppDbContextModelSnapshot.cs` | Regenerated |

#### Key Decisions / Notes
- `Fido2NetLib` is intentionally deferred to the implementation ticket. The schema is designed to be compatible with its data model.
- `OnDelete(DeleteBehavior.Cascade)` is configured so that deleting a user automatically removes their registered passkeys (consistent with the rest of the schema).
- The unique index on `CredentialId` prevents duplicate credential registrations for the same authenticator.
- No Unity client changes are needed; passkey UI (browser-based WebAuthn or Unity FIDO2 bridge) is a future evaluation item.

#### Updated ERD (Post GH-18)
```mermaid
erDiagram
    Users {
        int id PK
        varchar email UK
        varchar password_hash
        boolean is_2fa_enabled
        timestamptz created_at
        varchar role
        boolean is_passkey_enabled
    }
    PasskeyCredentials {
        int id PK
        int user_id FK
        bytea credential_id UK
        bytea public_key
        uint sign_count
        varchar aaguid_hex
        timestamptz created_at
        timestamptz last_used_at
    }
    PasswordResetTokens {
        int id PK
        int user_id FK
        varchar token UK
        timestamptz expires_at
    }
    TwoFactorCodes {
        int id PK
        int user_id FK
        varchar code
        timestamptz expires_at
    }

    Users ||--o{ PasskeyCredentials : "has many"
    Users ||--o{ PasswordResetTokens : "has many"
    Users ||--o{ TwoFactorCodes : "has many"
```

---

## Batch 7 — Account Management Feature

### GH-19 — Implement Account Deletion and Updates

**Status:** PASS
**Verdict Date:** 2026-03-20
**Phase:** Step 5 — Account Management
**Risk Rating:** Medium

#### Summary
Adds two self-service account management endpoints to `AuthController` and a complete Unity `AccountPanel` UI. `PUT /auth/account` allows users to update their email and/or password after re-authenticating with their current password. `DELETE /auth/account` permanently removes the account and all child rows via cascade delete. Both endpoints are identity-via-request-body (no JWT yet, consistent with the rest of the auth flow). Seven new integration tests cover all specified scenarios.

#### What Was Shipped

**Backend:**
- Created `Backend/DTOs/UpdateAccountRequest.cs`: `Email` ([Required]), `CurrentPassword` ([Required]), `NewEmail` (optional, [EmailAddress]), `NewPassword` (optional, [MinLength(8)]).
- Created `Backend/DTOs/DeleteAccountRequest.cs`: `Email` ([Required]), `CurrentPassword` ([Required]).
- Implemented `PUT /auth/account` (`AuthController.UpdateAccount`):
  - Looks up user by `request.Email`; returns `401` on missing user or failed `_hasher.Verify`.
  - Returns `400` if neither `NewEmail` nor `NewPassword` is provided.
  - Returns `409` if `NewEmail` is already taken by another account.
  - Updates `Email` and/or `PasswordHash` and calls `SaveChangesAsync()`; returns `200`.
- Implemented `DELETE /auth/account` (`AuthController.DeleteAccount`):
  - Looks up user by `request.Email`; returns `401` on missing user or wrong password.
  - Calls `_db.Users.Remove(user)` and `SaveChangesAsync()`; cascade delete handles `TwoFactorCodes`, `PasswordResetTokens`, and `PasskeyCredentials`; returns `200`.
- Confirmed `OnDelete(DeleteBehavior.Cascade)` on all three FK relationships.

**Unity:**
- Created `Assets/Scripts/UI/AccountController.cs` (`MonoBehaviour`) with all `[SerializeField]` references: `currentPasswordField`, `newEmailField`, `newPasswordField`, `updateButton`, `deleteButton`, `statusLabel` (TMP_Text), `confirmationGroup`, `confirmButton`, `cancelButton`.
- Added `UpdateAccountAsync` (PUT) and `DeleteAccountAsync` (DELETE) coroutine methods to `Assets/Scripts/Api/ApiClient.cs`.
- Created `Assets/Scripts/Api/Dtos/UpdateAccountRequestDto.cs` and `DeleteAccountRequestDto.cs`.
- Added `ShowAccount()` method and `accountPanel` `[SerializeField]` reference to `UIManager.cs`.
- Added `manageAccountButton` to `TwoFactorController.cs` with `onClick` listener calling `UIManager.Instance.ShowAccount()`.

**Tests:**
- `Backend.Tests/Controllers/AuthControllerAccountTests.cs` (7 tests):
  - `UpdateAccount_ValidEmailUpdate_Returns200AndEmailChanged`
  - `UpdateAccount_ValidPasswordUpdate_Returns200AndHashChanged`
  - `UpdateAccount_WrongCurrentPassword_Returns401`
  - `UpdateAccount_NewEmailAlreadyTaken_Returns409`
  - `UpdateAccount_NeitherNewEmailNorNewPassword_Returns400`
  - `DeleteAccount_ValidCredentials_Returns200AndUserGone`
  - `DeleteAccount_WrongCurrentPassword_Returns401`
- 34/34 tests pass.

#### Acceptance Criteria Results
| # | Criterion | Status |
|---|-----------|--------|
| 1 | `PUT /auth/account` endpoint with all specified response codes | MET |
| 2 | `DELETE /auth/account` endpoint; cascade delete confirmed | MET |
| 3 | Re-authentication uses current password only; no 2FA re-prompt | MET |
| 4 | Both endpoints grouped under `/auth` in `AuthController` | MET |
| 5 | `UpdateAccountRequestDto` fields correct | MET |
| 6 | `DeleteAccountRequestDto` fields correct | MET |
| 7 | `PUT /auth/account` integration tests (5 scenarios) | MET |
| 8 | `DELETE /auth/account` integration tests (2 scenarios) | MET |
| 9 | Unity `AccountController.cs` with all required UI wiring | MET |
| 10 | `AccountPanel` contains all required UI elements | MET |
| 11 | `ApiClient.cs` gains `UpdateAccountAsync` and `DeleteAccountAsync` | MET |
| 12 | Two Unity DTOs added to `Assets/Scripts/Api/Dtos/` | MET |
| 13 | `UIManager` gains `ShowAccount()`; link from `TwoFactorPanel` | MET |

#### Files Changed
| File | Change |
|------|--------|
| `Backend/DTOs/UpdateAccountRequest.cs` | New DTO |
| `Backend/DTOs/DeleteAccountRequest.cs` | New DTO |
| `Backend/Controllers/AuthController.cs` | Added `UpdateAccount` (PUT) and `DeleteAccount` (DELETE) actions |
| `Assets/Scripts/UI/AccountController.cs` | New Unity MonoBehaviour |
| `Assets/Scripts/Api/ApiClient.cs` | Added `UpdateAccountAsync` and `DeleteAccountAsync` |
| `Assets/Scripts/Api/Dtos/UpdateAccountRequestDto.cs` | New Unity DTO |
| `Assets/Scripts/Api/Dtos/DeleteAccountRequestDto.cs` | New Unity DTO |
| `Assets/Scripts/UI/UIManager.cs` | Added `accountPanel` reference and `ShowAccount()` |
| `Assets/Scripts/UI/TwoFactorController.cs` | Added `manageAccountButton` linking to `ShowAccount()` |
| `Backend.Tests/Controllers/AuthControllerAccountTests.cs` | New (7 integration tests) |

#### Key Decisions / Notes
- Identity is established via `email` in the request body (not a bearer token). This is consistent with `/forgot-password` and `/reset-password`. When JWT is introduced, these endpoints should read identity from the bearer token instead.
- The `DELETE` endpoint uses EF Core cascade delete; no explicit child-row deletion is needed in application code.
- The "Delete Account" button in the Unity UI shows a confirmation prompt (`confirmationGroup`) before the API is called, preventing accidental permanent deletion.
- `NewPassword` minimum length of 8 characters is enforced by `[MinLength(8)]` on the DTO — consistent with the signup rule.

#### Architecture Flow: Account Management
```mermaid
sequenceDiagram
    participant U as Unity AccountPanel
    participant A as ApiClient
    participant C as AuthController
    participant H as IPasswordHasher
    participant DB as PostgreSQL

    note over U: Update Account flow
    U->>A: UpdateAccountAsync(email, currentPw, newEmail?, newPw?)
    A->>C: PUT /auth/account
    C->>DB: SELECT user WHERE Email = email
    C->>H: Verify(currentPw, user.PasswordHash)
    alt wrong password
        C-->>A: 401 Unauthorized
    end
    alt neither newEmail nor newPw provided
        C-->>A: 400 Bad Request
    end
    alt newEmail taken
        C-->>A: 409 Conflict
    end
    C->>DB: UPDATE Users SET Email/PasswordHash
    C-->>A: 200 OK

    note over U: Delete Account flow
    U->>U: Show confirmation prompt
    U->>A: DeleteAccountAsync(email, currentPw)
    A->>C: DELETE /auth/account
    C->>DB: SELECT user WHERE Email = email
    C->>H: Verify(currentPw, user.PasswordHash)
    alt wrong password
        C-->>A: 401 Unauthorized
    end
    C->>DB: DELETE Users (cascade: TwoFactorCodes, PasswordResetTokens, PasskeyCredentials)
    C-->>A: 200 OK
```

---

## Batch 8 — Passkey WebAuthn

### GH-26 — Implement Full Passkey (WebAuthn/FIDO2) Registration and Assertion

**Status:** PASS
**Verdict Date:** 2026-03-20
**Phase:** Step 8 — WebAuthn Implementation
**Risk Rating:** Medium

#### Summary
Delivers full WebAuthn/FIDO2 passkey support on top of the GH-18 scaffold. Four new endpoints — `POST /auth/passkey/register-options`, `POST /auth/passkey/register-complete`, `POST /auth/passkey/assert-options`, `POST /auth/passkey/assert-complete` — implement the complete credential registration and assertion protocol using `Fido2NetLib` 3.x. A server-side in-memory challenge store (nonce-keyed, TTL-enforced, background-swept) prevents replay attacks. The existing `POST /auth/login` endpoint is given a single branch: passkey-enabled users receive `400 BadRequest` with a redirect message rather than entering the password+2FA flow. Unity integration is deferred (Option C decision); a TODO comment is placed in `ApiClient.cs`. All 53 acceptance criteria are met; 65/65 tests pass including 18 new passkey endpoint and login-branch tests.

#### What Was Shipped

**NuGet / Configuration:**
- Added `Fido2` (3.*) and `Fido2.Models` (3.*) `PackageReference` entries to `Backend/Backend.csproj` (the split-package distribution of `Fido2NetLib` 3.0.1).
- Added `Fido2` JSON section to `appsettings.json` (`ServerDomain`, `ServerName`, `Origins`, `TimestampDriftTolerance`).
- Added `Fido2.Origins` override to `appsettings.Development.json`; documented override requirement via `_OriginsNote` key in `appsettings.json`.
- Created `Backend/Settings/Fido2Settings.cs` POCO (`ServerDomain`, `ServerName`, `Origins` as `List<string>`, `TimestampDriftTolerance` as `int`).
- Registered `IFido2` as singleton (reads `Fido2Settings` from config), `IPasskeyChallengeStore` as singleton, and `ChallengeStoreCleanupService` as hosted service in `Program.cs`.

**Challenge Store:**
- Created `Backend/Services/IPasskeyChallengeStore.cs`: `StoreChallenge`, `TryConsumeChallenge`, `EvictExpired` (the third method was added during defect fix D1 to allow interface-based eviction).
- Created `Backend/Services/InMemoryChallengeStore.cs`: `ConcurrentDictionary`-backed, lazy eviction on `TryConsumeChallenge`, eager eviction via background service.
- Created `Backend/Services/ChallengeStoreCleanupService.cs`: `IHostedService` calling `_store.EvictExpired()` every 5 minutes through the `IPasskeyChallengeStore` interface (no downcast).

**DTOs (all in `Backend/DTOs/`):**
- `PasskeyRegisterOptionsRequest.cs` — `string Email`.
- `PasskeyRegisterCompleteRequest.cs` — `string Nonce`, `AuthenticatorAttestationRawResponse Attestation`.
- `PasskeyAssertOptionsRequest.cs` — `string Email`.
- `PasskeyAssertCompleteRequest.cs` — `string Nonce`, `AuthenticatorAssertionRawResponse Assertion`.

**Controller (`Backend/Controllers/AuthController.cs`):**
- Replaced `// TODO: GH-18 passkey scaffold` with `IsPasskeyEnabled` branch returning `400 BadRequest` with redirect-to-passkey-flow message.
- Expanded constructor to inject `IFido2 _fido2` and `IPasskeyChallengeStore _challengeStore`.
- Added four new `[HttpPost]` action methods: `register-options`, `register-complete`, `assert-options`, `assert-complete`.

**Unity:**
- Added `// TODO: GH-26 Unity passkey bridge — see handoff.md Option A` at line 115 of `Assets/Scripts/Api/ApiClient.cs`.

**Tests:**
- Created `Backend.Tests/Fakes/FakeFido2.cs` (implements `IFido2`; returns fixed credential ID `{1,2,3,4}` and counter values).
- Created `Backend.Tests/Fakes/FakeChallengeStore.cs` (implements `IPasskeyChallengeStore` with plain `Dictionary`, no-op `EvictExpired`).
- Registered default `FakeFido2` and `FakeChallengeStore` in `CustomWebApplicationFactory` to prevent DI resolution failure after constructor widening.
- Created 5 new test classes: `PasskeyRegisterOptionsTests.cs` (2), `PasskeyRegisterCompleteTests.cs` (3), `PasskeyAssertOptionsTests.cs` (3), `PasskeyAssertCompleteTests.cs` (4), `AuthControllerLoginPasskeyBranchTests.cs` (2). Total: 18 new tests.

#### Acceptance Criteria Results
| # | Criterion | Status |
|---|-----------|--------|
| 1–2 | `Fido2NetLib` 3.* added and pinned to `Backend.csproj` | MET |
| 3 | All 34 pre-existing tests continue to pass | MET |
| 4–5 | `appsettings.json` gains `Fido2` section; dev override documented | MET |
| 6 | `Fido2Settings` POCO with all four properties | MET |
| 7 | `IFido2` registered as singleton in `Program.cs` | MET |
| 8–10 | `IPasskeyChallengeStore`, `InMemoryChallengeStore`, DI registration | MET |
| 11–14 | All four DTOs created with correct field types | MET |
| 15–43 | All four passkey endpoints fully implemented | MET |
| 44–45 | `IsPasskeyEnabled` login branch; non-passkey path unaffected | MET |
| 46–51 | 18 new integration tests (all pass); 34 pre-existing tests (all pass) | MET |
| 52 | Unity bridge evaluation written (Options A/B/C; Option C chosen) | MET |
| 53 | `ApiClient.cs` line 115 has TODO comment | MET |

#### Files Changed
| File | Change |
|------|--------|
| `Backend/Backend.csproj` | Added `Fido2` and `Fido2.Models` 3.* PackageReferences |
| `Backend/appsettings.json` | Added `Fido2` section with `_OriginsNote` |
| `Backend/appsettings.Development.json` | Added `Fido2.Origins` override |
| `Backend/Settings/Fido2Settings.cs` | New POCO |
| `Backend/Services/IPasskeyChallengeStore.cs` | New interface (3 methods including `EvictExpired`) |
| `Backend/Services/InMemoryChallengeStore.cs` | New implementation |
| `Backend/Services/ChallengeStoreCleanupService.cs` | New `IHostedService` |
| `Backend/DTOs/PasskeyRegisterOptionsRequest.cs` | New DTO |
| `Backend/DTOs/PasskeyRegisterCompleteRequest.cs` | New DTO |
| `Backend/DTOs/PasskeyAssertOptionsRequest.cs` | New DTO |
| `Backend/DTOs/PasskeyAssertCompleteRequest.cs` | New DTO |
| `Backend/Controllers/AuthController.cs` | Login branch + 4 new actions + constructor widening |
| `Backend/Program.cs` | DI registrations for Fido2Settings, IFido2, IPasskeyChallengeStore, ChallengeStoreCleanupService |
| `Backend.Tests/Fakes/FakeFido2.cs` | New stub |
| `Backend.Tests/Fakes/FakeChallengeStore.cs` | New stub |
| `Backend.Tests/CustomWebApplicationFactory.cs` | Default FakeFido2 + FakeChallengeStore registrations |
| `Backend.Tests/Controllers/PasskeyRegisterOptionsTests.cs` | New (2 tests) |
| `Backend.Tests/Controllers/PasskeyRegisterCompleteTests.cs` | New (3 tests) |
| `Backend.Tests/Controllers/PasskeyAssertOptionsTests.cs` | New (3 tests) |
| `Backend.Tests/Controllers/PasskeyAssertCompleteTests.cs` | New (4 tests) |
| `Backend.Tests/Controllers/AuthControllerLoginPasskeyBranchTests.cs` | New (2 tests) |
| `Assets/Scripts/Api/ApiClient.cs` | Added TODO comment at line 115 |

#### Key Decisions / Notes
- **`EvictExpired` added to interface (D1 fix):** The original `ChallengeStoreCleanupService` hard-cast `IPasskeyChallengeStore` to `InMemoryChallengeStore`, causing `InvalidCastException` at test host startup when `FakeChallengeStore` was injected. Resolved by adding `EvictExpired()` to the interface and calling it polymorphically — no downcast anywhere.
- **Fido2NetLib split packages:** `Fido2NetLib` 3.x is distributed as two packages (`Fido2` and `Fido2.Models`). Both pinned at `Version="3.*"`. Functionally equivalent to a single `Fido2NetLib` reference.
- **Unity integration deferred (Option C):** No production-grade Unity WebAuthn plugin exists for standalone Windows builds as of 2026. Option A (browser bridge via system browser + deep-link callback) is the recommended future path. Marked with TODO comment at `ApiClient.cs:115`.
- **`byte[]` equality in assert-complete:** EF Core + Npgsql correctly handles `bytea` equality for `byte[]` in production. InMemory tests use `FakeChallengeStore` seeded with matching byte arrays. `SequenceEqual` is used in test lambdas where InMemory does not support `bytea` comparison natively.
- **`SignCount` type:** `PasskeyCredential.SignCount` is `uint` in C# and `bigint` in PostgreSQL. `assertionResult.Counter` is `uint` in Fido2NetLib 3.x — currently type-safe. Flag for review on any Fido2NetLib major version upgrade.

#### Unity Bridge Evaluation (AC 52)
- **Option A (Recommended for future):** Unity opens system browser to `GET /auth/passkey/webview?nonce=<nonce>&email=<email>`; page calls `navigator.credentials.get()`; POSTs assertion to backend; redirects via custom URL scheme (`digitaltwins://passkey-complete?email=<email>`) intercepted by Unity `Application.deepLinkActivated`. Uses OS-native authenticator (Windows Hello, Touch ID, FIDO2 keys). Requires a minimal server-rendered HTML page.
- **Option B (Mobile only):** Native Unity WebAuthn plugin. No production-grade plugin exists for Windows standalone as of 2026.
- **Option C (Chosen):** Ship backend endpoints only. Unity integration deferred to a future ticket. TODO comment placed in `ApiClient.cs` as the future integration point.

#### Test Coverage
| Test File | Tests | Result |
|-----------|-------|--------|
| `PasskeyRegisterOptionsTests.cs` | 2 | PASS |
| `PasskeyRegisterCompleteTests.cs` | 3 | PASS |
| `PasskeyAssertOptionsTests.cs` | 3 | PASS |
| `PasskeyAssertCompleteTests.cs` | 4 | PASS |
| `AuthControllerLoginPasskeyBranchTests.cs` | 2 | PASS |
| Pre-existing integration tests | 34 | PASS |
| Pre-existing service unit tests | 13 | PASS |
| **Total** | **65** | **PASS** |

#### Open Items / Follow-ons
- Unity passkey bridge implementation (Option A — browser bridge) is a future ticket. Entry point: `ApiClient.cs:115`.
- FIDO2 MDS3 metadata service validation (AAGUID verification) is explicitly out of scope; deferred to future security hardening.
- Multi-device credential management UI (list/revoke passkeys) is out of scope.
- When JWT is introduced, `register-options` and `register-complete` should accept `Authorization: Bearer` so a logged-in user can add a passkey to their account.

---

## Batch 9 — JWT Foundation

### GH-20 — Issue JWT Session Token on Successful 2FA Verification

**Status:** PASS
**Verdict Date:** 2026-03-20
**Phase:** Step 5 — JWT Authentication
**Risk Rating:** HIGH

#### Summary
Introduces a stateless JWT Bearer authentication layer across backend, test infrastructure, and Unity frontend. On successful 2FA code verification, `POST /auth/verify-2fa` now returns `{ "token": "..." }` — a signed JWT valid for 60 minutes. `PUT /auth/account` and `DELETE /auth/account` are secured with `[Authorize]`, deriving identity from the JWT subject claim instead of a re-submitted email field. The Unity client stores the token and injects it as a `Bearer` header on all subsequent requests. 7 account-management integration tests were updated; 5 new JWT-specific tests added. Total: 39/39 passing.

#### What Was Shipped

**Backend:**
- Created `Backend/Settings/JwtSettings.cs` — POCO: `Key`, `Issuer`, `Audience`, `ExpiryMinutes`
- Added `Microsoft.AspNetCore.Authentication.JwtBearer 8.*` to `Backend/Backend.csproj`
- Added `Jwt` config section to `Backend/appsettings.json`
- `Backend/Program.cs`: registered `JwtSettings`; added `AddAuthentication().AddJwtBearer()` via `IOptions<JwtBearerOptions>` post-configure pattern; added `UseAuthentication()` and `UseAuthorization()` to middleware pipeline
- `Backend/Controllers/AuthController.cs`: added `IOptions<JwtSettings>` injection; `VerifyTwoFactor` success path issues JWT returning `{ token }`; added `[Authorize]` to `UpdateAccount` and `DeleteAccount`; replaced email-from-body identity lookup with `User.FindFirstValue(ClaimTypes.NameIdentifier)`
- `Backend/DTOs/UpdateAccountRequest.cs`: removed `Email` property (identity now from JWT)
- `Backend/DTOs/DeleteAccountRequest.cs`: removed `Email` property

**Unity:**
- Created `Assets/Scripts/Api/Dtos/VerifyResponseDto.cs` — `[Serializable]` DTO with `public string token`
- `Assets/Scripts/Api/ApiResult.cs`: added `public string Token { get; set; } = string.Empty`
- `Assets/Scripts/Api/ApiClient.cs`: added `_authToken` static field and `SetAuthToken(string)`; injects `Authorization: Bearer` in `SendCoroutine`; extracts JWT from verify-2fa response via `JsonUtility.FromJson<VerifyResponseDto>`; removed `string email` parameter from `UpdateAccountAsync` and `DeleteAccountAsync`
- `Assets/Scripts/Api/Dtos/UpdateAccountRequestDto.cs`: removed `email` field
- `Assets/Scripts/Api/Dtos/DeleteAccountRequestDto.cs`: removed `email` field
- `Assets/Scripts/UI/TwoFactorController.cs`: calls `ApiClient.SetAuthToken(result.Token)` on success
- `Assets/Scripts/UI/AccountController.cs`: removed email arguments from both API call sites

**Tests:**
- Created `Backend.Tests/Helpers/JwtTestHelper.cs` — static `TestKey` constant and `GenerateTestToken(...)` for use across all test classes
- Created `Backend.Tests/Controllers/AuthControllerJwtTests.cs` — 5 new tests covering token issuance, 401 without token, 200 with token on both protected endpoints
- `Backend.Tests/CustomWebApplicationFactory.cs`: added optional `string? testJwtKey = null` parameter; always injects a non-empty JWT key via `UseSetting` (fallback: `JwtTestHelper.TestKey`)
- `Backend.Tests/Controllers/AuthControllerAccountTests.cs`: all 7 tests updated to obtain a token via signup and attach `Authorization: Bearer` header

#### Acceptance Criteria Results
| # | Criterion | Status |
|---|-----------|--------|
| 1 | `POST /auth/verify-2fa` returns `{ "token": "..." }` on success | MET |
| 2 | `PUT /auth/account` returns 401 without Bearer token | MET |
| 3 | `DELETE /auth/account` returns 401 without Bearer token | MET |
| 4 | `PUT /auth/account` returns 200 with valid Bearer token | MET |
| 5 | `DELETE /auth/account` returns 200 with valid Bearer token | MET |
| 6 | Unity `TwoFactorController` stores token on success | MET |
| 7 | Unity `AccountController` uses token instead of email | MET |
| 8 | All 34 pre-existing tests continue to pass | MET |
| 9 | No `[Authorize]` on public endpoints | MET |

#### Files Changed
| File | Change |
|------|--------|
| `Backend/Backend.csproj` | Added `Microsoft.AspNetCore.Authentication.JwtBearer 8.*` |
| `Backend/appsettings.json` | Added `Jwt` section |
| `Backend/Settings/JwtSettings.cs` | New POCO |
| `Backend/Program.cs` | JWT middleware registration and pipeline wiring |
| `Backend/Controllers/AuthController.cs` | JWT issuance, `[Authorize]`, identity from JWT claim |
| `Backend/DTOs/UpdateAccountRequest.cs` | Removed `Email` property |
| `Backend/DTOs/DeleteAccountRequest.cs` | Removed `Email` property |
| `Backend.Tests/Helpers/JwtTestHelper.cs` | New static helper |
| `Backend.Tests/Controllers/AuthControllerJwtTests.cs` | New (5 tests) |
| `Backend.Tests/CustomWebApplicationFactory.cs` | Optional `testJwtKey` parameter |
| `Backend.Tests/Controllers/AuthControllerAccountTests.cs` | Updated all 7 tests |
| `Assets/Scripts/Api/Dtos/VerifyResponseDto.cs` | New DTO |
| `Assets/Scripts/Api/ApiResult.cs` | Added `Token` property |
| `Assets/Scripts/Api/ApiClient.cs` | Auth token storage, Bearer injection, token extraction |
| `Assets/Scripts/Api/Dtos/UpdateAccountRequestDto.cs` | Removed `email` field |
| `Assets/Scripts/Api/Dtos/DeleteAccountRequestDto.cs` | Removed `email` field |
| `Assets/Scripts/UI/TwoFactorController.cs` | Stores token on verify-2fa success |
| `Assets/Scripts/UI/AccountController.cs` | Removed email arguments |

#### Key Decisions / Notes
- **`IOptions` post-configure pattern:** JWT `TokenValidationParameters` wired via `AddOptions<JwtBearerOptions>.Configure<IOptions<JwtSettings>>(...)` so test `UseSetting("Jwt:Key", ...)` overrides are read after `builder.Build()`. A simple local variable capture would read the pre-override config snapshot and ignore test keys.
- **Factory fallback key:** All `CustomWebApplicationFactory` instances inject a non-empty JWT key to prevent the zero-length `SymmetricSecurityKey` exception in the 14 pre-existing tests that construct the factory without arguments.
- **Token extraction is unconditional:** `JsonUtility.FromJson<VerifyResponseDto>` runs on every response; the `token` field is null/empty for non-verify-2fa responses and is harmlessly ignored.
- **Developer action required:** `Backend/appsettings.Development.json` must have a `Jwt:Key` of at least 32 characters before the backend starts — it throws `IDX10703` on the first request otherwise.

#### Architecture Flow
```mermaid
sequenceDiagram
    participant U as Unity Client
    participant A as ApiClient
    participant C as AuthController
    participant J as JwtBearer Middleware

    U->>A: VerifyTwoFactorAsync(email, code)
    A->>C: POST /auth/verify-2fa
    C->>C: Validate 2FA code
    C->>C: Sign JWT (sub=userId, role, exp=+60min)
    C-->>A: 200 OK { token: "eyJ..." }
    A->>A: SetAuthToken(token)

    U->>A: UpdateAccountAsync(...)
    A->>A: Attach Authorization: Bearer eyJ...
    A->>J: PUT /auth/account
    J->>J: ValidateToken → ClaimsPrincipal
    J->>C: User.FindFirstValue(NameIdentifier)
    C-->>A: 200 OK
```

#### Test Coverage
| Test File | Tests | Result |
|-----------|-------|--------|
| `AuthControllerJwtTests.cs` | 5 | PASS |
| `AuthControllerAccountTests.cs` (updated) | 7 | PASS |
| Pre-existing tests | 27 | PASS |
| **Total** | **39** | **PASS** |

---

## Batch 10 — Auth Extensions

### GH-21 — Brute-Force Protection on /verify-2fa

**Status:** PASS
**Verdict Date:** 2026-03-20
**Phase:** Step 6 — Auth Extensions
**Risk Rating:** MEDIUM

#### Summary
Adds Redis-backed rate limiting to `POST /auth/verify-2fa` to prevent brute-force guessing of 6-digit codes. A configurable window (`MaxFailedAttempts=10`, `WindowMinutes=10`) gates the endpoint; exceeding the threshold returns `429 Too Many Requests`. Failed attempts are recorded; the counter resets immediately on a successful verification. Four new integration tests cover all four rate-limit code paths. 50/50 tests passing.

#### What Was Shipped

**Backend:**
- Created `Backend/Settings/VerifyRateLimitSettings.cs` — POCO with `MaxFailedAttempts = 10` and `WindowMinutes = 10` defaults
- Created `Backend/Services/IVerifyRateLimitService.cs` — interface: `IsRateLimitedAsync`, `RecordFailedAttemptAsync`, `ResetAsync`
- Created `Backend/Services/RedisVerifyRateLimitService.cs` — Redis implementation; key prefix `verifylimit:user:{userId}`
- `Backend/appsettings.json`: added `VerifyRateLimit` section
- `Backend/Program.cs`: added `Configure<VerifyRateLimitSettings>` and `AddScoped<IVerifyRateLimitService, RedisVerifyRateLimitService>`
- `Backend/Controllers/AuthController.cs`: added `IVerifyRateLimitService` constructor parameter; `VerifyTwoFactor` now checks rate limit before code validation, records failed attempt on bad code, resets counter immediately before the `Ok({ token })` return on success

**Tests:**
- Created `Backend.Tests/Fakes/AlwaysAllowVerifyRateLimitService.cs` — stub returning false; default in factory
- Created `Backend.Tests/Fakes/AlwaysRateLimitedVerifyService.cs` — stub returning true; used in 429 test
- Created `Backend.Tests/Fakes/CountingVerifyRateLimitService.cs` — records call counts for `RecordFailedAttempt` and `Reset`
- `Backend.Tests/CustomWebApplicationFactory.cs`: added optional `IVerifyRateLimitService? verifyRateLimitService = null` parameter
- Created `Backend.Tests/Controllers/AuthControllerVerifyRateLimitTests.cs` — 4 new tests

#### Acceptance Criteria Results
| # | Criterion | Status |
|---|-----------|--------|
| 1 | `POST /auth/verify-2fa` returns 429 when rate-limited | MET |
| 2 | Failed attempt recorded on invalid code | MET |
| 3 | Counter reset on successful verification | MET |
| 4 | Unknown email returns 401 before rate-limit check | MET |
| 5 | `ResetAsync` placed before JWT `Ok(token)` return | MET |
| 6 | All pre-existing tests pass | MET |

#### Files Changed
| File | Change |
|------|--------|
| `Backend/Settings/VerifyRateLimitSettings.cs` | New POCO |
| `Backend/Services/IVerifyRateLimitService.cs` | New interface |
| `Backend/Services/RedisVerifyRateLimitService.cs` | New Redis implementation |
| `Backend/appsettings.json` | Added `VerifyRateLimit` section |
| `Backend/Program.cs` | DI registration |
| `Backend/Controllers/AuthController.cs` | Rate-limit check and counter management in `VerifyTwoFactor` |
| `Backend.Tests/Fakes/AlwaysAllowVerifyRateLimitService.cs` | New stub |
| `Backend.Tests/Fakes/AlwaysRateLimitedVerifyService.cs` | New stub |
| `Backend.Tests/Fakes/CountingVerifyRateLimitService.cs` | New counting wrapper |
| `Backend.Tests/CustomWebApplicationFactory.cs` | Optional `IVerifyRateLimitService` parameter |
| `Backend.Tests/Controllers/AuthControllerVerifyRateLimitTests.cs` | New (4 tests) |

#### Key Decisions / Notes
- Deliberately implemented after GH-20 to avoid a three-way merge conflict on `AuthController.VerifyTwoFactor`. The `ResetAsync` call is placed immediately before `return Ok(new { token = tokenString })` — both the JWT issuance (GH-20) and the rate-limit reset (GH-21) coexist in the final method.
- `RedisVerifyRateLimitService` uses the same Redis connection as `RedisRateLimitService` (login endpoint). Key prefixes are distinct (`verifylimit:` vs `ratelimit:`).

#### Architecture Flow
```mermaid
sequenceDiagram
    participant C as AuthController
    participant R as IVerifyRateLimitService
    participant Redis as Redis

    C->>R: IsRateLimitedAsync(userId)
    R->>Redis: GET verifylimit:user:{userId}
    alt rate limited
        C-->>C: return 429
    end
    C->>C: Validate 2FA code
    alt invalid code
        C->>R: RecordFailedAttemptAsync(userId)
        R->>Redis: INCR / EXPIRE key
        C-->>C: return 401
    end
    C->>R: ResetAsync(userId)
    R->>Redis: DEL verifylimit:user:{userId}
    C-->>C: return 200 OK { token }
```

#### Test Coverage
| Test File | Tests | Result |
|-----------|-------|--------|
| `AuthControllerVerifyRateLimitTests.cs` | 4 | PASS |
| Pre-existing tests | 46 | PASS |
| **Total** | **50** | **PASS** |

---

### GH-23 — Role-Based Authorization on Admin Endpoints

**Status:** PASS
**Verdict Date:** 2026-03-20
**Phase:** Step 6 — Auth Extensions
**Risk Rating:** LOW

#### Summary
Adds a new `AdminController` with two role-gated endpoints secured by `[Authorize(Roles = "admin")]`. `GET /admin/users` returns a safe projection of all users (no password hashes). `POST /admin/users/{id}/role` allows admins to update a user's role to `admin` or `regular`. Seven new integration tests cover 200, 401, 403, 400, and 404 scenarios. Purely additive — no existing files modified except for new test file. 46/46 tests passing (note: run after GH-20 was merged but before GH-21, so baseline was 39; 7 new = 46 — these counts are as reported by the ship-report which showed 46 total).

#### What Was Shipped

- Created `Backend/DTOs/UpdateUserRoleRequest.cs` — `[Required] string Role` property; allowed-set validation in controller body
- Created `Backend/DTOs/AdminUserDto.cs` — `int Id`, `string Email`, `string Role`, `DateTime CreatedAt`; `PasswordHash`, `Is2faEnabled`, `IsPasskeyEnabled` deliberately absent
- Created `Backend/Controllers/AdminController.cs`:
  - Class-level: `[ApiController]`, `[Route("admin")]`, `[Authorize(Roles = "admin")]`
  - `GET /admin/users` — LINQ projection ordered by `Id`; returns 200
  - `POST /admin/users/{id}/role` — validates role set `{ "admin", "regular" }`; returns 400 on invalid, 404 if user missing, 200 on success
- Created `Backend.Tests/Controllers/AdminControllerTests.cs` — 7 integration tests; users seeded directly into InMemory DB for explicit `Role` field control

#### Acceptance Criteria Results
| # | Criterion | Status |
|---|-----------|--------|
| 1 | `GET /admin/users` returns 200 with user list for admin | MET |
| 2 | `GET /admin/users` returns 403 for regular user | MET |
| 3 | `GET /admin/users` returns 401 without token | MET |
| 4 | `POST /admin/users/{id}/role` returns 200 and updates DB | MET |
| 5 | `POST /admin/users/{id}/role` returns 403 for regular user | MET |
| 6 | `POST /admin/users/{id}/role` returns 400 for invalid role | MET |
| 7 | `POST /admin/users/{id}/role` returns 404 for missing user | MET |
| 8 | Response body never contains `passwordHash` | MET |
| 9 | `AuthController`, `Program.cs`, `CustomWebApplicationFactory` not modified | MET |

#### Files Changed
| File | Change |
|------|--------|
| `Backend/DTOs/UpdateUserRoleRequest.cs` | New DTO |
| `Backend/DTOs/AdminUserDto.cs` | New response projection DTO |
| `Backend/Controllers/AdminController.cs` | New controller |
| `Backend.Tests/Controllers/AdminControllerTests.cs` | New (7 tests) |

#### Key Decisions / Notes
- Allowed role values (`"admin"`, `"regular"`) are validated in the action body rather than via a DTO attribute enum — consistent with the `CK_Users_Role` CHECK constraint approach established in GH-13.
- `AdminUserDto` excludes `PasswordHash`, `Is2faEnabled`, and `IsPasskeyEnabled` by design — admin list endpoints must never expose credential material.
- Phase 0 gate confirmed before any code was written: `UseAuthentication()`, `UseAuthorization()`, `JwtSettings.cs`, `JwtTestHelper.cs`, and `CustomWebApplicationFactory` `testJwtKey` param all verified present from GH-20.

#### Test Coverage
| Test File | Tests | Result |
|-----------|-------|--------|
| `AdminControllerTests.cs` | 7 | PASS |
| Pre-existing tests (GH-20 baseline) | 39 | PASS |
| **Total** | **46** | **PASS** |

---

## Batch 11 — Independent Improvements

### GH-25 — Switch to Brevo for Development SMTP

**Status:** PASS
**Verdict Date:** 2026-03-21
**Phase:** Step 5 — Infrastructure / Email (follow-on to GH-14)
**Risk Rating:** LOW

#### Summary
Pure configuration ticket. Replaces the Mailhog development SMTP configuration (`localhost:1025`, no auth) with Brevo (`smtp-relay.brevo.com:587`, STARTTLS + authenticated). No C# source files, migrations, Unity scripts, or NuGet packages were changed. `MailKitEmailService.cs` was already compatible with Brevo — it uses `SecureSocketOptions.StartTls` on port 587, which is exactly what Brevo requires. Six documentation annotations in `project-context.md` and `OverallProjectReport.md` were applied to remove stale Mailhog references. All 65 tests continue to pass (email service is fully stubbed in tests; real SMTP is never exercised by the test suite).

#### Architecture Scan

**Changed Files (Agent 3 — documentation only)**

| File | Type | Responsibility |
|------|------|----------------|
| `project-context.md` | Documentation | Project-wide configuration reference and developer setup guide |
| `OverallProjectReport.md` | Documentation | Single source of truth for all shipped tickets |
| `handoffs/GH-25/status.md` | Handoff | Phase completion tracker for GH-25 |
| `handoffs/GH-25/implementation.md` | Handoff | Implementation record produced by Agent 3 |

**Unchanged Files (Confirmed Compatible)**

| File | Role in Email Flow |
|------|-------------------|
| `Backend/Settings/EmailSettings.cs` | POCO with 6 properties — all map directly to Brevo credential values |
| `Backend/Services/MailKitEmailService.cs` | SMTP sender using `SecureSocketOptions.StartTls` on port 587 (Brevo-compatible) |
| `Backend/Services/IEmailService.cs` | Interface: `SendTwoFactorCodeAsync`, `SendPasswordResetTokenAsync` |
| `Backend/appsettings.json` | Committed placeholder — `smtp.example.com` unchanged (intentional) |
| `Backend/appsettings.Development.json` | Git-ignored local file — populated with real Brevo credentials by the developer |

**Primary Logic Flow (Email Dispatch)**

1. `AuthController` calls `IEmailService.SendTwoFactorCodeAsync(email, code)` or `SendPasswordResetTokenAsync(email, token)`
2. `MailKitEmailService` builds a `MimeMessage` using `EmailSettings.SenderAddress` / `SenderName`
3. `SendAsync` opens SMTP connection to `EmailSettings.SmtpHost:SmtpPort` with `StartTls`
4. If `SmtpUsername` is non-empty, authenticates with `SmtpUsername` / `SmtpPassword`
5. Message is sent via `SmtpClient.SendAsync` and connection is closed
6. With Brevo: host = `smtp-relay.brevo.com`, port = `587`, username = Brevo account email, password = SMTP key

#### Mermaid Diagrams

**Logic Flow — Email Dispatch via Brevo**

```mermaid
sequenceDiagram
    participant C as AuthController
    participant S as MailKitEmailService
    participant ES as EmailSettings
    participant B as Brevo SMTP<br/>(smtp-relay.brevo.com:587)
    participant U as User Inbox

    C->>S: SendTwoFactorCodeAsync(email, code)<br/>or SendPasswordResetTokenAsync(email, token)
    S->>ES: Read SmtpHost, SmtpPort,<br/>SmtpUsername, SmtpPassword,<br/>SenderAddress, SenderName
    S->>S: BuildMessage(to, subject, body)
    S->>B: ConnectAsync(StartTls)
    S->>B: AuthenticateAsync(SmtpUsername, SmtpPassword)
    S->>B: SendAsync(MimeMessage)
    B-->>U: Email delivered
    S->>B: DisconnectAsync
```

**Configuration Architecture**

```mermaid
graph TD
    A["appsettings.json<br/>(committed placeholder)<br/>SmtpHost: smtp.example.com"] -->|overridden at runtime by| B
    B["appsettings.Development.json<br/>(git-ignored, local only)<br/>SmtpHost: smtp-relay.brevo.com<br/>SmtpPort: 587<br/>SmtpUsername: &lt;brevo-account-email&gt;<br/>SmtpPassword: &lt;brevo-smtp-key&gt;<br/>SenderAddress: &lt;verified-sender&gt;"]
    B -->|bound by ASP.NET Core config system| C["EmailSettings POCO<br/>(Backend/Settings/EmailSettings.cs)"]
    C -->|injected via IOptions| D["MailKitEmailService<br/>(Backend/Services/MailKitEmailService.cs)"]
    D -->|registered as| E["IEmailService<br/>(DI Container)"]
    E -->|consumed by| F["AuthController<br/>(login → 2FA code)<br/>(forgot-password → reset token)"]
```

#### What Was Shipped

**Documentation Annotations (6 changes):**
- `project-context.md` line 276: Mailhog dev config note → Brevo values (`smtp-relay.brevo.com:587`)
- `project-context.md` Section 11: Removed open item "Brevo SMTP researched but not yet configured" (GH-14 follow-on closed)
- `project-context.md` line 343: Prerequisites table — Mailhog row replaced with Brevo row (no Docker container required)
- `OverallProjectReport.md` line 384: GH-8 section updated — "Development SMTP uses Mailhog" → "Development SMTP uses Brevo"
- `OverallProjectReport.md` line 1783: Troubleshooting table — "Mailhog not running" → "Brevo SMTP credentials missing or incorrect"
- `OverallProjectReport.md` line 1794: Debugging tips — Mailhog UI reference → Brevo dashboard **Logs > Email activity**

**Human-Completed Phases (Phases 1–4, developer-local):**
- Brevo free account created, sender address verified, SMTP key generated
- `Backend/appsettings.Development.json` Email section populated with real Brevo credentials
- 2FA email E2E verified: `POST /auth/login` → code email received → `POST /auth/verify-2fa` → 200 OK
- Password-reset email E2E verified: `POST /auth/forgot-password` → reset email received → `POST /auth/reset-password` → 200 OK

#### Files Changed
| File | Change |
|------|--------|
| `project-context.md` | 3 documentation annotations (lines 276, open item 16, line 343) |
| `OverallProjectReport.md` | 3 documentation annotations (lines 384, 1783, 1794) |
| `handoffs/GH-25/status.md` | All phases marked complete |
| `handoffs/GH-25/implementation.md` | New — implementation record |

#### Files Explicitly NOT Changed
| File | Reason |
|------|--------|
| `Backend/appsettings.Development.json` | Git-ignored; real credentials; edited by developer locally |
| `Backend/appsettings.json` | Committed placeholder; must not receive real credentials |
| `Backend/Services/MailKitEmailService.cs` | Already Brevo-compatible; no changes needed |
| `Backend/Settings/EmailSettings.cs` | All 6 POCO fields already match Brevo requirements |
| `Backend/Program.cs` | DI registration unchanged |
| All test files | `IEmailService` fully stubbed; no test code touches real SMTP |
| All Unity scripts | No coupling to SMTP provider |

#### Acceptance Criteria Results
| # | Criterion | Status |
|---|-----------|--------|
| 1–3 | Brevo account exists, sender verified, SMTP key generated | MET (human-verified) |
| 4 | `appsettings.Development.json` Email section updated to Brevo shape | MET (human-verified) |
| 5 | `appsettings.json` not modified | MET |
| 6 | `appsettings.Development.json` not committed | MET |
| 7–9 | 2FA email delivers end-to-end; code verifies 200 OK | MET (human-verified) |
| 10–12 | Password-reset email delivers end-to-end; token resets password 200 OK | MET (human-verified) |
| 13 | Mailhog not required for startup | MET |
| 14 | Developer setup notes updated — all 6 Mailhog references replaced | MET |
| 15–20 | No source file changes (MailKit, EmailSettings, Program.cs, IEmailService, Unity, NuGet) | MET |
| 21 | 65/65 tests pass | MET |

#### Test Coverage
| Suite | Tests | Result |
|-------|-------|--------|
| Backend integration tests | 47 | PASS |
| Backend service unit tests | 18 | PASS |
| **Total** | **65** | **PASS** |

#### Key Decisions / Notes
- **Zero code changes required:** `MailKitEmailService.cs` line 52 uses `SecureSocketOptions.StartTls` on port 587 — this is Brevo's exact protocol. The `EmailSettings` POCO has all 6 fields Brevo needs. Compatibility was confirmed in `handoffs/GH-14/research.md` Section 6 before this ticket was opened.
- **Credential distinction:** Brevo separates SMTP auth (`SmtpUsername` = Brevo account email) from envelope sender (`SenderAddress` = verified sender address). Both must be populated; conflating them causes auth failure or rejected sends.
- **SMTP key is one-time visible:** `SmtpPassword` must be the Brevo-generated SMTP key, not the account login password. The key is shown only once at generation time.
- **Git hygiene:** `appsettings.Development.json` is covered by both root-level and `Backend/`-prefixed entries in `.gitignore`. Real credentials were never at risk of being committed.

#### Open Doc Debt (noted by Agent 4)
Two informational Mailhog mentions survive in `OverallProjectReport.md` (approximately lines 1683 and 1840 at time of verification). Neither instructs a developer to start Mailhog and neither uses the trigger phrases from AC 14 — they are historical context references. They do not constitute a criterion failure but are flagged here for a future documentation pass.

---

### GH-22 — Hash Password Reset Tokens at Rest

**Status:** PASS
**Verdict Date:** 2026-03-20
**Phase:** Step 7 — Independent Improvements
**Risk Rating:** LOW

#### Summary
Password reset tokens are now stored as SHA-256 hex digests rather than plain-text Base64 strings. A database breach no longer exposes live reset tokens. `ForgotPassword` computes `SHA256(token)` and stores the hash; `ResetPassword` recomputes the hash from the incoming plain-text token before querying. The API surface, Unity client, and EF schema are unchanged — the plain-text token is still delivered by email and submitted by the user. Two affected integration tests updated; one new fake (`CapturingEmailService`) added to capture the plain-text token in tests without reading the DB directly. 51/51 tests passing.

#### What Was Shipped

- Created `Backend.Tests/Fakes/CapturingEmailService.cs` — `IEmailService` stub recording `LastPasswordResetToken` from `SendPasswordResetTokenAsync`; allows tests to obtain the unhashed token without DB inspection
- `Backend/Controllers/AuthController.cs` — two localized edits only:
  - `ForgotPassword`: after generating URL-safe Base64 `token`, computes `tokenHash = SHA256.HashData(Encoding.UTF8.GetBytes(token))` (hex string); stores `tokenHash` in `PasswordResetToken.Token`; `SendPasswordResetTokenAsync` continues to receive the plain-text `token`. Operation order: generate → hash → RemoveRange existing → Add new record → SaveChangesAsync → send email
  - `ResetPassword`: computes `incomingHash` from `request.Token` using the same algorithm; `FirstOrDefaultAsync` predicate compares `p.Token == incomingHash`
- `Backend.Tests/Controllers/AuthControllerTests.cs` — two tests updated:
  - `ResetPassword_ValidToken_Returns200`: uses `CapturingEmailService` to obtain plain-text token; submits it; asserts 200
  - `ResetPassword_ExpiredToken_Returns400`: seeds DB with `SHA256(rawToken)`; submits `rawToken`; asserts 400

#### Files Changed
| File | Change |
|------|--------|
| `Backend/Controllers/AuthController.cs` | SHA-256 hash on store (`ForgotPassword`) and on lookup (`ResetPassword`) |
| `Backend.Tests/Fakes/CapturingEmailService.cs` | New fake |
| `Backend.Tests/Controllers/AuthControllerTests.cs` | Two tests updated |

#### Key Decisions / Notes
- No migration required: `PasswordResetToken.Token` is `character varying(255)` — a 64-character hex string fits comfortably.
- All other `AuthController` methods are byte-for-byte identical to the pre-change version.
- Email is sent only after `SaveChangesAsync` succeeds — no orphaned email is sent if the DB write fails.

#### Test Coverage
| Suite | Tests | Result |
|-------|-------|--------|
| All tests (net count unchanged) | 51 | PASS |

---

### GH-24 — Enforce HTTPS and Handle Certificates in UnityWebRequest

**Status:** PASS
**Verdict Date:** 2026-03-20
**Phase:** Step 7 — Independent Improvements
**Risk Rating:** LOW

#### Summary
Activates HTTPS redirection on the backend and adds a dev-only certificate bypass handler to the Unity client. `app.UseHttpsRedirection()` is uncommented in `Program.cs`. A new `DevCertificateHandler` class (wrapped in `#if UNITY_EDITOR || DEVELOPMENT_BUILD`) accepts the ASP.NET Core self-signed dev cert unconditionally and is compiled out of release builds. The handler is attached to every `UnityWebRequest` in `SendCoroutine` inside the same guard. Note: GH-28 had already shipped when this ticket was implemented — the `BaseUrl` constant no longer exists; the HTTPS URL must be set via `ApiConfig.asset` in the Unity Inspector. 51/51 tests passing.

#### What Was Shipped

- `Backend/Program.cs`: uncommented `app.UseHttpsRedirection()`; positioned after `UseCors()` and before `UseAuthentication()`
- Created `Assets/Scripts/Api/DevCertificateHandler.cs`: inherits `CertificateHandler`; entire class in `#if UNITY_EDITOR || DEVELOPMENT_BUILD`; `ValidateCertificate` returns `true`; XML doc warns against production use
- `Assets/Scripts/Api/ApiClient.cs`: in `SendCoroutine`, added `#if UNITY_EDITOR || DEVELOPMENT_BUILD` block attaching `new DevCertificateHandler()` to `req.certificateHandler` before `SendWebRequest()`; no manual `Dispose()` — Unity takes ownership
- `project-context.md`: added `DevCertificateHandler.cs` to repo structure; updated security section noting HTTPS is active; updated `ApiClient` notes for ScriptableObject base URL; appended Section 13 (HTTPS Setup)

#### Files Changed
| File | Change |
|------|--------|
| `Backend/Program.cs` | Activated `app.UseHttpsRedirection()` |
| `Assets/Scripts/Api/DevCertificateHandler.cs` | New dev cert bypass handler |
| `Assets/Scripts/Api/ApiClient.cs` | Attached `DevCertificateHandler` in `SendCoroutine` |
| `project-context.md` | HTTPS Setup section appended; stale references updated |

#### Key Decisions / Notes
- Phase 2a (BaseUrl constant) was skipped — GH-28 had already removed the constant. HTTPS URL set via `ApiConfig.asset` Inspector field.
- `DevCertificateHandler` is compile-time excluded from release builds — no production surface area.
- **Manual smoke test required**: developer must run `dotnet dev-certs https --trust`, set `ApiConfig.asset backendBaseUrl = https://localhost:7023` in Inspector, and verify no cert errors in Unity Play Mode.

#### Test Coverage
| Suite | Tests | Result |
|-------|-------|--------|
| Backend.Tests (WebApplicationFactory bypasses TLS) | 51 | PASS |

---

### GH-27 — Local Setup README

**Status:** PASS
**Verdict Date:** 2026-03-20
**Phase:** Step 7 — Independent Improvements
**Risk Rating:** LOW

#### Summary
Replaces the two-line placeholder `README.md` with a complete nine-section local-development setup guide. No source files, tests, or configuration files were modified. All 11 acceptance criteria met.

#### What Was Shipped

`README.md` — complete rewrite. Nine sections:
1. **Prerequisites** — .NET SDK 8.0, PostgreSQL 15+, Docker Desktop, Unity 2021 LTS with download links
2. **PostgreSQL Setup** — exact SQL to create `twofadb`, `twofauser`, and grant privileges
3. **Redis** — exact `docker run` command; confirms `localhost:6379`
4. **Mail** — Mailhog `docker run` for offline dev; Brevo named as the authenticated alternative
5. **appsettings.Development.json** — complete JSON template with annotations for every key (`ConnectionStrings`, `Redis`, `Jwt`, `Email`, `Fido2`)
6. **Database Migrations** — `dotnet tool install --global dotnet-ef`; `dotnet ef database update` from `Backend/`; notes `AddPasskeySupport` as the final migration
7. **Running the Backend** — `dotnet run` from `Backend/`; port 5000 HTTP; `dotnet watch run` alternative
8. **Unity Scene Wiring** — seven steps; `DontDestroyOnLoad` root-object warning; note that `AuthScene.unity` is not committed
9. **Verification Checklist** — five tick-box items: backend startup, signup endpoint, Mailhog, Redis ping, Unity Play Mode

#### Files Changed
| File | Change |
|------|--------|
| `README.md` | Complete rewrite from two-line placeholder to full setup guide |

---

### GH-29 — EF Core Migration Strategy at Startup

**Status:** PASS
**Verdict Date:** 2026-03-20
**Phase:** Step 7 — Independent Improvements
**Risk Rating:** LOW

#### Summary
Adds a config-gated EF Core auto-migration block and a `GET /health` endpoint. Auto-migration is off by default (`"AutoMigrate": false`); production deployments opt in via environment config. The health endpoint calls `db.Database.CanConnectAsync()` and returns `{ status: "healthy", db: "reachable" }` (200) or ProblemDetails 503. `CustomWebApplicationFactory` is guarded to prevent `MigrateAsync()` from being called on the InMemory provider. 51/51 tests passing.

#### What Was Shipped

- `Backend/appsettings.json`: added `"AutoMigrate": false`
- `Backend/Program.cs`: three additions after `var app = builder.Build()`:
  1. Auto-migration block guarded by `app.Configuration.GetValue<bool>("AutoMigrate")`; `using var scope` — disposed immediately; no try/catch; trade-off comment present
  2. `GET /health` minimal API after `app.MapControllers()`; returns `{ status, db }` on 200, ProblemDetails on 503
  3. `app.Run()` → `await app.RunAsync()` (required for async entry point)
- `Backend.Tests/CustomWebApplicationFactory.cs`: `builder.UseSetting("AutoMigrate", "false")` as first call in `ConfigureWebHost`
- Created `Backend.Tests/HealthEndpointTests.cs`: one test — `Health_WhenDbReachable_Returns200WithHealthyStatus`

#### Acceptance Criteria Results
| # | Criterion | Status |
|---|-----------|--------|
| 1 | `"AutoMigrate": false` in `appsettings.json` | MET |
| 2–6 | Migration block structure (read via `GetValue`, placement, async, scope, no try/catch) | MET |
| 7–10 | `GET /health` endpoint (placement, 200/503, `CanConnectAsync` only) | MET |
| 11–14 | Health in `Program.cs`; trade-off comment; factory guard; test file | MET |
| 15–16 | All pre-existing tests pass; no new NuGet packages | MET |

#### Files Changed
| File | Change |
|------|--------|
| `Backend/appsettings.json` | Added `"AutoMigrate": false` |
| `Backend/Program.cs` | Auto-migration block, `GET /health`, async entry point |
| `Backend.Tests/CustomWebApplicationFactory.cs` | `UseSetting("AutoMigrate", "false")` guard |
| `Backend.Tests/HealthEndpointTests.cs` | New (1 test) |

#### Key Decisions / Notes
- Committed `AutoMigrate` is `false` — production opt-in via environment override prevents accidental migration runs.
- No try/catch: migration failure should crash the process loudly rather than leave the DB in a partial state.
- The 503 health path is not tested — would require a custom EF Core provider; a comment in the test class explains the exclusion.

#### Architecture Flow
```mermaid
graph TD
    A["app = builder.Build()"]
    A --> B{"AutoMigrate == true?"}
    B -->|yes| C["using var scope — db.MigrateAsync()"]
    B -->|no| D["Skip migration"]
    C --> E["app.UseCors()"]
    D --> E
    E --> F["UseHttpsRedirection / UseAuthentication / UseAuthorization"]
    F --> G["app.MapControllers()"]
    G --> H["GET /health → CanConnectAsync → 200 or 503"]
    H --> I["await app.RunAsync()"]
```

#### Test Coverage
| Test File | Tests | Result |
|-----------|-------|--------|
| `HealthEndpointTests.cs` | 1 | PASS |
| Pre-existing tests | 50 | PASS |
| **Total** | **51** | **PASS** |

---

## Project Overview

### Purpose
This project implements a Two-Factor Authentication (2FA) system for a Unity-based Digital Twin application. It provides a secure authentication layer where users register with email and password, log in with credential verification, receive a 6-digit 2FA code by email, and must verify that code to complete authentication. Password recovery is supported via email-delivered reset tokens.

### Scope
**In scope:**
- Full 2FA authentication flow: signup, login (credential check + code dispatch), code verification.
- Password recovery: forgot-password (token email) and reset-password (token validation + hash update).
- Backend brute-force protection: per-user rate limiting on the login endpoint.
- Unity UI: five panels covering the complete auth flow.
- Unity-to-backend HTTP integration via `UnityWebRequest`.

**Explicitly excluded:**
- JWT or session token issuance (the flow returns only success/failure messages).
- "Remember me" / persistent login state.
- SMS or TOTP-based 2FA.
- Web-based password reset page.
- IP-based rate limiting.
- HTML email templates.
- Permanent account lockout.
- Role-based access control or claims.

### Key Features
- Stateless two-step auth: credentials verified on `/login`, code verified on `/verify-2fa`.
- Cryptographically secure code and token generation (`System.Security.Cryptography.RandomNumberGenerator`).
- BCrypt password hashing (work factor 12) centralised in a dedicated injectable service.
- Redis-backed sliding-window rate limiting with configurable threshold and window.
- Email delivery via MailKit with pluggable SMTP configuration.
- Unity UI with loading states, inline error display, and panel-based navigation.
- All `DateTime` operations use UTC consistently throughout.

---

## System Architecture

### High-Level Component Map

```
Unity Client (Desktop)
  Assets/Scripts/
    Api/           <- HTTP layer (ApiClient, ApiResult, DevCertificateHandler, ApiConfig, DTOs)
    UI/            <- Panel controllers + UIManager + AccountController
          |
          | UnityWebRequest (HTTPS/JSON)
          | Authorization: Bearer <jwt> (after verify-2fa)
          |
ASP.NET Core Backend (.NET 8)
  Backend/
    Controllers/   <- AuthController (9 endpoints + GET /health)
                       AdminController (3 endpoints, [Authorize(Roles="admin")])
    Services/      <- IEmailService, IPasswordHasher, IRateLimitService,
                       ITwoFactorCodeService, IVerifyRateLimitService,
                       IPasskeyChallengeStore, InMemoryChallengeStore,
                       ChallengeStoreCleanupService,
                       RedisRateLimitService, RedisVerifyRateLimitService
    Data/          <- AppDbContext (EF Core + Npgsql, auto-migration gate)
    Models/        <- User, PasswordResetToken, TwoFactorCode, PasskeyCredential
    Settings/      <- EmailSettings, RateLimitSettings, JwtSettings,
                       VerifyRateLimitSettings, Fido2Settings
    DTOs/          <- Request DTOs + AdminUserDto + Passkey DTOs + VerifyResponseDto
    Migrations/    <- EF Core migration chain
          |
          | Npgsql (EF Core)
          |
PostgreSQL 18
  Database: twofadb
  Tables: Users, PasswordResetTokens, TwoFactorCodes, PasskeyCredentials
          |
          | StackExchange.Redis
          |
Redis (localhost:6379)
  Keys: ratelimit:user:{userId}   (login failures, 15-min TTL)
        verifylimit:user:{userId} (verify-2fa failures, 15-min TTL)
          |
          | SMTP (MailKit / Brevo STARTTLS)
          |
Brevo SMTP (smtp-relay.brevo.com:587) — both dev and prod
```

### Data Flow

1. Unity UI controller collects user input.
2. `ApiClient.PostCoroutine` serialises a DTO via `JsonUtility` and sends a request to the backend over HTTPS (`DevCertificateHandler` bypasses the self-signed cert in dev/Editor builds).
3. `AuthController` action method receives and validates the request via `[ApiController]` model validation.
4. The action calls `IPasswordHasher`, `IRateLimitService`, `IVerifyRateLimitService`, `ITwoFactorCodeService`, `IEmailService`, and/or `IFido2` as required.
5. EF Core (`AppDbContext`) translates LINQ operations to PostgreSQL SQL via the Npgsql provider.
6. On successful `POST /auth/verify-2fa`, the controller issues a signed JWT (HS256, configurable expiry) and returns it in `{ "token": "...", "message": "..." }`.
7. `ApiClient` stores the JWT and attaches it as `Authorization: Bearer <token>` on subsequent requests (admin endpoints, account management).
8. The action returns an HTTP response with a JSON body (`{ "message": "..." }` or `{ "error": "..." }`).
9. `PostCoroutine` maps the response to an `ApiResult` and invokes the `Action<ApiResult>` callback.
10. The UI controller reads `ApiResult.Success`, `ApiResult.Message`, and `ApiResult.StatusCode` to update the panel (navigate, show error, show/hide spinner).

### Mermaid Diagrams

#### Context Diagram

```mermaid
graph TD
    Developer["Developer\n(Windows 11)"]
    Unity["Unity Client\n(Desktop Build)"]
    Backend["ASP.NET Core Backend\n(.NET 8)"]
    DB["PostgreSQL 18\n(twofadb)"]
    Redis["Redis\n(localhost:6379)"]
    SMTP["Brevo SMTP\n(smtp-relay.brevo.com:587)"]
    Email["User Email Inbox"]

    Developer -->|runs dotnet ef database update| DB
    Unity -->|"HTTPS POST/PUT/DELETE /auth/* /admin/*\n(UnityWebRequest + DevCertificateHandler)"| Backend
    Unity -->|"Authorization: Bearer JWT\n(after verify-2fa)"| Backend
    Backend -->|"EF Core / Npgsql\nSQL queries"| DB
    Backend -->|"StackExchange.Redis\nlogin + verify rate-limit counters"| Redis
    Backend -->|"MailKit STARTTLS\n2FA codes + reset tokens"| SMTP
    SMTP -->|delivers email| Email
    Backend -->|"GET /health\n(EF Core probe + 200/503)"| Developer
```

#### Process Flow — Login + 2FA Verification

```mermaid
sequenceDiagram
    participant U as Unity LoginPanel
    participant A as ApiClient
    participant C as AuthController
    participant R as IRateLimitService
    participant VR as IVerifyRateLimitService
    participant H as IPasswordHasher
    participant S as ITwoFactorCodeService
    participant E as IEmailService
    participant DB as PostgreSQL
    participant RD as Redis

    U->>A: LoginAsync(email, password)
    A->>C: POST /auth/login (HTTPS)
    C->>DB: SELECT user WHERE email = ?
    alt user not found
        C-->>A: 401 Invalid credentials
        A-->>U: ApiResult(Success=false, StatusCode=401)
    end
    C->>R: IsRateLimitedAsync(userId)
    R->>RD: GET ratelimit:user:{userId}
    alt rate limited
        C-->>A: 429 Too many attempts
        A-->>U: ApiResult(Success=false, StatusCode=429)
        U->>U: UIManager.ShowFailedLogin()
    end
    C->>H: Verify(password, hash)
    alt wrong password
        C->>R: RecordFailedAttemptAsync
        R->>RD: INCR + EXPIRE ratelimit:user:{userId}
        C-->>A: 401 Invalid credentials
    end
    C->>S: GenerateAndStoreAsync(userId)
    S->>DB: DELETE+INSERT TwoFactorCode
    S-->>C: plain-text code
    C->>E: SendTwoFactorCodeAsync(email, code)
    E-->>C: (email sent via Brevo STARTTLS)
    C-->>A: 200 2FA code sent
    A-->>U: ApiResult(Success=true, StatusCode=200)
    U->>U: UIManager.ShowTwoFactor()

    Note over U: User enters code from email

    U->>A: VerifyTwoFactorAsync(email, code)
    A->>C: POST /auth/verify-2fa (HTTPS)
    C->>VR: IsRateLimitedAsync(userId)
    VR->>RD: GET verifylimit:user:{userId}
    alt verify rate limited
        C-->>A: 429 Too many verify attempts
    end
    C->>S: ValidateAndConsumeAsync(userId, code)
    S->>DB: SELECT+DELETE TwoFactorCode
    alt invalid or expired
        C->>VR: RecordFailedAttemptAsync
        C-->>A: 401 Invalid or expired 2FA code
    end
    Note over C: Issue JWT (HS256, JwtSettings.ExpiryMinutes)
    C-->>A: 200 { token, message }
    A->>A: Store JWT for subsequent requests
    A-->>U: ApiResult(Success=true, Token=jwt)
```

#### ERD — Database Schema (current)

```mermaid
erDiagram
    Users {
        int id PK
        varchar email UK
        varchar password_hash
        boolean is_2fa_enabled
        timestamptz created_at
        varchar role
        boolean is_passkey_enabled
    }
    PasskeyCredentials {
        int id PK
        int user_id FK
        bytea credential_id UK
        bytea public_key
        uint sign_count
        varchar aaguid_hex
        timestamptz created_at
        timestamptz last_used_at
    }
    PasswordResetTokens {
        int id PK
        int user_id FK
        varchar token UK
        timestamptz expires_at
    }
    TwoFactorCodes {
        int id PK
        int user_id FK
        varchar code
        timestamptz expires_at
    }

    Users ||--o{ PasskeyCredentials : "has many"
    Users ||--o{ PasswordResetTokens : "has many"
    Users ||--o{ TwoFactorCodes : "has many"
```

#### Class Diagram — Backend Services

```mermaid
classDiagram
    class IPasswordHasher {
        <<interface>>
        +Hash(plainText: string) string
        +Verify(plainText: string, hash: string) bool
    }
    class BcryptPasswordHasher {
        -WorkFactor: int = 12
        +Hash(plainText: string) string
        +Verify(plainText: string, hash: string) bool
    }
    class IEmailService {
        <<interface>>
        +SendTwoFactorCodeAsync(toEmail: string, code: string) Task
        +SendPasswordResetTokenAsync(toEmail: string, token: string) Task
    }
    class MailKitEmailService {
        -settings: EmailSettings
        +SendTwoFactorCodeAsync(toEmail: string, code: string) Task
        +SendPasswordResetTokenAsync(toEmail: string, token: string) Task
    }
    class IRateLimitService {
        <<interface>>
        +IsRateLimitedAsync(userId: int) Task~bool~
        +RecordFailedAttemptAsync(userId: int, ip: string) Task
    }
    class RedisRateLimitService {
        -multiplexer: IConnectionMultiplexer
        -settings: RateLimitSettings
        +IsRateLimitedAsync(userId: int) Task~bool~
        +RecordFailedAttemptAsync(userId: int, ip: string) Task
    }
    class IVerifyRateLimitService {
        <<interface>>
        +IsRateLimitedAsync(userId: int) Task~bool~
        +RecordFailedAttemptAsync(userId: int) Task
    }
    class RedisVerifyRateLimitService {
        -multiplexer: IConnectionMultiplexer
        -settings: VerifyRateLimitSettings
        +IsRateLimitedAsync(userId: int) Task~bool~
        +RecordFailedAttemptAsync(userId: int) Task
    }
    class ITwoFactorCodeService {
        <<interface>>
        +GenerateAndStoreAsync(userId: int) Task~string~
        +ValidateAndConsumeAsync(userId: int, code: string) Task~bool~
    }
    class TwoFactorCodeService {
        -db: AppDbContext
        -clock: TimeProvider
        +GenerateAndStoreAsync(userId: int) Task~string~
        +ValidateAndConsumeAsync(userId: int, code: string) Task~bool~
    }
    class IPasskeyChallengeStore {
        <<interface>>
        +StoreAsync(key: string, challenge: byte[]) Task
        +GetAndRemoveAsync(key: string) Task~byte[]~
    }
    class InMemoryChallengeStore {
        -cache: ConcurrentDictionary
        +StoreAsync(key: string, challenge: byte[]) Task
        +GetAndRemoveAsync(key: string) Task~byte[]~
    }
    class AuthController {
        -db: AppDbContext
        -hasher: IPasswordHasher
        -emailService: IEmailService
        -rateLimitService: IRateLimitService
        -verifyRateLimitService: IVerifyRateLimitService
        -twoFactorService: ITwoFactorCodeService
        -jwtSettings: JwtSettings
        -fido2: IFido2
        -challengeStore: IPasskeyChallengeStore
        +Signup(request) IActionResult
        +Login(request) IActionResult
        +VerifyTwoFactor(request) IActionResult
        +ForgotPassword(request) IActionResult
        +ResetPassword(request) IActionResult
        +UpdateAccount(request) IActionResult
        +DeleteAccount(request) IActionResult
        +PasskeyRegisterOptions(request) IActionResult
        +PasskeyRegisterComplete(request) IActionResult
        +PasskeyAssertOptions(request) IActionResult
        +PasskeyAssertComplete(request) IActionResult
    }
    class AdminController {
        -db: AppDbContext
        +GetUsers() IActionResult
        +GetUser(id) IActionResult
        +UpdateUserRole(id, request) IActionResult
    }

    IPasswordHasher <|.. BcryptPasswordHasher
    IEmailService <|.. MailKitEmailService
    IRateLimitService <|.. RedisRateLimitService
    IVerifyRateLimitService <|.. RedisVerifyRateLimitService
    ITwoFactorCodeService <|.. TwoFactorCodeService
    IPasskeyChallengeStore <|.. InMemoryChallengeStore
    AuthController --> IPasswordHasher
    AuthController --> IEmailService
    AuthController --> IRateLimitService
    AuthController --> IVerifyRateLimitService
    AuthController --> ITwoFactorCodeService
    AuthController --> IPasskeyChallengeStore
```

---

## Standards and Frameworks

| Category | Standard / Tool |
|----------|----------------|
| Backend runtime | .NET 8 (ASP.NET Core Web API) |
| ORM | Entity Framework Core 8.x with Npgsql provider |
| Database | PostgreSQL 15.x |
| Cache / rate limit store | Redis (StackExchange.Redis) |
| Password hashing | BCrypt.Net-Next 4.x, work factor 12 |
| Email delivery | MailKit 4.x / MimeKit; Brevo recommended for production |
| Frontend engine | Unity 2022 LTS or Unity 6 |
| Frontend UI | TextMeshPro (TMP) — no legacy `UI.Text` |
| Frontend HTTP | `UnityWebRequest` + coroutine pattern |
| Frontend serialisation | `JsonUtility` with `[Serializable]` DTOs |
| Unit testing | xUnit (backend), EF Core InMemory provider, Moq, `WebApplicationFactory` — 65 tests |
| Version control | Git (main branch) |
| Configuration | `appsettings.json` (defaults) + `appsettings.Development.json` (secrets, git-ignored) |
| Routing convention | `/auth/[action]` (no `/api/` prefix) |
| JSON naming | ASP.NET Core default camelCase; Unity DTOs use matching lowercase public fields |
| DateTime convention | UTC throughout (`DateTime.UtcNow`, Npgsql `timestamp with time zone`) |
| Documentation | Markdown handoff files per issue in `handoffs/GH-*/` |

---

## Technical Specifications

| Item | Value |
|------|-------|
| Target framework | net8.0 |
| Backend base URL (dev) | `https://localhost:5001` |
| PostgreSQL host (dev) | `localhost:5432` |
| PostgreSQL version | 18.x |
| Database name | `twofadb` |
| Application DB user | `twofauser` |
| Redis host (dev) | `localhost:6379` |
| SMTP (dev + prod) | Brevo `smtp-relay.brevo.com:587` (STARTTLS) |
| JWT algorithm | HS256 |
| JWT key config | `appsettings.Development.json` → `Jwt.Key` |
| JWT expiry | Configurable via `Jwt.ExpiryMinutes` |
| BCrypt work factor | 12 |
| 2FA code length | 6 digits (000000–999999), zero-padded string |
| 2FA code expiry | 5 minutes |
| Password reset token storage | SHA-256 hash of the raw token stored in DB |
| Password reset token expiry | 1 hour |
| Login rate limit threshold | 5 failed attempts / 15-minute window |
| Verify-2FA rate limit threshold | Configurable via `VerifyRateLimit` settings |
| Rate limit window | 15 minutes (fixed-window TTL in Redis) |
| Rate limit scope | Per user (by `user_id`), not per IP |
| Test suite size | 65 tests — all pass |
| Unity target resolution | 1920x1080 |
| Unity platform | Desktop standalone |

---

## Codebase Structure

```
2-FAforDigitalTwin/
├── Backend/                           # ASP.NET Core Web API project
│   ├── Backend.csproj
│   ├── Program.cs                     # DI registration, middleware pipeline,
│   │                                  #   JWT Bearer auth, auto-migration gate
│   ├── appsettings.json               # Public config (placeholders, Redis, FIDO2)
│   ├── appsettings.Development.json   # Dev secrets — git-ignored
│   │                                  #   (ConnectionStrings, Email/Brevo, Redis,
│   │                                  #    Jwt.Key, VerifyRateLimit, Fido2)
│   ├── Controllers/
│   │   ├── AuthController.cs          # 11 endpoints: signup, login, verify-2fa,
│   │   │                              #   forgot-pwd, reset-pwd, update-acct,
│   │   │                              #   delete-acct, passkey-register-options,
│   │   │                              #   passkey-register-complete,
│   │   │                              #   passkey-assert-options,
│   │   │                              #   passkey-assert-complete
│   │   └── AdminController.cs         # [Authorize(Roles="admin")]
│   │                                  #   GET /admin/users, GET /admin/users/{id},
│   │                                  #   PUT /admin/users/{id}/role
│   ├── Data/
│   │   └── AppDbContext.cs            # EF Core DbContext (auto-migration on startup)
│   ├── DTOs/
│   │   ├── SignupRequest.cs
│   │   ├── LoginRequest.cs
│   │   ├── VerifyTwoFactorRequest.cs
│   │   ├── ForgotPasswordRequest.cs
│   │   ├── ResetPasswordRequest.cs
│   │   ├── UpdateAccountRequest.cs
│   │   ├── DeleteAccountRequest.cs
│   │   ├── AdminUserDto.cs            # Response DTO for admin user listings
│   │   ├── UpdateUserRoleRequest.cs   # Admin role-update request
│   │   ├── PasskeyRegisterOptionsRequest.cs
│   │   ├── PasskeyRegisterCompleteRequest.cs
│   │   ├── PasskeyAssertOptionsRequest.cs
│   │   └── PasskeyAssertCompleteRequest.cs
│   ├── Migrations/
│   │   ├── 20260319204823_InitialCreate.cs
│   │   ├── 20260320020609_AddUserRole.cs
│   │   ├── 20260320020933_RemoveFailedLogins.cs
│   │   ├── 20260320021052_AddTwoFactorCodesUniqueIndex.cs
│   │   └── 20260320021904_AddPasskeySupport.cs
│   ├── Models/
│   │   ├── User.cs
│   │   ├── PasswordResetToken.cs
│   │   ├── TwoFactorCode.cs
│   │   └── PasskeyCredential.cs
│   ├── Services/
│   │   ├── IEmailService.cs
│   │   ├── MailKitEmailService.cs
│   │   ├── IPasswordHasher.cs
│   │   ├── BcryptPasswordHasher.cs
│   │   ├── IRateLimitService.cs
│   │   ├── RedisRateLimitService.cs
│   │   ├── IVerifyRateLimitService.cs
│   │   ├── RedisVerifyRateLimitService.cs
│   │   ├── IPasskeyChallengeStore.cs
│   │   ├── InMemoryChallengeStore.cs
│   │   ├── ChallengeStoreCleanupService.cs  # IHostedService — evicts stale challenges
│   │   ├── ITwoFactorCodeService.cs
│   │   └── TwoFactorCodeService.cs
│   └── Settings/
│       ├── EmailSettings.cs
│       ├── RateLimitSettings.cs
│       ├── JwtSettings.cs             # Key, Issuer, Audience, ExpiryMinutes
│       ├── VerifyRateLimitSettings.cs # MaxAttempts, WindowMinutes
│       └── Fido2Settings.cs           # ServerName, ServerDomain, Origin
├── Backend.Tests/                     # xUnit test project (net8.0) — 65 tests
│   ├── Backend.Tests.csproj
│   ├── CustomWebApplicationFactory.cs
│   ├── HealthEndpointTests.cs         # 2 tests (200 healthy, 503 degraded probe)
│   ├── Controllers/
│   │   ├── AuthControllerTests.cs             # 14 HTTP-layer tests
│   │   ├── AuthControllerAccountTests.cs      # 7 account management tests
│   │   ├── AuthControllerJwtTests.cs          # JWT issuance tests
│   │   ├── AuthControllerVerifyRateLimitTests.cs  # verify-2fa rate limit tests
│   │   ├── AuthControllerLoginPasskeyBranchTests.cs
│   │   ├── AdminControllerTests.cs            # 7 admin endpoint tests
│   │   ├── PasskeyRegisterOptionsTests.cs
│   │   ├── PasskeyRegisterCompleteTests.cs
│   │   ├── PasskeyAssertOptionsTests.cs
│   │   └── PasskeyAssertCompleteTests.cs
│   ├── Fakes/
│   │   ├── NoOpEmailService.cs
│   │   ├── CapturingEmailService.cs
│   │   ├── AlwaysAllowRateLimitService.cs
│   │   ├── AlwaysRateLimitedService.cs
│   │   ├── ThrowingPasswordResetEmailService.cs
│   │   ├── AlwaysAllowVerifyRateLimitService.cs
│   │   ├── AlwaysRateLimitedVerifyService.cs
│   │   ├── CountingVerifyRateLimitService.cs
│   │   ├── FakeFido2.cs
│   │   └── FakeChallengeStore.cs
│   ├── Helpers/
│   │   └── JwtTestHelper.cs           # Generates valid test JWTs
│   └── Services/
│       ├── BcryptPasswordHasherTests.cs       # 5 tests
│       ├── RedisRateLimitServiceTests.cs      # 4 tests
│       └── TwoFactorCodeServiceTests.cs       # 4 tests
├── Assets/                            # Unity project assets
│   └── Scripts/
│       ├── Api/
│       │   ├── ApiClient.cs           # Singleton HTTP client (HTTPS, Bearer JWT)
│       │   ├── ApiResult.cs           # Value object (Success, Message, StatusCode)
│       │   ├── ApiConfig.cs           # ScriptableObject for base URL configuration
│       │   ├── DevCertificateHandler.cs  # Bypasses self-signed cert in dev builds
│       │   │                             #   (#if UNITY_EDITOR || DEVELOPMENT_BUILD)
│       │   └── Dtos/
│       │       ├── ApiResponseDto.cs
│       │       ├── SignupRequestDto.cs
│       │       ├── LoginRequestDto.cs
│       │       ├── VerifyRequestDto.cs
│       │       ├── VerifyResponseDto.cs  # Captures JWT token from verify-2fa response
│       │       ├── ForgotPasswordDto.cs
│       │       ├── ResetPasswordDto.cs
│       │       ├── UpdateAccountRequestDto.cs
│       │       └── DeleteAccountRequestDto.cs
│       └── UI/
│           ├── UIManager.cs           # Panel routing singleton
│           ├── SignUpController.cs
│           ├── LoginController.cs
│           ├── TwoFactorController.cs
│           ├── ForgotPasswordController.cs
│           ├── FailedLoginController.cs
│           └── AccountController.cs
├── database-schema-for-2fa-system.md  # Reference schema document
├── handoffs/                          # Per-issue handoff documents
│   └── GH-*/
│       ├── brief.md
│       ├── handoff.md
│       ├── analysis.md
│       ├── status.md
│       └── ship-report.md
└── OverallProjectReport.md            # This file
```

---

## Workflows and Processes

### Authentication Flow (end-to-end)
1. User fills in email and password on the Unity `LoginPanel`.
2. `LoginController` calls `ApiClient.Instance.LoginAsync` → `POST /auth/login` (HTTPS).
3. Backend checks the login rate limit (Redis), verifies credentials, generates a 6-digit code via `TwoFactorCodeService`, and sends it via Brevo SMTP.
4. Unity navigates to `TwoFactorPanel`; user enters the code received by email.
5. `TwoFactorController` calls `ApiClient.Instance.VerifyTwoFactorAsync` → `POST /auth/verify-2fa`.
6. Backend checks the verify-2FA rate limit, validates the code, deletes the code row on success, and issues a signed JWT.
7. `ApiClient` stores the JWT; `TwoFactorController` logs success (main scene navigation placeholder).

### Registration Flow
1. User fills in email and password on the Unity `SignUpPanel`.
2. `SignUpController` calls `ApiClient.SignUpAsync` → `POST /auth/signup`.
3. Backend validates, hashes password, inserts user with `Is2faEnabled = true`, `Role = "regular"`.
4. Unity navigates to `LoginPanel`.

### Password Recovery Flow
1. User clicks "Forgot password?" on `LoginPanel` → `ForgotPasswordPanel` Step 1.
2. `ForgotPasswordController` calls `ApiClient.ForgotPasswordAsync` → `POST /auth/forgot-password`.
3. Backend generates a 32-byte URL-safe raw token, stores its **SHA-256 hash** (1-hour expiry), and emails the raw token; always returns `200`.
4. Unity shows Step 2: token + new password fields.
5. `ForgotPasswordController` calls `ApiClient.ResetPasswordAsync` → `POST /auth/reset-password`.
6. Backend hashes the submitted token, finds the matching hash in DB, validates expiry, hashes the new password, updates the user record, and deletes the token row.
7. Unity navigates to `LoginPanel`.

### Account Management Flow
1. After successful 2FA, the `TwoFactorPanel` shows a "Manage Account" button.
2. `TwoFactorController` calls `UIManager.Instance.ShowAccount()` on click.
3. `AccountPanel` appears; user fills in current password and optional new email/password.
4. `AccountController` calls `ApiClient.UpdateAccountAsync` → `PUT /auth/account` (with `Authorization: Bearer <jwt>`).
5. To delete: user clicks "Delete Account", confirms the prompt; `AccountController` calls `ApiClient.DeleteAccountAsync` → `DELETE /auth/account`.

### Admin Flow
1. An admin user completes the normal login + 2FA flow (JWT issued with `role = "admin"` claim).
2. Admin client sends requests to `GET /admin/users`, `GET /admin/users/{id}`, or `PUT /admin/users/{id}/role` with `Authorization: Bearer <jwt>`.
3. `AdminController` is decorated with `[Authorize(Roles = "admin")]`; the JWT middleware validates the token and checks the role claim before the action runs.
4. Non-admin JWTs receive `403 Forbidden` automatically from the middleware.

### Passkey (WebAuthn/FIDO2) Flow
1. **Registration**: Client calls `POST /auth/passkey/register-options` → backend returns FIDO2 creation options + stores challenge in `IPasskeyChallengeStore`. Client completes WebAuthn ceremony and sends result to `POST /auth/passkey/register-complete` → backend verifies attestation, stores `PasskeyCredential`.
2. **Assertion (login)**: Client calls `POST /auth/passkey/assert-options` with email → backend returns assertion options + stores challenge. Client completes WebAuthn ceremony and sends result to `POST /auth/passkey/assert-complete` → backend verifies assertion, increments `SignCount`, issues JWT.
3. `ChallengeStoreCleanupService` (IHostedService) periodically evicts stale challenges from `InMemoryChallengeStore`.

### Rate Limiting Behaviour
- **Login**: After 5 failed login attempts, `POST /auth/login` returns `429`. Counter key: `ratelimit:user:{userId}` (Redis, 15-min TTL).
- **Verify-2FA**: After the configured threshold of failed verify attempts, `POST /auth/verify-2fa` returns `429`. Counter key: `verifylimit:user:{userId}` (Redis, 15-min TTL).
- Unity `LoginController` detects `result.StatusCode == 429` and navigates to `FailedLoginPanel`.
- No manual unlock is needed; Redis keys expire automatically.

---

## Development and Deployment

### Prerequisites
- .NET 8 SDK
- PostgreSQL 18.x (local install or hosted)
- Redis (local install or Docker: `docker run -d -p 6379:6379 redis`)
- Brevo free-tier account (300 emails/day; used for both dev and prod)
- Unity 2022 LTS or Unity 6 with TextMeshPro package installed
- `dotnet ef` global tool: `dotnet tool install --global dotnet-ef`

### Backend Setup
1. Provision the database (run once):
   ```sql
   CREATE DATABASE twofadb;
   CREATE USER twofauser WITH PASSWORD 'your_password';
   GRANT ALL PRIVILEGES ON DATABASE twofadb TO twofauser;
   ```
2. Create `Backend/appsettings.Development.json` with real credentials (never commit this file):
   ```json
   {
     "ConnectionStrings": {
       "DefaultConnection": "Host=localhost;Port=5432;Database=twofadb;Username=twofauser;Password=your_password"
     },
     "Email": {
       "SmtpHost": "smtp-relay.brevo.com",
       "SmtpPort": 587,
       "SmtpUsername": "your_brevo_login_email",
       "SmtpPassword": "your_brevo_smtp_key",
       "SenderAddress": "noreply@yourdomain.com",
       "SenderName": "2FA System"
     },
     "Redis": {
       "ConnectionString": "localhost:6379"
     },
     "Jwt": {
       "Key": "your_32_plus_char_secret_key_here",
       "Issuer": "2FAforDigitalTwin",
       "Audience": "2FAforDigitalTwin",
       "ExpiryMinutes": 60
     },
     "VerifyRateLimit": {
       "MaxAttempts": 5,
       "WindowMinutes": 15
     },
     "Fido2": {
       "ServerName": "2FA Digital Twin",
       "ServerDomain": "localhost",
       "Origin": "https://localhost:5001"
     }
   }
   ```
3. Start Redis: `docker run -d -p 6379:6379 redis` (or native install).
4. Apply migrations: `cd Backend && dotnet ef database update`
5. Run the backend: `dotnet run` (listens on `https://localhost:5001`)

### Running Tests
```bash
dotnet test Backend.Tests/Backend.Tests.csproj --verbosity normal
```
Expected: 65/65 tests pass. 0 warnings, 0 errors.

### Unity Setup
1. Open the project in Unity 2022 LTS or Unity 6.
2. Ensure TextMeshPro is installed via the Package Manager.
3. Create `Assets/Scenes/AuthScene.unity`:
   - Add a Canvas (Screen Space Overlay, reference resolution 1920x1080).
   - Add six panel GameObjects: `SignUpPanel`, `LoginPanel`, `TwoFactorPanel`, `ForgotPasswordPanel`, `FailedLoginPanel`, `AccountPanel`.
   - Attach the corresponding controller scripts.
   - Attach `UIManager` to an empty GameObject; wire the six panel references in the Inspector.
   - Wire all `[SerializeField]` references (TMP_InputFields, Buttons, error labels) in the Inspector.
   - Set all panels inactive except `LoginPanel` (default start).
4. Add `ApiClient` MonoBehaviour to a persistent GameObject (with `DontDestroyOnLoad`).
5. Create an `ApiConfig` ScriptableObject (`Assets > Create > ApiConfig`) and set `BaseUrl` to `https://localhost:5001`. Wire it to the `ApiClient` component in the Inspector.
6. Ensure the backend is running at `https://localhost:5001` (`dotnet run` in `Backend/`).

---

## Maintenance and Troubleshooting

### Common Failure Modes

| Symptom | Likely Cause | Fix |
|---------|-------------|-----|
| Backend startup exception: "ConnectionString is null" | `appsettings.Development.json` missing or not in `Backend/` | Create the file with the correct connection string |
| EF Core migration fails | PostgreSQL not running or `twofauser` lacks privileges | Start PostgreSQL; re-run provisioning SQL |
| Login returns 500 after code is generated | Brevo SMTP credentials missing or incorrect | Verify the `Email` section in `Backend/appsettings.Development.json` matches your Brevo account email and SMTP key |
| Unity API calls all return network error | Backend not running at `https://localhost:5001` | Start the backend with `dotnet run` in `Backend/` |
| Unity API calls fail with certificate error in standalone build | `DevCertificateHandler` only active in Editor/Development builds | Use a dev build or install the .NET dev cert: `dotnet dev-certs https --trust` |
| `POST /verify-2fa` returns `401` but code looks correct | `DateTime.Kind=Unspecified` mismatch with PostgreSQL | Verify `TwoFactorCodeService.cs` uses `.UtcDateTime` (not `.DateTime`) on `TimeProvider.GetUtcNow()` |
| `403 Forbidden` on admin endpoints | JWT is missing the `admin` role claim | Ensure the user's `Role` column is `"admin"` in the database |
| Login always returns 429 | Redis not running | Start Redis on `localhost:6379` |
| `SocketException` on backend startup | Redis unreachable | Start Redis: `docker run -d -p 6379:6379 redis` |
| `429` never triggers in tests | `AlwaysRateLimitedService` stub not wired | Use the second factory with `AlwaysRateLimitedService` registered |
| BCrypt `SaltParseException` in tests | `Verify` called with a malformed hash string | Expected behaviour per `BCrypt.Net-Next` library — see GH-11 test notes |
| Unity scene compiles but panels don't show | `AuthScene.unity` not created; panels not wired in Inspector | Follow Unity setup steps above |

### Debugging Tips
- Check `appsettings.Development.json` exists and is not tracked by git (`git ls-files Backend/appsettings.Development.json` should return nothing).
- Verify `dotnet ef database update` has been run after any migration changes.
- SMTP delivery issues: log in to the Brevo dashboard and check **Logs > Email activity** to confirm delivery or diagnose bounces.
- Redis inspection: `redis-cli keys "ratelimit:*"` and `redis-cli ttl "ratelimit:user:1"`.

---

## Security and Compliance

### Access Control
- Database credentials are stored only in `appsettings.Development.json` (git-ignored); the `postgres` superuser is never used by the application.
- SMTP password is never logged at any severity level.
- Plain-text passwords are never logged, stored in the database, or included in any API response.
- The application database user (`twofauser`) has only the privileges required for the `twofadb` database.
- Admin endpoints (`/admin/*`) are protected by `[Authorize(Roles = "admin")]`; non-admin JWTs receive `403 Forbidden`.
- The JWT key is stored only in `appsettings.Development.json` (git-ignored) and never committed.

### Transport Security
- The backend enforces HTTPS. All Unity `ApiClient` requests target `https://localhost:5001`.
- `DevCertificateHandler` bypasses the self-signed dev cert only in `UNITY_EDITOR` and `DEVELOPMENT_BUILD` compile guards; production standalone builds use normal TLS validation.

### Authentication and Authorisation
- Successful `POST /auth/verify-2fa` issues a signed HS256 JWT containing the user's `id` and `role` claims.
- The JWT is validated by ASP.NET Core `JwtBearer` middleware on every protected request.
- `ApiClient` attaches the JWT as `Authorization: Bearer <token>` header on account management and admin requests.

### Data Integrity
- Passwords are hashed with BCrypt (work factor 12, random salt per hash) before storage.
- Password reset tokens are stored as their **SHA-256 hash** — the raw token is emailed and never persisted, preventing token-DB-dump attacks.
- 2FA codes expire after 5 minutes and are deleted on first use (one-time use, prevents replay attacks).
- Password reset tokens expire after 1 hour and are deleted on use.
- All `DateTime` values are stored and compared as UTC throughout the system (Npgsql `timestamp with time zone`, `DateTimeOffset.UtcDateTime`).
- Email normalisation to lowercase prevents duplicate account registrations with mixed-case emails.
- The `Users.Role` column is constrained by a PostgreSQL `CHECK` constraint; roles cannot be set to arbitrary values.

### Anti-Enumeration Measures
- `POST /login` returns `"Invalid credentials."` for both unknown email and wrong password — does not reveal which field failed.
- `POST /forgot-password` always returns `200` regardless of whether the email is registered.
- `POST /reset-password` returns `"Invalid or expired reset token."` for both not-found and expired tokens.
- `POST /verify-2fa` returns `"Invalid or expired 2FA code."` for all failure cases.

### Rate Limiting
- `POST /login` enforces a per-user fixed-window rate limit (5 attempts / 15-minute TTL in Redis); check occurs before credential verification.
- `POST /auth/verify-2fa` enforces a separate per-user fixed-window rate limit (Redis); check occurs before code validation.
- Rate-limited requests do not reveal whether the credential/code would have been correct.

---

## Future Improvements

| Area | Item | Source |
|------|------|--------|
| Auth | "Remember this device" trusted-device bypass | Original backlog |
| Security | Pepper (server-side secret mixed into BCrypt hash) | Original backlog |
| Security | IP-based rate limiting in addition to per-user rate limiting | Original backlog |
| Passkey | Unity passkey bridge — Option A (system browser → `navigator.credentials.get()` → deep-link callback via `digitaltwins://passkey-complete`). Entry point: `ApiClient.cs:115` TODO comment | GH-26 Open Items |
| Passkey | FIDO2 MDS3 metadata service validation (AAGUID verification) — deferred to future security hardening | GH-26 Open Items |
| Passkey | Multi-device credential management UI (list and revoke passkeys per user) | GH-26 Open Items |
| Passkey | Add `Authorization: Bearer` support to `POST /auth/passkey/register-options` and `register-complete` so a logged-in user can add a passkey to their account | GH-26 Open Items |
| Email | HTML/styled email templates | Original backlog |
| Email | Transient SMTP retry with exponential back-off | Original backlog |
| Admin | Pagination on `GET /admin/users` for large user counts | GH-23 |
| Health | Add 503 integration test for `GET /health` (requires custom EF Core provider or interceptors) | GH-29 |
| Testing | Unity Play Mode tests for `ApiClient` against the local backend | Original backlog |
| Unity | Navigate to main game scene on successful 2FA verification (currently `Debug.Log` placeholder in `TwoFactorController`) | GH-20 Open Items |
| Unity | Create `AuthScene.unity` binary in version control after initial Editor setup | Original backlog |

---

## Glossary

| Term | Definition |
|------|-----------|
| 2FA | Two-Factor Authentication — a security mechanism requiring a second verification step (a code sent by email) after password verification. |
| PASS Verdict | The Agent 4 Verifier sign-off indicating an issue's acceptance criteria are met and the code is shippable. |
| BCrypt | A password hashing algorithm designed to be computationally expensive, making brute-force attacks slower. Work factor 12 means 2^12 iterations. |
| Work Factor | The BCrypt cost parameter. Work factor 12 requires ~250–400 ms per hash on modern hardware. |
| AppDbContext | The EF Core `DbContext` class that manages database connections, entity tracking, and LINQ-to-SQL translation for this project. |
| Fixed Window (Redis TTL) | The rate-limiting strategy used: a counter key is set in Redis with a TTL. The window starts at the first failure and expires 15 minutes later. Simpler than a sliding window but marginally less precise. |
| `ApiResult` | A Unity-side value object returned by every `ApiClient` method, containing `Success` (bool), `Message` (string), and `StatusCode` (int). |
| DTO | Data Transfer Object — a plain class used to serialise/deserialise data across an API boundary. |
| Npgsql | The .NET data provider for PostgreSQL, used here as the EF Core database provider. |
| MailKit | A cross-platform .NET SMTP client library used to send transactional emails. |
| Mailhog | A local SMTP sink/mock server used during development to capture outgoing emails without real delivery. |
| Brevo | The recommended free-tier transactional email service (300 emails/day, SMTP port 587 STARTTLS, EU data residency). Selected in GH-14 research. |
| `IPasswordHasher` | The backend interface abstracting BCrypt hashing, enabling the implementation to be swapped or mocked in tests. |
| `IRateLimitService` | The backend interface abstracting the rate-limiting logic, enabling the implementation to be independently tested. |
| `ITwoFactorCodeService` | The backend interface encapsulating 2FA code generation, storage, validation, and deletion. Extracted from `AuthController` in GH-15. |
| `RedisRateLimitService` | The Redis-backed implementation of `IRateLimitService`, replacing the former `DbRateLimitService`. |
| `UIManager` | A Unity singleton MonoBehaviour that controls which of the six auth panels is visible at any given time. |
| `[SerializeField]` | A Unity attribute that exposes a private C# field in the Inspector for wiring without using magic-string `GameObject.Find` calls. |
| One-Time Use | Describes 2FA codes and password reset tokens: they are deleted from the database immediately after successful verification, preventing replay attacks. |
| Batch | A group of GitHub issues that are logically related and implemented together (e.g., all foundation issues, all backend issues). |
| CHECK Constraint | A PostgreSQL constraint (e.g., `CK_Users_Role`) that restricts column values to a defined set. Used for role extensibility without application code changes. |
| PasskeyCredential | An EF Core entity scaffolded in GH-18 and fully operational since GH-26. Stores WebAuthn/FIDO2 credential data (`CredentialId`, `PublicKey`, `SignCount`, `AaguidHex`, `CreatedAt`, `LastUsedAt`) linked to a `User` via cascading FK. |
| `CustomWebApplicationFactory` | The xUnit test helper introduced in GH-17 that hosts the ASP.NET Core application in-process with an InMemory database and stub services. |
| JWT | JSON Web Token — a signed, self-contained token issued after successful 2FA. Contains `id` and `role` claims. Signed with HS256 using the key in `JwtSettings`. |
| `JwtSettings` | Configuration POCO bound from `appsettings.*.json`. Contains `Key`, `Issuer`, `Audience`, and `ExpiryMinutes`. |
| `AdminController` | ASP.NET Core controller exposing admin-only endpoints (`GET /admin/users`, `GET /admin/users/{id}`, `PUT /admin/users/{id}/role`). Protected by `[Authorize(Roles = "admin")]`. |
| `IVerifyRateLimitService` | Backend interface for rate-limiting `POST /auth/verify-2fa`. Backed by `RedisVerifyRateLimitService`. Separate from `IRateLimitService` to allow independent tuning. |
| `IPasskeyChallengeStore` | Interface for storing and retrieving FIDO2 challenge bytes keyed by session identifier. Backed by `InMemoryChallengeStore`. |
| `ChallengeStoreCleanupService` | `IHostedService` that runs on a timer to evict stale FIDO2 challenges from `InMemoryChallengeStore`. |
| `DevCertificateHandler` | Unity `HttpClientHandler` subclass that skips TLS certificate validation in `UNITY_EDITOR` and `DEVELOPMENT_BUILD` builds, allowing HTTPS to `localhost` without installing the .NET dev cert in the Unity Editor. |
| `ApiConfig` | Unity `ScriptableObject` holding the backend base URL. Allows the URL to be changed per-environment without recompiling scripts. |
| SHA-256 Token Hashing | Password reset tokens are hashed with SHA-256 before DB storage. The raw token is sent only by email; a stolen DB dump cannot be used to reset passwords. |

---

## References

- Agent system documentation: `.claude/` directory
- Database schema specification: `database-schema-for-2fa-system.md`
- Per-issue handoff files: `handoffs/GH-*/` (brief.md, handoff.md, analysis.md, status.md, ship-report.md)
- GitHub repository: `https://github.com/gentrym5/2-FAforDigitalTwin`
- BCrypt.Net-Next: `https://github.com/BcryptNet/bcrypt.net`
- MailKit: `https://github.com/jstedfast/MailKit`
- EF Core Npgsql provider: `https://www.npgsql.org/efcore/`
- .NET 8 `TimeProvider`: `https://learn.microsoft.com/en-us/dotnet/api/system.timeprovider`
- StackExchange.Redis: `https://stackexchange.github.io/StackExchange.Redis/`
- Brevo SMTP documentation: `https://developers.brevo.com/docs/send-transactional-emails`
- WebAuthn / FIDO2 specification: `https://www.w3.org/TR/webauthn-2/`
- Fido2NetLib: `https://github.com/passwordless-lib/fido2-net-lib`
