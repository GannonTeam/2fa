# Project Context

> Updated: 2026-03-21
> Source: OverallProjectReport.md (all 27 shipped tickets, Batches 1–11)

---

## 1. Project Identity

**Name:** 2-FAforDigitalTwin
**Purpose:** A two-factor authentication (2FA) system for a Digital Twin application. Users authenticate through a Unity game-engine frontend that communicates with an ASP.NET Core 8 backend. The backend manages user accounts, email-based 6-digit 2FA codes, password recovery, JWT session tokens, Redis-backed rate limiting, role-based admin endpoints, and WebAuthn/FIDO2 passkey support.
**Repository:** Single Git repository, main branch.

---

## 2. Technology Stack

| Layer | Technology | Version |
|-------|-----------|---------|
| Backend runtime | ASP.NET Core / .NET 8 | net8.0 |
| ORM | Entity Framework Core + Npgsql | 8.x / 8.0.25 |
| Database | PostgreSQL | 15+ (local) |
| Cache / Rate Limit | Redis (StackExchange.Redis) | 2.12.4 |
| Password hashing | BCrypt.Net-Next | 4.x |
| Email | MailKit / MimeKit | 4.x |
| JWT | Microsoft.AspNetCore.Authentication.JwtBearer | 8.* |
| Passkey / WebAuthn | Fido2NetLib (split: Fido2 + Fido2.Models) | 3.* |
| Frontend runtime | Unity (MonoBehaviour / coroutines) | unspecified |
| HTTP client (Unity) | UnityWebRequest | built-in |
| JSON (Unity) | JsonUtility | built-in |
| Test framework | xUnit 2.5.3 + Moq 4.20.72 | — |
| Integration test host | Microsoft.AspNetCore.Mvc.Testing | 8.0.25 |
| Test DB provider | EF Core InMemory | 8.0.25 |

---

## 3. Repository Structure

