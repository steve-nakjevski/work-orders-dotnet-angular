# Work Orders

A web app for a small repair company. Managers plan repair jobs and technicians carry them out.

This is a sample project. The company, the people and all data are invented.

The full description is in [docs/PROJECT.md](docs/PROJECT.md). I build it in phases, and this file grows with them.

## What works today

- The database: tables for users, customers and work orders with their lines, notes and history.
- Sample data: 2 managers, 5 technicians, 40 customers and 300 work orders over the last 12 months.
- Login and logout with a cookie, and an endpoint that returns the current user.
- The business rules for work orders, as tested code in the Domain project.
- Endpoints for customers: list with search and paging, create, edit and archive.
- Endpoints that read work orders: the list with filters, search, sorting and paging, and the details of one order.
- Endpoints that change work orders: create, edit, assign, change the status, add notes, and add, edit and remove labour and part lines.
- A technician gets only the orders assigned to them. Another technician's order answers 404.
- Two people can't overwrite each other. A change sends the `version` it was based on, and an old one answers 409.
- An API page in Development to look at the endpoints and try them.
- A health check at `/api/health` that queries the database.
- The web app: a login page, and a layout with navigation, the name and role of the user, and Log out.
- A login that ends while you work brings you to the login page, and after the next login back to the page you were on.
- The work order list in the web app, with filters, search, sorting and paging. They live in the address, so a link, Back and reload give the same list.
- On a narrow screen the list shows cards instead of a table.
- The order details in the web app: order and customer data, labour and parts with totals, notes and history. The buttons are the actions the server allows for this order and this user.
- If someone else changed the order first, the page says so and offers Reload. It doesn't send the change again by itself.
- The form to create and edit an order in the web app. The customer is picked by typing a part of the name. An edit that someone else was faster with keeps the typed text and offers Reload.
- The customers pages in the web app, for managers: list with search and paging, create, edit and archive.
- The dashboard as the start page: open orders by status, overdue, and completed this month. Each number opens the list it counts. A technician gets the numbers of their own orders.
- The Excel export of the work order list, for managers. It takes the filters and the sort of the screen, up to 10,000 orders.
- The monthly report, for managers: per technician the completed orders, the average hours from created to completed, the late ones, and the labour and parts totals. The query is hand-written SQL.
- The whole app in Docker: one image with the API and the built Angular files, started with one command.
- Security headers with a Content-Security-Policy on every answer.
- Fast with 50,000 orders: every query of the list, the dashboard and the report takes less than 200 ms on my machine. The numbers are in [docs/performance.md](docs/performance.md).
- Playwright tests that drive the app in Docker through a real browser.
- A browser demo: the same web app as static files, with sample data in the browser and no server. Everything works except the Excel export, and changes are gone after a reload.
- GitHub Actions that run build, tests, lint, format checks and the Playwright tests.

## Run it

You need Docker.

```
docker compose up --build
```

Open http://localhost:8080 and log in with one of the logins below.

This builds one image with the API and the Angular app, starts PostgreSQL, waits until it is healthy and starts the app in the Demo environment. The first start creates the tables and adds the sample data. Both happen only in the Development and Demo environments. `docker compose down -v` removes the data, and the next start creates it again.

With `SAMPLE_ORDERS=50000` in the environment, the first start adds 50,000 orders in place of 300.

The app and the database are open on 127.0.0.1 and nowhere else. The database password in `compose.yaml` is for local use only.

## Work on it

You need .NET SDK 11, Node 26 and Docker.

```
docker compose up -d db
dotnet run --project src/WorkOrders.Api
npm --prefix web ci
npm --prefix web start
```

The API listens on http://localhost:5080 and the Angular app on http://localhost:4200. The Angular dev server passes `/api` on to the API, so http://localhost:4200/api/health answers `Healthy`.

## Log in

| Email | Role |
|---|---|
| `manager@example.com` | Manager |
| `technician@example.com` | Technician |

The password for all sample logins is `Demo-1234`. It exists only in the sample data, and the seeder refuses to run outside Development and Demo.


## Endpoints

| Method and path | Purpose |
|---|---|
| GET /api/auth/antiforgery | Sets the `XSRF-TOKEN` cookie. Send its value back in the `X-XSRF-TOKEN` header with every POST, PUT, PATCH and DELETE. |
| POST /api/auth/login | Takes `email` and `password`, sets the login cookie |
| POST /api/auth/logout | Removes the login cookie |
| GET /api/auth/me | The current user: id, name and role |
| GET /api/technicians | Active technicians (manager) |
| GET, POST /api/customers | List with `search`, `includeArchived`, `page` and `pageSize`, and create (manager) |
| GET, PUT /api/customers/{id} | Read and edit a customer (manager) |
| POST /api/customers/{id}/archive | Archive a customer (manager) |
| GET /api/work-orders | The list. Filters, sorting and paging are in section 6 of [docs/PROJECT.md](docs/PROJECT.md). |
| GET /api/work-orders/{id} | One order with lines, totals, notes, history and the actions the current user may take |
| POST /api/work-orders | Create an order (manager) |
| PUT /api/work-orders/{id} | Edit the details and the customer |
| PUT /api/work-orders/{id}/assignee | Assign or reassign with `technicianId`, unassign with `null` |
| POST /api/work-orders/{id}/status | Takes `action` (start, waitForParts, resume, complete, reopen, close, cancel) and a `comment` where the action needs one |
| POST /api/work-orders/{id}/notes | Add a note. Needs no `version`. |
| POST /api/work-orders/{id}/lines | Add a labour or part line |
| PUT, DELETE /api/work-orders/{id}/lines/{lineId} | Edit or remove a line. DELETE takes `version` in the query string. |

