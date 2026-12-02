# JwtTokenWithIdentity

[![CI](https://github.com/semihcelikol/JwtTokenWithIdentity/actions/workflows/ci.yml/badge.svg)](https://github.com/semihcelikol/JwtTokenWithIdentity/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

A complete, security-focused example of **JWT authentication with ASP.NET Core Identity** on **.NET 10**.

It shows the whole lifecycle, not just "how to create a token": registration with email confirmation,
short-lived access tokens, rotating refresh tokens with reuse detection, logout, roles and policies,
two-factor authentication, account lockout, rate limiting and RS256 with a JWKS endpoint.

> Looking for the original, minimal version from the blog post
> ([.NET Core Web API JWT Identity kullanımı](https://semihcelikol.com/net-core-web-api-jwt-identity-kullanimi/))?
> It is preserved under the [`v1-net9`](https://github.com/semihcelikol/JwtTokenWithIdentity/tree/v1-net9) tag.

## Contents

- [Features](#features)
- [Quick start](#quick-start)
- [How the tokens work](#how-the-tokens-work)
- [Endpoints](#endpoints)
- [Configuration](#configuration)
- [Sending emails (and SMS)](#sending-emails-and-sms)
- [RS256 and JWKS](#rs256-and-jwks)
- [Security notes](#security-notes)
- [Custom JWT or `MapIdentityApi`?](#custom-jwt-or-mapidentityapi)
- [Project layout](#project-layout)
- [Tests](#tests)

## Features

| Area | What is implemented |
| --- | --- |
| Access tokens | Short-lived (5 min) signed JWTs with `sub`, `email`, `name`, `jti` and `role` claims |
| Refresh tokens | Opaque, random, stored only as SHA-256 hashes, rotated on every use |
| Reuse detection | Replaying a rotated token revokes every session of that user |
| Logout | Single session (`logout`) or every device (`logout-all`) |
| Roles & policies | `Admin`, `Manager`, `User`; `ManageProducts` policy; admin API to grant roles |
| Account | Email confirmation, password reset, password change |
| Two-factor | Authenticator app (TOTP) with recovery codes |
| Brute force | Account lockout (5 attempts / 15 min) and per-IP rate limiting on account endpoints |
| No enumeration | Register, login and password reset do not reveal whether an email is registered |
| Signing | HS256 shared secret or RS256 key file with a public JWKS endpoint |
| API docs | OpenAPI document + [Scalar](https://github.com/scalar/scalar) UI in Development |
| Errors | RFC 9457 `ProblemDetails` everywhere; no exception details leak to clients |
| Delivery | Dockerfile, Docker Compose, GitHub Actions CI, Dependabot |

## Quick start

### Option A: Docker Compose (no local SQL Server needed)

```bash
docker compose up --build
```

Open <http://localhost:8080/scalar>.

### Option B: .NET SDK

Requirements: [.NET 10 SDK](https://dotnet.microsoft.com/download) and a SQL Server instance.
The default Development connection string uses LocalDB (installed with Visual Studio on Windows x64).
To use another server, keep the connection string out of source control with user secrets:

```bash
cd JwtTokenWithIdentity
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost,1433;Database=JwtTokenWithIdentity;User Id=sa;Password=<password>;TrustServerCertificate=True"
dotnet run
```

Open <http://localhost:5000/scalar>. In Development the database is migrated on startup and an admin account is seeded:
`admin@example.com` / `Admin123!dev`.

[`JwtTokenWithIdentity.http`](JwtTokenWithIdentity/JwtTokenWithIdentity.http) walks through the full flow:
register, confirm, login, call a protected endpoint, refresh, replay detection, admin actions and logout.
In Development, email codes are written to the console log instead of being sent.

## How the tokens work

```
 Client                                        API
   |  POST /api/account/login  (email, password)  |
   |--------------------------------------------->|  verify password, lockout, 2FA
   |   accessToken (5 min) + refreshToken (7 d)    |  store SHA-256(refreshToken)
   |<---------------------------------------------|
   |                                               |
   |  GET /api/products   Authorization: Bearer AT |
   |--------------------------------------------->|  validate signature, issuer,
   |<---------------------------------------------|  audience, lifetime, algorithm
   |                                               |
   |  POST /api/account/refresh  (refreshToken)    |
   |--------------------------------------------->|  revoke old token, issue new pair,
   |   new accessToken + new refreshToken          |  roles are re-read from the database
   |<---------------------------------------------|
```

- **Access tokens are stateless.** The API never looks them up, which keeps every request fast.
  Because they cannot be revoked, they live only a few minutes.
- **Refresh tokens are stateful.** They can be revoked (logout, password change/reset, 2FA change,
  reuse detection). Only their hash is stored, so a database leak does not expose usable tokens.
- **Rotation + reuse detection.** Each refresh token works once. If an old token shows up again,
  someone copied it, so all of that user's sessions are revoked.
- **Role changes** apply at the next refresh, because roles are loaded from the database each time.

## Endpoints

| Method | Route | Auth | Description |
| --- | --- | --- | --- |
| POST | `/api/account/register` | – | Create an account; sends a confirmation code |
| POST | `/api/account/confirm-email` | – | Confirm the email with the code |
| POST | `/api/account/resend-confirmation` | – | Send the confirmation code again |
| POST | `/api/account/login` | – | Get an access + refresh token pair (add `twoFactorCode` or `twoFactorRecoveryCode` when 2FA is on) |
| POST | `/api/account/refresh` | – | Rotate the refresh token, get a new pair |
| POST | `/api/account/logout` | User | Revoke one refresh token |
| POST | `/api/account/logout-all` | User | Revoke all refresh tokens of the user |
| POST | `/api/account/forgot-password` | – | Send a password reset code |
| POST | `/api/account/reset-password` | – | Set a new password with the code |
| GET | `/api/manage/profile` | User | Current user, roles and 2FA state |
| POST | `/api/manage/change-password` | User | Change password (signs out other sessions) |
| GET | `/api/manage/2fa` | User | Authenticator key and `otpauth://` URI |
| POST | `/api/manage/2fa/enable` | User | Enable 2FA with a code; returns recovery codes |
| POST | `/api/manage/2fa/disable` | User | Disable 2FA |
| POST | `/api/manage/2fa/recovery-codes` | User | Generate new recovery codes |
| GET | `/api/products` | User | Paged product list |
| GET | `/api/products/{id}` | User | One product |
| POST / PUT / DELETE | `/api/products[/{id}]` | Admin, Manager | Manage products (`ManageProducts` policy) |
| GET | `/api/admin/users` | Admin | Paged users with roles |
| PUT / DELETE | `/api/admin/users/{id}/roles/{role}` | Admin | Grant or remove a role |
| GET | `/.well-known/jwks.json` | – | Public signing key (RS256 only) |

## Configuration

| Key | Default | Description |
| --- | --- | --- |
| `ConnectionStrings:DefaultConnection` | – | SQL Server connection string (required) |
| `Jwt:Issuer`, `Jwt:Audience` | `JwtTokenWithIdentity` | Written into and validated on every token |
| `Jwt:SigningKey` | – | HS256 secret, at least 32 bytes. Set this **or** `RsaPrivateKeyPath` |
| `Jwt:RsaPrivateKeyPath` | – | PEM file for RS256; enables the JWKS endpoint |
| `Jwt:AccessTokenLifetime` | `00:05:00` | 30 seconds to 1 hour |
| `Jwt:RefreshTokenLifetime` | `7.00:00:00` | 5 minutes to 90 days |
| `Database:MigrateOnStartup` | `false` (`true` in Development) | Apply EF Core migrations at startup |
| `Seed:Admin:Email`, `Seed:Admin:Password` | – | Creates an admin account if both are set |
| `Cors:AllowedOrigins` | `[]` | Browser origins allowed to call the API |
| `RateLimiting:Authentication:PermitLimit` / `Window` | `10` / `00:01:00` | Requests per IP on `/api/account/*` |
| `DataProtection:KeysDirectory` | – | Persist the keys that protect email/reset codes |

Invalid JWT settings stop the application at startup with a clear message instead of failing at the first request.
Outside Development, provide secrets through environment variables (`Jwt__SigningKey`) or a secret store, never
through `appsettings.json`. The application also refuses to start outside Development until a real
`IAccountEmailSender` (SMTP, SendGrid, …) is registered; see [Sending emails](#sending-emails-and-sms).

## Sending emails (and SMS)

The project does **not** send real emails. It only defines the contract
[`IAccountEmailSender`](JwtTokenWithIdentity/Email/IAccountEmailSender.cs):

```csharp
Task SendEmailConfirmationCodeAsync(ApplicationUser user, string code, CancellationToken cancellationToken);
Task SendPasswordResetCodeAsync(ApplicationUser user, string code, CancellationToken cancellationToken);
```

- In **Development**, `LoggingAccountEmailSender` writes the codes to the console log.
- In **every other environment** the application refuses to start until you register a real implementation,
  so a system that cannot deliver codes (or logs them) never reaches production by accident.

To send real emails, implement the interface and register it in `AddAccountEmailSender`
([ServiceCollectionExtensions.cs](JwtTokenWithIdentity/Infrastructure/ServiceCollectionExtensions.cs)).
Nothing else in the code changes. Common choices:

| Option | When it fits |
| --- | --- |
| SMTP with [MailKit](https://github.com/jstedfast/MailKit) | Any mail server (Gmail, Outlook, your own); `System.Net.Mail.SmtpClient` is no longer recommended |
| SendGrid, Amazon SES, Azure Communication Services | Production delivery rates, bounce handling and tracking |

Tip: for local testing, run [Mailpit](https://mailpit.axllent.org/) as a fake SMTP server and read the messages
in its web UI instead of copying codes from the log.

**SMS** is not included. ASP.NET Core Identity already has phone number confirmation and a phone token provider;
add an SMS provider (Twilio, a local operator, …) behind a similar interface if you need it.
Avoid SMS as a second factor: it is vulnerable to SIM swapping. The authenticator app (TOTP) flow in this
project is the stronger option.

## RS256 and JWKS

With HS256 every service that validates tokens must know the secret, and therefore could also create tokens.
With RS256 only this API holds the private key; other services validate with the public key from
`/.well-known/jwks.json`.

```bash
openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:2048 -out jwt-signing-key.pem
```

```json
"Jwt": { "SigningKey": "", "RsaPrivateKeyPath": "/run/secrets/jwt-signing-key.pem" }
```

A consuming service validates tokens with the public key only:

```csharp
using var http = new HttpClient();
var keySet = new JsonWebKeySet(await http.GetStringAsync("https://auth.example.com/.well-known/jwks.json"));

builder.Services.AddAuthentication().AddJwtBearer(options =>
{
    options.MapInboundClaims = false;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidIssuer = "JwtTokenWithIdentity",
        ValidAudience = "JwtTokenWithIdentity",
        IssuerSigningKeys = keySet.GetSigningKeys(),
        ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
        RoleClaimType = "role",
    };
});
```

## Security notes

- Validation pins the signing algorithm (`ValidAlgorithms`), so `alg: none` and HS/RS confusion attacks fail.
- Passwords are checked with `CheckPasswordSignInAsync`: no Identity cookie is ever issued.
- Login hashes a dummy password for unknown emails so response time does not reveal registered addresses.
- Email and reset codes are only delivered by email, never returned by the API.
- Password reset, password change and 2FA changes revoke all refresh tokens.
- An expired-token cleanup job keeps the refresh token table small.
- Behind a reverse proxy, enable forwarded headers so rate limiting sees the real client IP.
- Running more than one instance? Persist data protection keys to a shared location.

## Custom JWT or `MapIdentityApi`?

Since .NET 8, ASP.NET Core ships [`MapIdentityApi`](https://learn.microsoft.com/aspnet/core/security/authentication/identity-api-authorization),
which adds ready-made `/register`, `/login`, `/refresh` endpoints.

| | `MapIdentityApi` | This project |
| --- | --- | --- |
| Token format | Opaque, readable only by the issuing app | Standard JWT, readable by any service |
| Validation by other services | Not possible | Yes, with the shared key or JWKS |
| Refresh token revocation / reuse detection | No server-side store | Yes |
| Custom claims, lifetimes, endpoints | Limited | Full control |
| Amount of code | Almost none | You own and maintain it |

Choose `MapIdentityApi` for a single app whose own frontend is the only client.
Choose JWTs when other services, mobile apps or third parties must validate tokens, or when you need
revocation and full control over claims.

## Project layout

```
JwtTokenWithIdentity/
├── Authentication/   JWT options, signing keys, token factory, refresh tokens, login, JWKS
├── Contracts/        Request and response records
├── Controllers/      Account, Manage (profile + 2FA), Products, Admin
├── Data/             DbContext, entities, EF configurations, migrations, seeding
├── Email/            IAccountEmailSender and the development logger implementation
├── Infrastructure/   Service registration, rate limiting, OpenAPI, paging helpers
└── Program.cs
JwtTokenWithIdentity.Tests/   Integration tests (WebApplicationFactory + SQLite in memory)
```

## Tests

```bash
dotnet test --solution JwtTokenWithIdentity.sln
```

The integration tests run the real application in memory and cover registration and confirmation,
enumeration resistance, lockout, refresh rotation and reuse detection, logout, password reset,
roles and policies, two-factor login, RS256/JWKS and rate limiting.

## License

[MIT](LICENSE)
