# JwtTokenWithIdentity

[![CI](https://github.com/semihcelikol/JwtTokenWithIdentity/actions/workflows/ci.yml/badge.svg)](https://github.com/semihcelikol/JwtTokenWithIdentity/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

A beginner-friendly but **production-minded** example of how to log users in to an
ASP.NET Core Web API with **JWT tokens** and **ASP.NET Core Identity** on **.NET 10**.

📝 **Blog post (Turkish):** [.NET Core Web API JWT Identity kullanımı](https://semihcelikol.com/net-core-web-api-jwt-identity-kullanimi/)

> The blog post was written for the first, simpler version of this project.
> That version is kept as it was under the [`v1-net9`](https://github.com/semihcelikol/JwtTokenWithIdentity/tree/v1-net9) tag,
> so the code in the article still matches. The `master` branch is the improved version described below.

---

## Table of contents

1. [Who is this for?](#1-who-is-this-for)
2. [JWT in five minutes](#2-jwt-in-five-minutes)
3. [Run it on your machine](#3-run-it-on-your-machine)
4. [Try it step by step](#4-try-it-step-by-step)
5. [What happens when you log in?](#5-what-happens-when-you-log-in)
6. [Features and why they exist](#6-features-and-why-they-exist)
7. [Where to start reading the code](#7-where-to-start-reading-the-code)
8. [All endpoints](#8-all-endpoints)
9. [Settings](#9-settings)
10. [Sending emails (and SMS)](#10-sending-emails-and-sms)
11. [Running the tests](#11-running-the-tests)
12. [Going further](#12-going-further)
13. [Troubleshooting](#13-troubleshooting)

---

## 1. Who is this for?

- You know some C# and have built a small ASP.NET Core API.
- You want to protect your API so only signed-in users can call it.
- You have heard about "JWT", "access token" and "refresh token" and want to see them working in real code.

You do **not** need to know Identity or security in depth. Every important piece of code has a comment that explains **why** it is there.

---

## 2. JWT in five minutes

### Authentication vs. authorization

| Word | Question it answers | Example |
| --- | --- | --- |
| **Authentication** | *Who are you?* | Logging in with email and password |
| **Authorization** | *What are you allowed to do?* | Only admins may delete products |

### What is a JWT?

A **JWT** (JSON Web Token, pronounced "jot") is a piece of text the server gives you after you log in.
It looks like this (three parts separated by dots):

```
eyJhbGciOiJIUzI1NiJ9 . eyJzdWIiOiIxMjMiLCJyb2xlIjoiVXNlciJ9 . SflKxwRJSMeKKF2QT4fwpM...
      header                         payload                          signature
```

- **Header:** which algorithm signed the token.
- **Payload:** information about you, called **claims**: your id (`sub`), email, name, roles, expiry time.
- **Signature:** proof that the server created the token and nobody changed it.

> ⚠️ The payload is only **encoded, not encrypted**. Anyone can read it (try pasting a token into [jwt.io](https://jwt.io)).
> Never put passwords or secrets in a token. The signature only stops people from **changing** it.

### Access token and refresh token

This project gives you **two** tokens when you log in. Think of a concert:

| Token | Concert example | Lifetime | Sent with |
| --- | --- | --- | --- |
| **Access token** (a JWT) | The wristband that lets you in. Security only looks at it, they do not call anyone. | **5 minutes** | Every API request |
| **Refresh token** (random text) | Your ticket. When the wristband expires, you show the ticket at the desk and get a new wristband. | **7 days** | Only to `/refresh` |

Why two tokens?

- The API checks an access token **without a database lookup**, so it is fast. But it cannot be "taken back", so it must expire quickly.
- The refresh token **is stored in the database**, so the server can cancel it (logout, password change, stolen token).
- Together you get speed **and** control.

---

## 3. Run it on your machine

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) and one of the following.

### Option A: Docker (easiest, no SQL Server install)

```bash
docker compose up --build
```

Then open **http://localhost:8080/scalar** in your browser.

### Option B: Your own SQL Server

1. Tell the app how to reach your database. **User secrets** keep passwords out of Git:

   ```bash
   cd JwtTokenWithIdentity
   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Database=JwtTokenWithIdentity;User Id=sa;Password=<your-password>;TrustServerCertificate=True"
   ```

   On Windows (x64) with Visual Studio you can skip this step: the default setting uses **LocalDB**.

2. Run the app:

   ```bash
   dotnet run --launch-profile http
   ```

3. Open **http://localhost:5000/scalar**.

When the app starts in Development it automatically:

- creates the database and tables (EF Core migrations),
- adds three sample products,
- creates an admin user: **`admin@example.com`** / **`Admin123!dev`**.

---

## 4. Try it step by step

Open [`JwtTokenWithIdentity/JwtTokenWithIdentity.http`](JwtTokenWithIdentity/JwtTokenWithIdentity.http)
in Visual Studio, Rider or VS Code (with the *REST Client* extension) and click **Send Request** above each request, from top to bottom.
You can do the same in the Scalar page in your browser.

| # | Request | What you should see | What it teaches |
| --- | --- | --- | --- |
| 1 | Register | `202 Accepted` | A new account is created, but it cannot log in yet |
| – | Look at the console | `[DEV EMAIL] Email confirmation code for ...: CfDJ8...` | In development, emails are printed instead of sent |
| 2 | Confirm email (paste the code) | `204 No Content` | The email address is proven to be yours |
| 3 | Login | `accessToken` and `refreshToken` | Paste the access token into [jwt.io](https://jwt.io) and find `"role": "User"` |
| 4 | Get products | A list of products | The access token goes in the `Authorization: Bearer ...` header |
| 6 | Refresh | A **new** pair of tokens | The old refresh token is now cancelled |
| 7 | Refresh again with the **old** token | `401` and a warning in the console | Someone re-using an old token looks like theft, so **all** sessions of that user are closed |
| 8–10 | Log in as admin, add a product, list users | `201 Created`, user list | Only admins and managers may change products |
| 11 | Logout | `204` | The refresh token is cancelled |

Try breaking things too: call products without a token (`401`), add a product as a normal user (`403`),
or log in with a wrong password 5 times (the account is locked for 15 minutes).

---

## 5. What happens when you log in?

```
  You (client)                                        API
      │   POST /api/account/login  { email, password }  │
      │ ───────────────────────────────────────────────►│  1. Is the password correct?
      │                                                  │  2. Is the email confirmed? Is the account locked?
      │                                                  │  3. Is two-factor login on? Then a code is needed.
      │   { accessToken, refreshToken }                  │  4. Create a JWT with your id, email and roles.
      │ ◄─────────────────────────────────────────────── │  5. Create a refresh token, save only its hash.
      │                                                  │
      │   GET /api/products                              │
      │   Authorization: Bearer <accessToken>            │
      │ ───────────────────────────────────────────────►│  Check the signature, issuer, audience
      │   [ products ]                                   │  and expiry. No database needed.
      │ ◄─────────────────────────────────────────────── │
      │                                                  │
      │   (5 minutes later the access token expires)     │
      │   POST /api/account/refresh { refreshToken }     │
      │ ───────────────────────────────────────────────►│  Cancel the old refresh token,
      │   { new accessToken, new refreshToken }          │  read your roles again, give a new pair.
      │ ◄─────────────────────────────────────────────── │
```

---

## 6. Features and why they exist

| Feature | Why it matters |
| --- | --- |
| **Short-lived access tokens** (5 min) | A stolen access token stops working quickly. |
| **Refresh token rotation** | Every refresh token works only once. |
| **Reuse detection** | If an old refresh token comes back, someone copied it, so all sessions of that user are closed. |
| **Hashed refresh tokens** | The database stores only a SHA-256 hash. A leaked database does not leak usable tokens. |
| **Logout / logout everywhere** | Cancel one session or all devices. |
| **Roles and policies** | `Admin`, `Manager`, `User`. The `ManageProducts` policy allows admins and managers to change products. |
| **Role changes apply on refresh** | Roles are read from the database every time a token is created. |
| **Email confirmation** | Nobody can sign up with someone else's address. |
| **Password reset and change** | Both also close all existing sessions. |
| **Two-factor login (2FA)** | With an authenticator app (Google/Microsoft Authenticator) and one-time recovery codes. |
| **Account lockout** | 5 wrong passwords lock the account for 15 minutes. |
| **Rate limiting** | At most 10 account requests per minute per IP address, to slow down password guessing. |
| **No account guessing** | Register, login and password reset answer the same way whether an email exists or not. |
| **Startup checks** | A wrong or too short signing key stops the app at startup with a clear message, not at the first request. |
| **Standard error format** | Errors are returned as [Problem Details](https://www.rfc-editor.org/rfc/rfc9457). Internal error details never reach the client. |
| **Optional RS256 + JWKS** | Other services can check tokens with a public key (see [Going further](#12-going-further)). |

---

## 7. Where to start reading the code

Read the files in this order. Each step builds on the previous one.

1. [`Program.cs`](JwtTokenWithIdentity/Program.cs): the whole app on one screen.
2. [`Infrastructure/ServiceCollectionExtensions.cs`](JwtTokenWithIdentity/Infrastructure/ServiceCollectionExtensions.cs): how Identity, JWT, the database and CORS are set up.
3. [`Controllers/AccountController.cs`](JwtTokenWithIdentity/Controllers/AccountController.cs): register, confirm, login, refresh, logout, password reset.
4. [`Authentication/LoginService.cs`](JwtTokenWithIdentity/Authentication/LoginService.cs): password, lockout and 2FA checks.
5. [`Authentication/AuthTokenIssuer.cs`](JwtTokenWithIdentity/Authentication/AuthTokenIssuer.cs): the **one** place where token pairs are created.
6. [`Authentication/AccessTokenFactory.cs`](JwtTokenWithIdentity/Authentication/AccessTokenFactory.cs): how a JWT is built.
7. [`Authentication/RefreshTokenService.cs`](JwtTokenWithIdentity/Authentication/RefreshTokenService.cs): rotation, reuse detection, logout.
8. [`Controllers/ProductsController.cs`](JwtTokenWithIdentity/Controllers/ProductsController.cs) and [`AdminController.cs`](JwtTokenWithIdentity/Controllers/AdminController.cs): `[Authorize]`, roles and policies in practice.

```
JwtTokenWithIdentity/
├── Authentication/   Everything about tokens, keys, login and roles
├── Contracts/        Request and response classes (what the API receives and returns)
├── Controllers/      The HTTP endpoints
├── Data/             Database: DbContext, tables, migrations, sample data
├── Email/            The email interface and the development version
├── Infrastructure/   Setup code: services, rate limiting, OpenAPI, paging
└── Program.cs        Start here
JwtTokenWithIdentity.Tests/   Automated tests that run the whole API in memory
```

---

## 8. All endpoints

"User" means you must send an access token. "–" means anyone can call it.

| Method | Route | Who | What it does |
| --- | --- | --- | --- |
| POST | `/api/account/register` | – | Create an account and send a confirmation code |
| POST | `/api/account/confirm-email` | – | Confirm the email with the code |
| POST | `/api/account/resend-confirmation` | – | Send the confirmation code again |
| POST | `/api/account/login` | – | Get tokens. Add `twoFactorCode` or `twoFactorRecoveryCode` if 2FA is on |
| POST | `/api/account/refresh` | – | Get a new token pair with a refresh token |
| POST | `/api/account/logout` | User | Cancel one refresh token |
| POST | `/api/account/logout-all` | User | Cancel all refresh tokens (all devices) |
| POST | `/api/account/forgot-password` | – | Send a password reset code |
| POST | `/api/account/reset-password` | – | Set a new password with the code |
| GET | `/api/manage/profile` | User | Your account, roles and 2FA status |
| POST | `/api/manage/change-password` | User | Change your password |
| GET | `/api/manage/2fa` | User | Key to add to your authenticator app |
| POST | `/api/manage/2fa/enable` | User | Turn 2FA on; returns recovery codes |
| POST | `/api/manage/2fa/disable` | User | Turn 2FA off |
| POST | `/api/manage/2fa/recovery-codes` | User | Get new recovery codes |
| GET | `/api/products` | User | List products (`?page=1&pageSize=20`) |
| GET | `/api/products/{id}` | User | One product |
| POST / PUT / DELETE | `/api/products[/{id}]` | Admin, Manager | Add, change or delete products |
| GET | `/api/admin/users` | Admin | List users and their roles |
| PUT / DELETE | `/api/admin/users/{id}/roles/{role}` | Admin | Give or take away a role |
| GET | `/.well-known/jwks.json` | – | Public key (only with RS256) |

---

## 9. Settings

Settings live in `appsettings.json`. Development values are in `appsettings.Development.json`.

| Setting | Default | Meaning |
| --- | --- | --- |
| `ConnectionStrings:DefaultConnection` | – | How to reach SQL Server (**required**) |
| `Jwt:SigningKey` | – | Secret used to sign tokens. At least 32 characters. Set this **or** `RsaPrivateKeyPath` |
| `Jwt:RsaPrivateKeyPath` | – | Path to an RSA key file, for RS256 |
| `Jwt:Issuer`, `Jwt:Audience` | `JwtTokenWithIdentity` | Who creates the token and who it is for; both are checked |
| `Jwt:AccessTokenLifetime` | `00:05:00` | 5 minutes |
| `Jwt:RefreshTokenLifetime` | `7.00:00:00` | 7 days |
| `Database:MigrateOnStartup` | `false` (`true` in Development) | Create or update the database when the app starts |
| `Seed:Admin:Email`, `Seed:Admin:Password` | – | Create an admin user if both are set |
| `Cors:AllowedOrigins` | `[]` | Websites (frontends) allowed to call the API from a browser |
| `RateLimiting:Authentication:PermitLimit` / `Window` | `10` / `00:01:00` | Requests per IP for `/api/account/*` |
| `DataProtection:KeysDirectory` | – | Folder for the keys that protect email and reset codes |

> 🔐 **Never commit real passwords or keys.** In production, use environment variables
> (for example `Jwt__SigningKey`) or a secret store. The values in `appsettings.Development.json` are for your machine only.

---

## 10. Sending emails (and SMS)

**This project does not send real emails.** It only defines what an email sender must do, in
[`IAccountEmailSender`](JwtTokenWithIdentity/Email/IAccountEmailSender.cs):

```csharp
Task SendEmailConfirmationCodeAsync(ApplicationUser user, string code, CancellationToken cancellationToken);
Task SendPasswordResetCodeAsync(ApplicationUser user, string code, CancellationToken cancellationToken);
```

- In **Development**, `LoggingAccountEmailSender` prints the codes to the console.
- In **any other environment** the app refuses to start until you add a real sender. This way an app that cannot send codes never goes live by mistake.

To send real emails, write a class that implements `IAccountEmailSender` and register it in `AddAccountEmailSender`
([`ServiceCollectionExtensions.cs`](JwtTokenWithIdentity/Infrastructure/ServiceCollectionExtensions.cs)). Nothing else changes.

| Option | When to use it |
| --- | --- |
| SMTP with [MailKit](https://github.com/jstedfast/MailKit) | Works with any mail server (Gmail, Outlook, your company). `System.Net.Mail.SmtpClient` is no longer recommended. |
| SendGrid, Amazon SES, Azure Communication Services | Real products that send many emails and need delivery reports |

💡 For local testing, [Mailpit](https://mailpit.axllent.org/) is a fake mail server with a web page where you can read the emails.

**SMS** is not included. Identity already supports phone number confirmation; you would add an SMS provider
(Twilio, a local operator, …) behind a similar interface. Do **not** use SMS for two-factor login if you can avoid it:
phone numbers can be stolen with "SIM swap" attacks. The authenticator app option in this project is safer.

---

## 11. Running the tests

```bash
dotnet test --solution JwtTokenWithIdentity.sln
```

The tests start the real API in memory with a temporary SQLite database, so you do not need SQL Server.
Test names read like sentences, for example `Reusing_a_rotated_token_revokes_the_whole_session_family`.
Reading them is a quick way to learn what the API promises.

---

## 12. Going further

### RS256 and the JWKS endpoint

By default tokens are signed with **HS256**: one secret key both **creates** and **checks** tokens.
If another service must check your tokens, it would need that secret, and could then create tokens too.

With **RS256** there are two keys: a **private key** that only this API has (to create tokens) and a
**public key** that anyone may have (to check tokens). The API publishes the public key at `/.well-known/jwks.json`.

```bash
# Create a key file
openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:2048 -out jwt-signing-key.pem
```

```json
"Jwt": { "SigningKey": "", "RsaPrivateKeyPath": "/path/to/jwt-signing-key.pem" }
```

Another service can then check tokens using only the public key:

```csharp
using var http = new HttpClient();
var keySet = new JsonWebKeySet(await http.GetStringAsync("https://your-api/.well-known/jwks.json"));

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

### Should I use this or `MapIdentityApi`?

Since .NET 8, ASP.NET Core has [`MapIdentityApi`](https://learn.microsoft.com/aspnet/core/security/authentication/identity-api-authorization),
which adds ready-made login endpoints with almost no code.

| | `MapIdentityApi` | This project |
| --- | --- | --- |
| Token type | Special format only this app can read | Standard JWT, any service can check it |
| Other services can check tokens | No | Yes |
| Cancel refresh tokens, detect stolen ones | No | Yes |
| Change claims, lifetimes, endpoints | Limited | Fully |
| Code you maintain | Almost none | You own it |

**Simple rule:** one app with its own frontend → `MapIdentityApi` is enough.
Mobile apps, several services or third parties → use JWTs like this project.

### More security notes

- Token checking only accepts the expected algorithm, so tricks like `alg: none` do not work.
- No login cookie is ever created; the API uses tokens only.
- For unknown emails the login still does the slow password check, so response time does not reveal which emails exist.
- Codes are only sent by email, never returned by the API.
- A background job deletes expired refresh tokens every day.
- Behind a reverse proxy (Nginx, IIS, a load balancer), enable *forwarded headers* so rate limiting sees the real client IP.
- Running more than one copy of the API? Store the data protection keys in a shared place (`DataProtection:KeysDirectory`).

---

## 13. Troubleshooting

| Problem | Reason and fix |
| --- | --- |
| Login returns `401` right after registering | The email is not confirmed yet. Copy the code from the console and call `confirm-email`. |
| `429 Too Many Requests` | More than 10 account requests in one minute. Wait a minute. |
| Login keeps failing with the right password | 5 wrong attempts lock the account for 15 minutes. |
| `401` on products after a few minutes | The access token expired (5 min). Call `refresh`. |
| New role does not work yet | Roles go into the token when it is created. Call `refresh` to get a token with the new role. |
| "Unable to load the SQLUserInstance.dll" | LocalDB does not run on ARM computers. Use Docker (option A) or your own SQL Server (option B). |
| "ConnectionStrings:DefaultConnection is not configured" | Set the connection string (see [Run it on your machine](#3-run-it-on-your-machine)). |
| App does not start outside Development: "No IAccountEmailSender is registered" | Add a real email sender (see [Sending emails](#10-sending-emails-and-sms)). |

---

## License

[MIT](LICENSE): free to use, change and share.