```
2-FAforDigitalTwin/
├── Backend/                        # ASP.NET Core 8 Web API
│   ├── Backend.csproj
│   ├── Program.cs                  # DI wiring, middleware pipeline, auto-migration gate
│   ├── appsettings.json            # Placeholder config (no secrets)
│   ├── appsettings.Development.json  # Real config (git-ignored)
│   ├── Controllers/
│   │   ├── AuthController.cs       # 9 auth endpoints + 4 passkey endpoints
│   │   └── AdminController.cs      # 2 admin endpoints ([Authorize(Roles="admin")])
│   ├── DTOs/                       # Request/response body shapes
│   │   ├── SignupRequest.cs
│   │   ├── LoginRequest.cs
│   │   ├── VerifyTwoFactorRequest.cs
│   │   ├── ForgotPasswordRequest.cs
│   │   ├── ResetPasswordRequest.cs
│   │   ├── UpdateAccountRequest.cs
│   │   ├── DeleteAccountRequest.cs
│   │   ├── AdminUserDto.cs         # Safe user projection (no password hash)
│   │   ├── UpdateUserRoleRequest.cs
│   │   ├── PasskeyRegisterOptionsRequest.cs
│   │   ├── PasskeyRegisterCompleteRequest.cs
│   │   ├── PasskeyAssertOptionsRequest.cs
│   │   └── PasskeyAssertCompleteRequest.cs
│   ├── Models/                     # EF Core entities
│   │   ├── User.cs
│   │   ├── PasswordResetToken.cs
│   │   ├── TwoFactorCode.cs
│   │   └── PasskeyCredential.cs    # Active — used by passkey endpoints
│   ├── Data/
│   │   └── AppDbContext.cs         # DbContext + Fluent API config
│   ├── Services/
│   │   ├── IPasswordHasher.cs / BcryptPasswordHasher.cs
│   │   ├── IEmailService.cs / MailKitEmailService.cs
│   │   ├── IRateLimitService.cs / RedisRateLimitService.cs       # login endpoint rate limit
│   │   ├── IVerifyRateLimitService.cs / RedisVerifyRateLimitService.cs  # verify-2fa rate limit
│   │   ├── ITwoFactorCodeService.cs / TwoFactorCodeService.cs
│   │   ├── IPasskeyChallengeStore.cs / InMemoryChallengeStore.cs  # nonce store, TTL-enforced
│   │   └── ChallengeStoreCleanupService.cs                        # IHostedService, sweeps every 5 min
│   ├── Settings/
│   │   ├── EmailSettings.cs
│   │   ├── RateLimitSettings.cs
│   │   ├── JwtSettings.cs          # Key, Issuer, Audience, ExpiryMinutes
│   │   ├── VerifyRateLimitSettings.cs  # MaxFailedAttempts=10, WindowMinutes=10
│   │   └── Fido2Settings.cs        # ServerDomain, ServerName, Origins, TimestampDriftTolerance
│   └── Migrations/                 # EF Core migration history
│       ├── 20260319204823_InitialCreate
│       ├── 20260320020609_AddUserRole
│       ├── 20260320020933_RemoveFailedLogins
│       ├── 20260320021052_AddTwoFactorCodesUniqueIndex
│       └── 20260320021904_AddPasskeySupport
│
├── Backend.Tests/                  # xUnit test project
│   ├── Backend.Tests.csproj
│   ├── CustomWebApplicationFactory.cs
│   ├── Helpers/
│   │   └── JwtTestHelper.cs        # TestKey constant + GenerateTestToken(...)
│   ├── Controllers/
│   │   ├── AuthControllerTests.cs              # 14 integration tests
│   │   ├── AuthControllerAccountTests.cs       # 7 account management tests (JWT-bearer)
│   │   ├── AuthControllerJwtTests.cs           # 5 JWT issuance + 401/200 tests
│   │   ├── AuthControllerVerifyRateLimitTests.cs  # 4 verify-2fa rate limit tests
│   │   ├── AuthControllerLoginPasskeyBranchTests.cs  # 2 passkey login-branch tests
│   │   ├── AdminControllerTests.cs             # 7 role-based admin endpoint tests
│   │   ├── PasskeyRegisterOptionsTests.cs      # 2 tests
│   │   ├── PasskeyRegisterCompleteTests.cs     # 3 tests
│   │   ├── PasskeyAssertOptionsTests.cs        # 3 tests
│   │   ├── PasskeyAssertCompleteTests.cs       # 4 tests
│   │   └── HealthEndpointTests.cs              # 1 test
│   ├── Fakes/
│   │   ├── NoOpEmailService.cs
│   │   ├── CapturingEmailService.cs            # Captures LastPasswordResetToken
│   │   ├── AlwaysAllowRateLimitService.cs
│   │   ├── AlwaysRateLimitedService.cs
│   │   ├── ThrowingPasswordResetEmailService.cs
│   │   ├── AlwaysAllowVerifyRateLimitService.cs
│   │   ├── AlwaysRateLimitedVerifyService.cs
│   │   ├── CountingVerifyRateLimitService.cs
│   │   ├── FakeFido2.cs                        # Returns fixed credential ID {1,2,3,4}
│   │   └── FakeChallengeStore.cs
│   └── Services/
│       ├── BcryptPasswordHasherTests.cs        # 5 unit tests
│       ├── RedisRateLimitServiceTests.cs       # 4 unit tests (Moq-mocked Redis)
│       └── TwoFactorCodeServiceTests.cs        # 4 unit tests
│
├── Assets/                         # Unity project scripts
│   └── Scripts/
│       ├── Api/
│       │   ├── ApiClient.cs            # Singleton MonoBehaviour HTTP client; stores JWT; injects Bearer header
│       │   ├── ApiResult.cs            # Value object: Success, Message, StatusCode, Token
│       │   ├── DevCertificateHandler.cs  # Dev-only cert bypass (#if UNITY_EDITOR || DEVELOPMENT_BUILD)
│       │   ├── ApiConfig.cs            # ScriptableObject — backendBaseUrl Inspector field
│       │   └── Dtos/                   # Serializable Unity DTOs
│       │       └── VerifyResponseDto.cs  # { string token } — used to extract JWT from verify-2fa response
│       └── UI/
│           ├── UIManager.cs            # Singleton panel router (6 panels)
│           ├── SignUpController.cs
│           ├── LoginController.cs
│           ├── TwoFactorController.cs  # Calls ApiClient.SetAuthToken(result.Token) on success
│           ├── ForgotPasswordController.cs
│           ├── FailedLoginController.cs
│           └── AccountController.cs   # Uses JWT bearer; no email in request body
│
├── scripts/
│   └── close_issues.py             # Bulk-closes GitHub issues from PASS ship-reports
├── README.md                       # Full local-development setup guide (9 sections)
├── OverallProjectReport.md         # Cumulative PASS record for all shipped tickets
└── project-context.md              # This file
```