Every change answers with the whole order, like `GET /api/work-orders/{id}`. All changes except a note send the `version` from the last answer. Who may do what is in section 2 of [docs/PROJECT.md](docs/PROJECT.md).

Five wrong passwords lock an account for 15 minutes. The login endpoint accepts 10 attempts a minute from one address. Both numbers are in the `Login` section of `appsettings.json`.

## Try the API

In Development the API has a page that lists the endpoints and sends requests: http://localhost:5080/scalar. The description behind it is at http://localhost:5080/openapi/v1.json. Neither exists in other environments.

The page runs on the same address as the API, so the browser sends the cookies along. To log in from the page:

1. Send `GET /api/auth/antiforgery`.
2. Open the browser's developer tools and copy the value of the `XSRF-TOKEN` cookie.
3. Send `POST /api/auth/login` with the header `X-XSRF-TOKEN` set to that value, and the email and password from the table above.
4. Send `GET /api/auth/antiforgery` again and copy the new cookie value. The token belongs to the user, so the one from before the login is no longer accepted.

After that, GET requests work as they are. Every POST, PUT and DELETE needs the `X-XSRF-TOKEN` header with the current value.

The page writes the query parameters with a capital letter, like `PageSize`. Both spellings work.

## Browser demo

```
npm --prefix web run build:demo
```

The files are in `web/dist/demo/browser`. They work in any folder of any web server that sends files. Opened from the disk they don't work, because browsers don't load scripts that way.

To look at it on this machine, run `node e2e/demo/server.mjs` and open http://localhost:8082/work-orders-dotnet-angular/.

The code is in `web/src/demo`. Its sample data comes from the seeder. After a change to the seeder `DemoSampleDataTests` fails until the file is written again. Running that test with `UPDATE_DEMO_DATA=1` in the environment writes it. The reasons are in [decision 10](docs/decisions/0010-browser-demo-answers-from-memory.md).

The workflow "Publish demo" puts it on GitHub Pages. I start it by hand.

## Database changes

After a change to an entity or its mapping, add a migration:

```
dotnet tool restore
dotnet ef migrations add <Name> --project src/WorkOrders.Infrastructure --startup-project src/WorkOrders.Infrastructure --output-dir Persistence/Migrations
```

In Development and Demo the app applies migrations when it starts. In every other environment it does not.

## Production

The Compose file is for a demo on one machine. For a real installation I would change these things.

**Migrations.** The app doesn't change the database by itself. Build a migration bundle, one program that holds all migrations:

```
dotnet tool restore
dotnet ef migrations bundle --project src/WorkOrders.Infrastructure --startup-project src/WorkOrders.Infrastructure --self-contained --target-runtime linux-x64 --output migrate
```

Run it against the database before the new version of the app starts. It applies only the migrations the database doesn't have yet:

```
./migrate --connection "$CONNECTION_STRING"
```

The connection string comes from the environment of the release job and is not stored in the repository. The database user of the bundle may change tables. The user of the app only needs to read and write rows.

**Settings.** They are set as environment variables, with `__` in place of `:`.

| Setting | Purpose |
|---|---|
| `ConnectionStrings:Default` | The database. |
| `DataProtection:KeysPath` | A folder that outlives the container. The keys in it sign the login cookie. Without it every new container logs everyone out. The keys are not encrypted there, so only the app may read the folder. |
| `ForwardedHeaders:KnownProxies` | The IP addresses of the proxy in front of the app, as `ForwardedHeaders__KnownProxies__0`. Only from these the app accepts `X-Forwarded-For` and `X-Forwarded-Proto`. Empty by default. Without it the login limit counts all users as one address, the proxy's. |
| `Company:TimeZone` | The time zone for due dates and the monthly report. |

**HTTPS.** The app speaks HTTP on port 8080. TLS ends at the proxy, and the proxy sends the HSTS header and the redirect to HTTPS. Outside Development and Demo the cookies are always Secure, so the login works only over HTTPS.

## Headers and caching

- `index.html` is sent with `no-cache`, so a new version shows up at the next load. Files with a hash in the name are cached for a year.
- An address the server doesn't know gets `index.html` when it looks like a page. A missing file answers 404, and an unknown `/api` address answers 401 or 404 as JSON.
- Every answer has `X-Content-Type-Options: nosniff`, `Referrer-Policy: no-referrer` and `X-Frame-Options: DENY`.
- Outside Development every answer has a Content-Security-Policy: everything comes from the app's own address. Inline styles are allowed, because Angular adds component styles that way. Inline scripts are not.

## Checks

```
dotnet build
dotnet test
dotnet format --verify-no-changes
npm --prefix web run lint
npm --prefix web run format:check
npm --prefix web test
npm --prefix web run build
npm --prefix e2e ci
npm --prefix e2e exec playwright install chromium
npm --prefix e2e test
npm --prefix e2e run demo
```

`dotnet test` starts its own PostgreSQL in Docker, so Docker must be running.

`npm --prefix e2e test` builds the image and starts the whole app in Docker under its own project name, on port 8081 with its own database. Then it runs the Playwright tests against it and removes everything again. The database of `docker compose up` is never touched. Each test makes its own order, and an error in the browser console fails the test. The two install lines are needed once.

`npm --prefix e2e run demo` builds the browser demo and the normal app and tests the files. It needs no Docker.

## Decisions

I write down each decision that is not obvious in [docs/decisions](docs/decisions).

## Licence

MIT. See [LICENSE](LICENSE).
