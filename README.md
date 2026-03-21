# 2-FAforDigitalTwin

Two-factor authentication system for a Unity-based Digital Twin application.
This guide takes a new contributor from a bare machine to a fully running backend and Unity scene.

---

## Prerequisites

Install every tool below before running any command in this guide.

| Tool | Minimum version | Download |
|------|----------------|----------|
| .NET SDK | 8.0 | https://dotnet.microsoft.com/download |
| PostgreSQL | 15 | https://www.postgresql.org/download/ |
| Docker Desktop (or Docker Engine) | any recent stable | https://www.docker.com/products/docker-desktop/ |
| Unity Editor | 2021 LTS or later | https://unity.com/download |

---

## PostgreSQL Setup

Start PostgreSQL and connect as a superuser, then run the following SQL block to create the
application database and user:

```sql
CREATE DATABASE twofadb;
CREATE USER twofauser WITH PASSWORD 'changeme';
GRANT ALL PRIVILEGES ON DATABASE twofadb TO twofauser;
```

Notes:
- PostgreSQL must be running and accepting connections on `localhost:5432` (the default port).
- The password `changeme` is a local-only development default. You are free to choose any password,
  but you must update `appsettings.Development.json` (see below) to match the value you choose.

---

## Redis

Run Redis in Docker:

```bash
docker run -d -p 6379:6379 --name redis-2fa redis
```

Redis must be reachable at `localhost:6379`. This matches the default value already present in
`appsettings.json` under `Redis:ConnectionString`.

---

## Mail (Mailhog)

Run Mailhog in Docker for local email capture:

```bash
docker run -d -p 1025:1025 -p 8025:8025 --name mailhog mailhog/mailhog
```

Notes:
- SMTP is on port 1025. No authentication is required.
- All outgoing emails (2FA codes, password reset links) are captured and visible in the Mailhog
  web UI at `http://localhost:8025` during development.
- As an alternative, Brevo (`smtp-relay.brevo.com`, port 587, STARTTLS) can be used for real
  email delivery. Replace the Mailhog SMTP values in `appsettings.Development.json` with your
  Brevo login and SMTP API key. No C# changes are needed to switch between the two.

---

## appsettings.Development.json

`appsettings.Development.json` is git-ignored and must be created manually in the `Backend/`
directory. Create the file with the following content and adjust any values to match your local
environment:

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=twofadb;Username=twofauser;Password=changeme"
  },
  "Email": {
    "SmtpHost": "localhost",
    "SmtpPort": 1025,
    "SmtpUsername": "",
    "SmtpPassword": "",
    "SenderAddress": "noreply@example.com",
    "SenderName": "2FA System"
  },
  "RateLimit": {
    "MaxFailedAttempts": 5,
    "WindowMinutes": 15
  },
  "Redis": {
    "ConnectionString": "localhost:6379"
  }
}
```

### Key reference

- `ConnectionStrings:DefaultConnection` — Npgsql connection string for PostgreSQL. Adjust
  `Password` to match the value you used when creating the database user in the PostgreSQL
  setup step above.
- `Email:SmtpHost` / `Email:SmtpPort` — Set to `localhost` / `1025` for Mailhog. Set to
  `smtp-relay.brevo.com` / `587` to use Brevo for real email delivery.
- `Email:SmtpUsername` / `Email:SmtpPassword` — Leave empty for Mailhog. Set to your Brevo
  login and SMTP API key when using Brevo.
- `RateLimit:MaxFailedAttempts` / `RateLimit:WindowMinutes` — Controls the Redis-backed
  failed-login lockout window. With the defaults, five failed attempts within 15 minutes
  triggers a lockout.
- `Redis:ConnectionString` — StackExchange.Redis connection string. Must match the address
  Redis is actually running on.

---

## Database Migrations

`dotnet-ef` is the EF Core global tool and is not bundled with the .NET SDK. Install it once if
it is not already present:

```bash
dotnet tool install --global dotnet-ef
```

Then apply all migrations from the `Backend/` directory:

```bash
cd Backend
dotnet ef database update
```

All five existing migrations will be applied in order, ending with `AddPasskeySupport`.

---

## Running the Backend

```bash
cd Backend
dotnet run
```

Notes:
- The backend starts on `http://localhost:5000` (HTTP only; HTTPS redirection is disabled in
  development).
- The API base path is `/auth/`.
- Use `dotnet watch run` instead of `dotnet run` to enable automatic reload on file changes.

---

## Unity Scene Wiring

`AuthScene.unity` is not committed to source control and must be created fresh in every new clone.

1. Open the repository root in Unity Editor. Unity will import the `Assets/` folder automatically.
2. Create a new scene named `AuthScene` (File > New Scene) and save it to
   `Assets/Scenes/AuthScene.unity`.
3. Create an empty `GameObject` named `UIManager` and attach the `UIManager` script to it.
4. Create an empty `GameObject` named `ApiClient` and attach the `ApiClient` script to it.
5. In the `UIManager` Inspector, wire each panel `GameObject` reference to the corresponding
   `Canvas/Panel` child: SignUpPanel, LoginPanel, TwoFactorPanel, ForgotPasswordPanel,
   FailedLoginPanel, AccountPanel.
6. Ensure both `UIManager` and `ApiClient` are at the root of the scene hierarchy — not children
   of other GameObjects. Both scripts call `DontDestroyOnLoad(gameObject)` in `Awake()`, and
   Unity will throw a runtime exception if either script is attached to a non-root object.
7. Press Play to verify that the SignUp panel appears and that HTTP requests from `ApiClient`
   reach `http://localhost:5000`.

---

## Verification Checklist

Use this checklist to confirm the full stack is operational after setup:

- [ ] `dotnet run` from `Backend/` starts without error and listens on port 5000.
- [ ] `POST http://localhost:5000/auth/signup` with a JSON body returns `201 Created`.
- [ ] The Mailhog UI at `http://localhost:8025` shows the 2FA email after a successful login.
- [ ] Redis is reachable: `docker exec redis-2fa redis-cli ping` returns `PONG`.
- [ ] Unity Play Mode shows the SignUp panel without console errors.