---

## 4. Database Schema (Current State — Post All Migrations)

### Tables

**Users**
| Column | Type | Notes |
|--------|------|-------|
| id | SERIAL PK | |
| email | VARCHAR(255) UNIQUE | lowercase-normalised on write |
| password_hash | VARCHAR(255) | BCrypt work factor 12 |
| is_2fa_enabled | BOOLEAN DEFAULT false | always set to true on signup |
| created_at | TIMESTAMPTZ DEFAULT NOW() | |
| role | VARCHAR(50) DEFAULT 'regular' | CHECK IN ('admin','regular') |
| is_passkey_enabled | BOOLEAN DEFAULT false | set true when passkey credential registered |

**PasswordResetTokens**
| Column | Type | Notes |
|--------|------|-------|
| id | SERIAL PK | |
| user_id | INT FK -> Users(id) CASCADE | |
| token | VARCHAR(255) UNIQUE | SHA-256 hex digest of the plain-text token emailed to user |
| expires_at | TIMESTAMPTZ | 1 hour from generation |

**TwoFactorCodes**
| Column | Type | Notes |
|--------|------|-------|
| id | SERIAL PK | |
| user_id | INT FK -> Users(id) CASCADE | |
| code | VARCHAR(6) | zero-padded 6-digit random |
| expires_at | TIMESTAMPTZ | 5 minutes from generation |
| IX_TwoFactorCodes_UserId_Code | UNIQUE composite index | |

**PasskeyCredentials** (active — full WebAuthn/FIDO2 registration and assertion)
| Column | Type | Notes |
|--------|------|-------|
| id | SERIAL PK | |
| user_id | INT FK -> Users(id) CASCADE | |
| credential_id | BYTEA UNIQUE | WebAuthn raw bytes |
| public_key | BYTEA | COSE-encoded |
| sign_count | BIGINT | replay counter |
| aaguid_hex | VARCHAR nullable | |
| created_at | TIMESTAMPTZ | |
| last_used_at | TIMESTAMPTZ nullable | |

The `FailedLogins` table was created in `InitialCreate` and dropped by `RemoveFailedLogins`. Rate limiting is fully Redis-backed.

---

## 5. Backend API Surface

Development base URL: `https://localhost:7023`.

### Auth Endpoints (`/auth/`)

| Method | Path | Auth | Description | Success | Key Errors |
|--------|------|------|-------------|---------|-----------|
| POST | /auth/signup | None | Register new user | 201 | 400, 409 |
| POST | /auth/login | None | Verify credentials, send 2FA code | 200 | 400, 401, 429, 500 |
| POST | /auth/verify-2fa | None | Validate 6-digit code; returns `{ token }` JWT | 200 | 400, 401, 429 |
| POST | /auth/forgot-password | None | Generate/email password reset token | 200 (always) | 400 |
| POST | /auth/reset-password | None | Reset password with token | 200 | 400 |
| PUT | /auth/account | Bearer JWT | Update email or password | 200 | 400, 401 |
| DELETE | /auth/account | Bearer JWT | Permanently delete account | 200 | 401 |

### Passkey Endpoints (`/auth/passkey/`)

| Method | Path | Auth | Description | Success | Key Errors |
|--------|------|------|-------------|---------|-----------|
| POST | /auth/passkey/register-options | None | Generate registration challenge | 200 | 400, 404 |
| POST | /auth/passkey/register-complete | None | Complete credential registration | 200 | 400, 404 |
| POST | /auth/passkey/assert-options | None | Generate assertion challenge | 200 | 400, 404 |
| POST | /auth/passkey/assert-complete | None | Verify assertion; returns JWT | 200 | 400, 404 |

### Admin Endpoints (`/admin/`) — `[Authorize(Roles = "admin")]`

