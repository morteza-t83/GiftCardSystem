# Gift Card System

An ASP.NET Core API backed by PostgreSQL. It supports buyer accounts, Cart Checkout, simulated payments, Gift Card issuance, Receipt Confirmation, and Loyalty Accounts.

## Run locally

With the .NET 10 SDK and Docker Compose installed, run these commands from the repository root.

```sh
docker compose up -d --wait postgres mailpit
dotnet run --project src/GiftCardSystem.Api
```

The API starts at `http://localhost:5080` and applies database migrations on startup. Override the database connection with `ConnectionStrings__GiftCards`.

In Development, open [Swagger UI](http://localhost:5080/swagger) to explore the API. Run `POST /api/auth/login`, then select **Authorize** and paste the returned `accessToken` to try protected routes.

| Route | Request or result |
| --- | --- |
| `POST /api/auth/register` | Send `username`, `password`, and optional `email`. Returns 201. |
| `POST /api/auth/login` | Send `username` and `password`. Use the one-hour `accessToken` in the `Authorization: Bearer <token>` header. |
| `GET /api/me` | Returns the authenticated user's profile. |
| `PUT /api/me/email` | Send an `email` string or `{"email":null}` to remove it. Returns 204. |
| `GET /api/me/loyalty` | Returns balance, reserved points, and available points. |

Use JSON for request bodies. See the [API contract](docs/api.md) and [specification](docs/SPEC.md) for details.

## Readiness email in Mailpit

Start the API in Development and configure a test email such as `buyer@example.test` on your buyer account. Complete Checkout, select a successful simulated payment outcome, and reconcile the Payment Attempt. Once cards are issued, open the [Mailpit inbox](http://127.0.0.1:18025) and find **Your Gift Cards are ready**. The message links to the Order API, which requires the buyer's bearer token. Use Swagger to make an authenticated request to that Order.

Compose publishes the inbox on loopback port 18025 and SMTP on loopback port 11025. Mailpit captures messages locally. Leave SMTP forwarding and relaying disabled. [Mailpit Docker documentation](https://mailpit.axllent.org/docs/install/docker/)

| Application setting | Default | Purpose |
| --- | --- | --- |
| `Mailpit__SmtpHost` | `127.0.0.1` | Loopback IP address for the Mailpit SMTP listener |
| `Mailpit__SmtpPort` | `11025` | Host SMTP port published by Compose, from 1024 to 65535 |
| `Mailpit__FromAddress` | `giftcards@example.test` | Sender displayed in the captured message |
| `Mailpit__OrderBaseUrl` | `http://localhost:5080` | API origin used to build the absolute Order URL |

The SMTP adapter runs in Development. If Mailpit is unavailable, issued cards remain accessible through the Order API.

## Test

```sh
docker compose --profile test up -d --wait postgres-test mailpit
dotnet test
```

Integration tests use a separate PostgreSQL database on port 5434. Set `GIFTCARD_TEST_CONNECTION` to use another dedicated test database. The SMTP integration test uses the Compose Mailpit ports and searches the inbox for a unique test address.
