# Work Orders

A web app for a small repair company: managers plan repair jobs, technicians carry them out.

**[Open the demo](https://steve-nakjevski.github.io/work-orders-dotnet-angular/)**. It runs in the browser, with no password and nothing to install.

<a href="https://steve-nakjevski.github.io/work-orders-dotnet-angular/">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/images/dashboard-dark.png">
    <img src="docs/images/dashboard-light.png" alt="The dashboard of a manager: open, overdue and due orders, charts per status, week and technician, and the orders that need attention">
  </picture>
</a>

This is a sample project with invented data, not client work. It uses .NET 11, Angular 22 and PostgreSQL 18.

## What it does

- Managers create orders, assign them to technicians and follow them from new to closed.
- Technicians see only their own orders. They start and complete them, and add labour, parts and notes.
- The list has search, filters, sorting and paging. All of it is in the address, so a link shows the same list.
- When two people change the same order, the second one gets a message and overwrites nothing.
- The dashboard shows what is open, overdue and due this week, with small charts per status, week and technician. Every number opens its list. Managers also get a monthly report and an Excel export.
- It works with a keyboard and on a phone, and has a light and a dark theme.

## Run it

You need Docker.

```
git clone https://github.com/steve-nakjevski/work-orders-dotnet-angular.git
cd work-orders-dotnet-angular
docker compose up --build
```

Open http://localhost:8080 and log in. The password of both logins is `Demo-1234`.

| Email | Role |
|---|---|
| `manager@example.com` | Manager |
| `technician@example.com` | Technician |

The first start creates the tables and adds 300 sample orders. `docker compose down -v` removes the containers and the data.

To run the tests or work on the code, see [docs/development.md](docs/development.md).

## What I would look at first

- [WorkOrder.cs](src/WorkOrders.Domain/WorkOrder.cs): the status rules. `Permit` decides who may do what in which status. The buttons in the browser come from the same method.
- [MonthlyReportQuery.cs](src/WorkOrders.Infrastructure/Reports/MonthlyReportQuery.cs): the SQL of the monthly report.
- [StaleVersionTests.cs](tests/WorkOrders.Api.Tests/WorkOrders/StaleVersionTests.cs): two saves at the same moment, against a real database.
- [WorkOrderAccessTests.cs](tests/WorkOrders.Api.Tests/WorkOrders/WorkOrderAccessTests.cs): one table of endpoints, checked for no login, another technician's order and an old version.
- [docs/performance.md](docs/performance.md): the app with 50,000 orders. Every query except the Excel export takes less than 200 ms on my machine. One took 242 ms before, and the file shows what I changed.

## How it is built

One app and one database. The arrows show which project uses which.

```mermaid
flowchart LR
    Web["Angular app"] -->|"/api"| Api
    subgraph One app
        Api --> Application
        Api -.->|"only at startup"| Infrastructure
        Infrastructure --> Application
        Application --> Domain
        Infrastructure --> Domain
    end
    Infrastructure --> Db[(PostgreSQL)]
```

```
src/WorkOrders.Domain/          entities and business rules
src/WorkOrders.Application/     use cases, one folder per feature
src/WorkOrders.Infrastructure/  database, login accounts, Excel, report SQL
src/WorkOrders.Api/             endpoints, cookies, errors, startup
tests/                          unit tests, and API tests against real PostgreSQL
web/                            Angular app and the browser demo
e2e/                            Playwright tests
docs/                           specification, decisions and details
```

More details: the [specification](docs/PROJECT.md), the [API](docs/api.md), [development](docs/development.md) and [production](docs/production.md).

## Main decisions

Each file says what I decided, why, and what I give up.

- [One app, not microservices](docs/decisions/0011-why-this-is-not-microservices.md)
- [Four projects with references pointing inwards](docs/decisions/0001-clean-architecture-four-projects.md)
- [The server sends the allowed actions](docs/decisions/0003-server-sends-allowed-actions.md)
- [Cookie login instead of JWT](docs/decisions/0007-cookie-login-instead-of-jwt.md)
- [Hand-written SQL for the monthly report](docs/decisions/0009-hand-written-sql-for-the-report.md)

The others are in [docs/decisions](docs/decisions).

## What would change for a larger system

- **Search.** It reads all orders. With many more of them I would add a PostgreSQL text index.
- **Excel export.** The file is built in memory during the request, so it stops at 10,000 orders. Larger files need a background job.
- **Users.** They come from the sample data. A real company needs a page to manage them, or its own login service.
- **Customers.** When two managers edit the same customer, the last save wins. Customers would get a version like orders have.
- **Reports.** If they slow down the daily work, they are the first part I would move to a copy of the database.

## Licence

MIT. See [LICENSE](LICENSE).

The font Inter has the SIL Open Font License 1.1, in [OFL.txt](web/src/assets/fonts/OFL.txt). The icons are Material Symbols under Apache 2.0, in [LICENSE.txt](web/src/assets/icons/LICENSE.txt).
