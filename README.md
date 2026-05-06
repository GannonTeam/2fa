# 2FA for Digital Twin

A comprehensive Two-Factor Authentication (2FA) and Passkey (WebAuthn) system designed for Unity applications with a .NET Core backend.

## Features

- **Email-based 2FA**: Secure 6-digit codes sent via SMTP.
- **Passkeys (WebAuthn)**: Passwordless authentication support for modern security.
- **Rate Limiting**: Redis-backed rate limiting to prevent brute-force attacks.
- **JWT Authentication**: Secure token-based session management.
- **Unity Integration**: Ready-to-use C# scripts for login, signup, and account management.
- **Cloud-Ready**: Configuration for production deployment using Brevo and Cloudflare.

---

## Prerequisites

| Tool | Minimum version | Download |
|------|----------------|----------|
| .NET SDK | 8.0 | [Download](https://dotnet.microsoft.com/download) |
| PostgreSQL | 15 | [Download](https://www.postgresql.org/download/) |
| Redis | 6.0 | [Download](https://redis.io/download/) |
| Unity Editor | 2021 LTS or later | [Download](https://unity.com/download) |

---

## Backend Setup

### 1. Configuration

Copy `Backend/appsettings.Example.json` to `Backend/appsettings.json` (or `appsettings.Development.json` for local work) and fill in your details.

```bash
cp Backend/appsettings.Example.json Backend/appsettings.json
```

Key settings to configure:
- **ConnectionStrings:DefaultConnection**: Your PostgreSQL connection string.
- **Email**: SMTP settings for Brevo or your preferred provider.
- **Redis:ConnectionString**: Connection string for your Redis instance.
- **Jwt:Key**: A strong random 64-character secret.
- **Fido2**: Domain and origin settings for Passkey support.

### 2. Database Migration

Ensure PostgreSQL is running, then apply migrations:

```bash
cd Backend
dotnet ef database update
```

### 3. Running the Service

```bash
dotnet run
```
The backend will default to `http://localhost:5000`.

---

## Email Setup (Brevo)

This project is configured to use [Brevo](https://www.brevo.com/) (formerly Sendinblue) for reliable email delivery.

1. Create a Brevo account.
2. Go to **Transactional > Configuration > SMTP & API**.
3. Create a new SMTP Key.
4. Update `appsettings.json`:
   - `SmtpHost`: `smtp-relay.brevo.com`
   - `SmtpPort`: `587`
   - `SmtpUsername`: Your Brevo login email.
   - `SmtpPassword`: Your generated SMTP Key.

---

## Deployment & Cloudflare

### Cloudflare Tunnel

To expose your backend securely without opening ports, use a Cloudflare Tunnel:

1. Install `cloudflared` on your server.
2. Run `cloudflared tunnel login`.
3. Create a tunnel: `cloudflared tunnel create 2fa-backend`.
4. Route traffic: `cloudflared tunnel route dns 2fa-backend api.yourdomain.com`.
5. Run the tunnel: `cloudflared tunnel run --url http://localhost:5000 2fa-backend`.

### SSL/TLS

Cloudflare provides automatic SSL. Ensure your `Fido2:Origins` and `Jwt:Issuer/Audience` in `appsettings.json` reflect your production HTTPS URLs.

---

## Unity Setup

1. Open the repository root in Unity.
2. Import the `Assets/` folder.
3. **Configure API URL**: Find the `ApiConfig` ScriptableObject (or create one: `Right Click > Config > ApiConfig`) and set the `Backend Base Url` to your backend address (e.g., `http://localhost:5000/auth/` or `https://api.yourdomain.com/auth/`).
4. **Scene Setup**:
   - Add the `UIManager` and `ApiClient` scripts to root GameObjects in your scene.
   - Link the UI panels (SignUp, Login, TwoFactor, etc.) in the `UIManager` inspector.
   - Ensure `UIManager` and `ApiClient` have a reference to each other if required by the inspector.

---

## Security Notes

- **Git Integrity**: `appsettings.Development.json` and `appsettings.Production.json` are git-ignored to prevent credential leaks. Always use `appsettings.Example.json` as a template for new environments.
- **JWT Secrets**: Never commit your real JWT secret key.
- **CORS**: Update `AllowedOrigins` in `appsettings.json` to restrict API access to your specific domains.