| Method | Path | Auth | Description | Success | Key Errors |
|--------|------|------|-------------|---------|-----------|
| GET | /admin/users | Bearer JWT (admin) | List all users (no password hash) | 200 | 401, 403 |
| POST | /admin/users/{id}/role | Bearer JWT (admin) | Update a user's role | 200 | 400, 401, 403, 404 |

### Health

| Method | Path | Auth | Description |
|--------|------|------|-------------|
| GET | /health | None | Returns `{ status, db }` — 200 or 503 |

**Security behaviours in effect:**
- User enumeration prevented: identical error messages for not-found vs wrong credentials.
- Rate limiting on `/auth/login`: 5 failed attempts in 15-min window → 429. Redis key: `ratelimit:user:{userId}`.
- Rate limiting on `/auth/verify-2fa`: 10 failed attempts in 10-min window → 429. Redis key: `verifylimit:user:{userId}`. Counter resets on success.
- 2FA codes are one-time-use; deleted atomically on successful verify.
- Password reset tokens stored as SHA-256 hex digests (plain text never persisted).
- Forgot-password always returns 200; SMTP exceptions swallowed (Warning logged).
- HTTPS redirection active (`app.UseHttpsRedirection()`).
- Passkey-enabled users on `/auth/login` receive `400 BadRequest` with redirect-to-passkey-flow message.
- JWT: HS256, configurable expiry (default 60 min). Issued on successful verify-2fa or passkey assert-complete.
- Challenge store replay protection: nonce-keyed, TTL-enforced, background-swept every 5 minutes.

---

## 6. Service Dependency Graph

```
AuthController
  ├── AppDbContext (EF Core / Npgsql -> PostgreSQL)
  ├── IPasswordHasher -> BcryptPasswordHasher (singleton, work factor 12)
  ├── IEmailService -> MailKitEmailService (scoped, SMTP / MailKit / Brevo)
  ├── IRateLimitService -> RedisRateLimitService (scoped, StackExchange.Redis)
  ├── IVerifyRateLimitService -> RedisVerifyRateLimitService (scoped)
  ├── ITwoFactorCodeService -> TwoFactorCodeService (scoped, AppDbContext + TimeProvider)
  ├── IFido2 (singleton, Fido2NetLib)
  ├── IPasskeyChallengeStore -> InMemoryChallengeStore (singleton)
  ├── IOptions<JwtSettings>
  └── ILogger<AuthController>

AdminController
  ├── AppDbContext
  └── ILogger<AdminController>

ChallengeStoreCleanupService (IHostedService)
  └── IPasskeyChallengeStore -> InMemoryChallengeStore.EvictExpired() (every 5 min)
```

**Program.cs DI registration order:**
1. `AppDbContext` — scoped (Npgsql)
2. `IEmailService` — scoped (`MailKitEmailService`)
3. `IPasswordHasher` — singleton (`BcryptPasswordHasher`)
4. `IConnectionMultiplexer` — singleton (Redis)
5. `IRateLimitService` — scoped (`RedisRateLimitService`)
6. `TimeProvider` — singleton (`TimeProvider.System`)
7. `ITwoFactorCodeService` — scoped (`TwoFactorCodeService`)
8. `IVerifyRateLimitService` — scoped (`RedisVerifyRateLimitService`)
9. `JwtSettings` — `Configure<JwtSettings>` + `AddAuthentication().AddJwtBearer()`
10. `IFido2` — singleton (reads `Fido2Settings`)
11. `IPasskeyChallengeStore` — singleton (`InMemoryChallengeStore`)
12. `ChallengeStoreCleanupService` — `AddHostedService`
13. Authentication + Authorization middleware: `UseAuthentication()`, `UseAuthorization()`
14. Auto-migration block (config-gated, `AutoMigrate: false` by default)

---

## 7. Unity Frontend Architecture

**Panel navigation flow (single-scene, toggled GameObjects):**
```
SignUpPanel ----> LoginPanel ----> TwoFactorPanel ----> [Debug.Log placeholder]
                     |                  |              (stores JWT via ApiClient.SetAuthToken)
                     |                  +----> AccountPanel (uses Bearer JWT)
                     |
                     +----> ForgotPasswordPanel (Step1: email -> Step2: token+new password)
                     |
                     +-- 429 response --> FailedLoginPanel --> LoginPanel
```

