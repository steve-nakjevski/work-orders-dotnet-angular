# Development

You need .NET SDK 11, Node 26 and Docker. All commands run in the root folder of the repository.

## Start it

Install the packages of the web app once:

```
npm --prefix web ci
```

Then start the database and the API:

```
docker compose up -d db
dotnet run --project src/WorkOrders.Api
```

And in a second terminal the Angular app:

```
npm --prefix web start
```

Open http://localhost:4200 and use the logins from the [README](../README.md#run-it). The API listens on http://localhost:5080. The Angular dev server passes `/api` on to it, so http://localhost:4200/api/health answers `Healthy`.

This uses the same database as `docker compose up --build`.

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

The Playwright tests need two installs, once:

```
npm --prefix e2e ci
npm --prefix e2e exec playwright install chromium
```

Then:

```
npm --prefix e2e test
npm --prefix e2e run demo
```

- `npm --prefix e2e test` builds the image and starts the whole app in Docker under its own project name, on port 8081 with its own database on port 5433. Then it runs the tests and removes everything again. It never touches the database of `docker compose up`. Each test makes its own order, and an error in the browser console fails the test.
- `npm --prefix e2e run demo` builds the browser demo and the normal app and tests the files. It needs no Docker.

GitHub Actions runs all of this for every pull request.

## Sample data

In Development and Demo the first start adds 2 managers, 5 technicians, 40 customers and 300 orders over the last 12 months. In every other environment the seeder refuses to run.

`docker compose down -v` removes the data, and the next start creates it again. With `SAMPLE_ORDERS=50000` in the environment, the first start of `docker compose up` adds 50,000 orders in place of 300. `APP_PORT` and `DB_PORT` change the ports 8080 and 5432.

Every sample login has the password `Demo-1234`. It exists only in the sample data. The app and the database are open on 127.0.0.1 and nowhere else, and the database password in `compose.yaml` is for local use only.

## Database changes

After a change to an entity or its mapping, add a migration:

```
dotnet tool restore
dotnet ef migrations add <Name> --project src/WorkOrders.Infrastructure --startup-project src/WorkOrders.Infrastructure --output-dir Persistence/Migrations
```

In Development and Demo the app applies migrations when it starts. In every other environment it does not, see [production.md](production.md).

## Browser demo

The demo is the same Angular app with sample data in the browser and no server. Everything works except the Excel export, and changes are gone after a reload. The code is in `web/src/demo`, the reasons are in [decision 10](decisions/0010-browser-demo-answers-from-memory.md).

```
npm --prefix web run build:demo
node e2e/demo/server.mjs
```

Open http://localhost:8082/work-orders-dotnet-angular/.

The files are in `web/dist/demo/browser`. They work in any folder of any web server that sends files. Opened from the disk they don't work, because browsers don't load scripts that way.

The sample data of the demo comes from the seeder. After a change to the seeder, `DemoSampleDataTests` fails until the file is written again. Running that test with `UPDATE_DEMO_DATA=1` in the environment writes it.

The workflow "Publish demo" puts the demo on GitHub Pages. I start it by hand.
