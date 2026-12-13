# Gift Card System

An ASP.NET Core API backed by PostgreSQL. It currently supports registration, username/password login, account details, notification email, and Loyalty Account balances.

## Run locally

With the .NET 10 SDK and Docker Compose installed, run these commands from the repository root.

```sh
docker compose up -d --wait postgres
dotnet run --project src/GiftCardSystem.Api
```

The API starts at `http://localhost:5080` and applies the Identity and Loyalty migrations on startup. Override the database connection with `ConnectionStrings__GiftCards`.

In Development, open [Swagger UI](http://localhost:5080/swagger) to explore the API. Run `POST /api/auth/login`, then select **Authorize** and paste the returned `accessToken` to try protected routes.

| Route | Request or result |
| --- | --- |
| `POST /api/auth/register` | Send `username`, `password`, and optional `email`. Returns 201. |
| `POST /api/auth/login` | Send `username` and `password`. Use the one-hour `accessToken` in the `Authorization: Bearer <token>` header. |
| `GET /api/me` | Returns the authenticated user's profile. |
| `PUT /api/me/email` | Send an `email` string or `{"email":null}` to remove it. Returns 204. |
| `GET /api/me/loyalty` | Returns balance, reserved points, and available points. |

Use JSON for request bodies. See the [API contract](docs/api.md) and [specification](docs/SPEC.md) for details.

## Test

```sh
docker compose --profile test up -d --wait postgres-test
dotnet test
```

Integration tests use a separate PostgreSQL database on port 5434. Set `GIFTCARD_TEST_CONNECTION` to use another dedicated test database.