**Key design decisions:**
- `UIManager` singleton (`DontDestroyOnLoad`) owns all panel `GameObject` references.
- `UIManager.LastLoggedInEmail` carries email from `LoginController` to `TwoFactorController`.
- `ApiClient` singleton (`DontDestroyOnLoad`) wraps `UnityWebRequest` coroutines — never blocks the Unity main thread.
- `ApiClient._authToken` stores the JWT after successful verify-2fa. `SetAuthToken(string)` is called by `TwoFactorController`. All subsequent requests inject `Authorization: Bearer <token>`.
- `AccountController` no longer sends email in the request body — identity is derived from the JWT on the backend.
- `DevCertificateHandler` accepts the ASP.NET Core self-signed dev cert; compiled only for `UNITY_EDITOR` and `DEVELOPMENT_BUILD`, never present in release builds.
- `ApiClient` uses `apiConfig.backendBaseUrl` from a `ScriptableObject` (`ApiConfig.asset`). Must be set to `https://localhost:7023` in the Inspector.
- `AuthScene.unity` is not committed — must be created manually in the Unity Editor.
- On successful 2FA verification, `TwoFactorController` uses `Debug.Log` as a placeholder for main scene navigation.
- Unity passkey bridge is deferred (Option C decision — no production-grade WebAuthn plugin for Unity standalone Windows builds as of 2026). TODO comment at `ApiClient.cs:115`.

---

## 8. Test Infrastructure

**Total count: ~65 tests passing** (confirmed by GH-25 ship-report; GH-29 adds 1 more health test)

| File | Count | Type |
|------|-------|------|
| `AuthControllerTests.cs` | 14 | HTTP integration |
| `AuthControllerAccountTests.cs` | 7 | HTTP integration (JWT-bearer) |
| `AuthControllerJwtTests.cs` | 5 | HTTP integration (JWT issuance + 401/200) |
| `AuthControllerVerifyRateLimitTests.cs` | 4 | HTTP integration (verify-2fa rate limit) |
| `AuthControllerLoginPasskeyBranchTests.cs` | 2 | HTTP integration (passkey login branch) |
| `AdminControllerTests.cs` | 7 | HTTP integration (role-based) |
| `PasskeyRegisterOptionsTests.cs` | 2 | HTTP integration |
| `PasskeyRegisterCompleteTests.cs` | 3 | HTTP integration |
| `PasskeyAssertOptionsTests.cs` | 3 | HTTP integration |
| `PasskeyAssertCompleteTests.cs` | 4 | HTTP integration |
| `HealthEndpointTests.cs` | 1 | HTTP integration |
| `BcryptPasswordHasherTests.cs` | 5 | Unit |
| `RedisRateLimitServiceTests.cs` | 4 | Unit (Moq-mocked IDatabase) |
| `TwoFactorCodeServiceTests.cs` | 4 | Unit (injected TimeProvider) |

**Isolation strategy:**
- `CustomWebApplicationFactory` replaces PostgreSQL with EF Core InMemory (unique `Guid`-named DB per factory instance). Sets `AutoMigrate=false` to prevent migration on InMemory provider.
- Redis `IConnectionMultiplexer` replaced with Moq mock.
- `IEmailService` defaults to `NoOpEmailService`; `CapturingEmailService` used for reset-token tests; `ThrowingPasswordResetEmailService` for SMTP-failure tests.
- `IRateLimitService` defaults to `AlwaysAllowRateLimitService`; `AlwaysRateLimitedService` for 429 tests.
- `IVerifyRateLimitService` defaults to `AlwaysAllowVerifyRateLimitService`; `AlwaysRateLimitedVerifyService` / `CountingVerifyRateLimitService` for specific tests.
- `IFido2` defaults to `FakeFido2` (returns fixed credential ID `{1,2,3,4}`).
- `IPasskeyChallengeStore` defaults to `FakeChallengeStore` (plain Dictionary, no-op EvictExpired).
- JWT key injected via `UseSetting("Jwt:Key", JwtTestHelper.TestKey)` in all factory instances.
- `JwtTestHelper.GenerateTestToken(...)` used across account and JWT test classes.

