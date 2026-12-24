# Work Orders

A web app for a small repair company. Managers plan repair jobs and technicians carry them out.

This is a sample project. The company, the people and all data are invented.

The full description is in [docs/PROJECT.md](docs/PROJECT.md). I build it in phases, and this file grows with them.

## What works today

- The database: tables for users, customers and work orders with their lines, notes and history.
- Sample data: 2 managers, 5 technicians, 40 customers and 300 work orders over the last 12 months.
- Login and logout with a cookie, and an endpoint that returns the current user.
- The business rules for work orders, as tested code in the Domain project.
- A health check at `/api/health` that queries the database.
- GitHub Actions that run build, tests, lint and format checks.

There are no endpoints for work orders yet, and the Angular app is one empty page.

## What you need

- .NET SDK 11
- Node 26
- Docker

## Run it

```
docker compose up -d db
dotnet run --project src/WorkOrders.Api
npm --prefix web ci
npm --prefix web start
```

The API listens on http://localhost:5080 and the Angular app on http://localhost:4200. The Angular dev server passes `/api` on to the API, so http://localhost:4200/api/health answers `Healthy`.

The first start creates the tables and adds the sample data. Both happen only in the Development and Demo environments. `docker compose down -v` removes the data, and the next start creates it again.

The database password in `compose.yaml` is for local use only. The database port is open on 127.0.0.1 and nowhere else.

## Log in

| Email | Role |
|---|---|
| `manager@example.com` | Manager |
| `technician@example.com` | Technician |

All sample logins share one password. It is the constant `DemoPassword` in [SampleDataSeeder.cs](src/WorkOrders.Infrastructure/Seeding/SampleDataSeeder.cs). The seeder refuses to run outside Development and Demo.

There is no login page yet. The endpoints are:

| Method and path | Purpose |
|---|---|
| GET /api/auth/antiforgery | Sets the `XSRF-TOKEN` cookie. Send its value back in the `X-XSRF-TOKEN` header with every POST, PUT, PATCH and DELETE. |
| POST /api/auth/login | Takes `email` and `password`, sets the login cookie |
| POST /api/auth/logout | Removes the login cookie |
| GET /api/auth/me | The current user: id, name and role |

Five wrong passwords lock an account for 15 minutes. The login endpoint accepts 10 attempts a minute from one address. Both numbers are in the `Login` section of `appsettings.json`.

## Database changes

After a change to an entity or its mapping, add a migration:

```
dotnet tool restore
dotnet ef migrations add <Name> --project src/WorkOrders.Infrastructure --startup-project src/WorkOrders.Infrastructure --output-dir Persistence/Migrations
```

In Development and Demo the app applies migrations when it starts. In every other environment it does not.

## Checks

```
dotnet build
dotnet test
dotnet format --verify-no-changes
npm --prefix web run lint
npm --prefix web run format:check
npm --prefix web test
npm --prefix web run build
```

`dotnet test` starts its own PostgreSQL in Docker, so Docker must be running.

## Decisions

I write down each decision that is not obvious in [docs/decisions](docs/decisions).

## Licence

MIT. See [LICENSE](LICENSE).
