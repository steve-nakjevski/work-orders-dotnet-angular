# Work Orders

A web app for a small repair company. Managers plan repair jobs and technicians carry them out.

This is a sample project. The company, the people and all data are invented.

The full description is in [docs/PROJECT.md](docs/PROJECT.md). I build it in phases, and this file grows with them.

## What works today

Only the foundation:

- A solution with four projects (Domain, Application, Infrastructure, Api) and two test projects.
- An Angular app with one empty page.
- PostgreSQL in Docker Compose.
- A health check at `/api/health` that queries the database.
- GitHub Actions that run build, tests, lint and format checks.

There are no work orders yet.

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

The database password in `compose.yaml` is for local use only. The database port is open on 127.0.0.1 and nowhere else.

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