---

## 9. Configuration

**`appsettings.json` (committed — placeholder values only):**
```json
{
  "ConnectionStrings": { "DefaultConnection": "" },
  "AutoMigrate": false,
  "Email": { "SmtpHost": "smtp.example.com", "SmtpPort": 587, "SenderAddress": "", "SenderName": "", "SmtpUsername": "", "SmtpPassword": "" },
  "RateLimit": { "MaxFailedAttempts": 5, "WindowMinutes": 15 },
  "VerifyRateLimit": { "MaxFailedAttempts": 10, "WindowMinutes": 10 },
  "Redis": { "ConnectionString": "localhost:6379" },
  "Jwt": { "Key": "", "Issuer": "", "Audience": "", "ExpiryMinutes": 60 },
  "Fido2": { "ServerDomain": "", "ServerName": "", "Origins": [], "TimestampDriftTolerance": 300000, "_OriginsNote": "Override Origins in appsettings.Development.json" }
}
```

**`appsettings.Development.json` (git-ignored — required values):**
- `ConnectionStrings:DefaultConnection` — PostgreSQL connection string
- `Redis:ConnectionString` — `localhost:6379`
- `Email` — Brevo credentials: `SmtpHost=smtp-relay.brevo.com`, `SmtpPort=587`, `SmtpUsername=<brevo-account-email>`, `SmtpPassword=<brevo-smtp-key>`, `SenderAddress=<verified-sender>`
- `Jwt:Key` — at least 32 characters (backend throws `IDX10703` on startup if missing/empty)
- `Fido2:Origins` — override with actual origin(s), e.g. `["https://localhost:7023"]`

---

## 10. Shipped Ticket History

| Ticket | Title | Batch | Status |
|--------|-------|-------|--------|
| GH-2 | Install PostgreSQL and Create a Database | 1 — Foundation | PASS |
| GH-3 | Model Database Tables with Entity Framework Core | 1 — Foundation | PASS |
| GH-4 | Create /signup Backend API Endpoint | 2 — Backend | PASS |
| GH-5 | Create /login Backend API Endpoint (Trigger 2FA) | 2 — Backend | PASS |
| GH-6 | Create /verify-2fa Backend API Endpoint | 2 — Backend | PASS |
| GH-7 | Create Password Management API Endpoints | 2 — Backend | PASS |
| GH-8 | Implement Email Service with MailKit | 2 — Backend | PASS |
| GH-9 | Build Unity Frontend UI Pages | 3 — Frontend | PASS (scene wiring deferred) |
| GH-10 | Integrate UnityWebRequest for Backend API Calls | 3 — Frontend | PASS |
| GH-11 | Implement Password Hashing with BCrypt | 4 — Security | PASS |
| GH-12 | Implement Backend Rate Limiting | 4 — Security | PASS |
| GH-13 | Add User Roles to Database | 4 — Research And Role Schema | PASS |
| GH-14 | Research Free Email Service | 4 — Research And Role Schema | PASS |
| GH-15 | 2FA Code Generation Service Extraction | 5 — Service Layer Refactoring | PASS |
| GH-16 | Redis Rate Limiting | 5 — Service Layer Refactoring | PASS |
| GH-17 | Write Integration Tests for AuthController | 6 — Test Infrastructure And Passkey Scaffold | PASS |
| GH-18 | Passkey Integration Scaffolding | 6 — Test Infrastructure And Passkey Scaffold | PASS |
| GH-19 | Implement Account Deletion and Updates | 7 — Account Management Feature | PASS |
| GH-26 | Implement Full Passkey (WebAuthn/FIDO2) Registration and Assertion | 8 — Passkey WebAuthn | PASS |
| GH-20 | Issue JWT Session Token on Successful 2FA Verification | 9 — JWT Foundation | PASS |
| GH-21 | Brute-Force Protection on /verify-2fa | 10 — Auth Extensions | PASS |
| GH-23 | Role-Based Authorization on Admin Endpoints | 10 — Auth Extensions | PASS |
| GH-22 | Hash Password Reset Tokens at Rest | 11 — Independent Improvements | PASS |
| GH-24 | Enforce HTTPS and Handle Certificates in UnityWebRequest | 11 — Independent Improvements | PASS |
| GH-25 | Switch to Brevo for Development SMTP | 11 — Independent Improvements | PASS |
| GH-27 | Local Setup README | 11 — Independent Improvements | PASS |
| GH-29 | EF Core Migration Strategy at Startup | 11 — Independent Improvements | PASS |

---

## 11. Known Open Items and Technical Debt

**Medium priority:**
1. Redis rate limiting uses a fixed-window TTL (reset on first failure), not a true sliding window — affects both login and verify-2fa endpoints.
2. No IP-based rate limiting.
3. No BCrypt pepper (server-side secret added before hashing).
4. `GET /health` 503 path not tested — would require a custom EF Core provider.

**Low priority:**
5. `AuthScene.unity` must be created manually in the Unity Editor.
6. Email templates are plain text only — no HTML.
7. No SMTP retry logic on transient failures.
8. `TwoFactorController` posts `Debug.Log` on auth success — no real scene transition.
9. No Unity Play Mode tests for `ApiClient`.
10. Unity passkey bridge (Option A — system browser + deep-link callback) not implemented. Entry point: `ApiClient.cs:115`.
11. FIDO2 MDS3 metadata service validation (AAGUID verification) deferred.
12. Multi-device passkey credential management UI (list/revoke) not implemented.
13. `SignCount` is `uint` in C# / `bigint` in PostgreSQL — review on any Fido2NetLib major version upgrade.

---

## 12. Local Development Prerequisites

| Dependency | Default address | How to start |
|-----------|----------------|-------------|
| PostgreSQL 15+ | localhost:5432 | Install and run; create `twofadb` + `twofauser` |
| Redis | localhost:6379 | `docker run -d -p 6379:6379 redis` |
| Brevo (SMTP) | smtp-relay.brevo.com:587 | Create free account, verify sender, generate SMTP key; add to `appsettings.Development.json` |
| .NET 8 SDK | — | `dotnet run` from `Backend/`; `dotnet ef database update` for migrations |
| Unity Editor | — | Required to wire `AuthScene.unity` and set `ApiConfig.asset backendBaseUrl` |

Run once per machine to trust the dev cert:

    dotnet dev-certs https --trust

See `README.md` for the full nine-section setup guide including exact SQL, Docker commands, `appsettings.Development.json` template, and Unity scene wiring steps.

---

## 13. HTTPS Setup

### Development

The backend runs on HTTPS at https://localhost:7023.
The Unity client targets this URL via `apiConfig.backendBaseUrl` on the `ApiConfig` ScriptableObject.
A developer must set the value to `https://localhost:7023` in the `ApiConfig.asset` Inspector field.

To trust the ASP.NET Core development certificate on a new machine:

    dotnet dev-certs https --trust

The Unity project uses `DevCertificateHandler` (`Assets/Scripts/Api/DevCertificateHandler.cs`)
to accept the self-signed dev cert. Compiled only for `UNITY_EDITOR` and `DEVELOPMENT_BUILD` targets.
Attached automatically inside `ApiClient.SendCoroutine` via `#if UNITY_EDITOR || DEVELOPMENT_BUILD`.
Never present in release builds.

### Production

Replace the self-signed cert with a certificate issued by a trusted CA (e.g. Let's Encrypt).
Steps:
1. Obtain a cert for your production hostname via `certbot` or your hosting provider.
2. Configure Kestrel via the `Kestrel:Certificates:Default` appsettings key:
       "Kestrel": {
         "Certificates": {
           "Default": {
             "Path": "/path/to/cert.pfx",
             "Password": "<pfx-password>"
           }
         }
       }
   Or via environment variables: `ASPNETCORE_Kestrel__Certificates__Default__Path`
   and `ASPNETCORE_Kestrel__Certificates__Default__Password`.
3. Set `apiConfig.backendBaseUrl` in `ApiConfig.asset` to the production HTTPS hostname.
4. `DevCertificateHandler` is excluded automatically from non-`DEVELOPMENT_BUILD` builds.
5. Set `AutoMigrate: true` (or via environment variable) to run migrations on startup in production.
