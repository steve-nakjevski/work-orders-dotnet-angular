# Work Orders: project specification

## 1. Purpose

A web app for a small company that repairs household and office appliances. It replaces a shared spreadsheet and phone calls.

- **Managers** create work orders, assign them, follow progress and see monthly results.
- **Technicians** see their own jobs, update the status and record labour and parts.

This is a sample project. The company and all data are invented. It shows how a small business app is built well with .NET, Angular and PostgreSQL.

**A visitor should be able to:**
1. Understand the project from the README in two minutes.
2. Click through a live demo without installing anything.
3. Run the full app with one command.
4. Pick any use case and follow the code from request to database.

### Not included

Invoicing, taxes, more than one currency, file uploads, emails, customer login, user management screens, password reset, more than one company, a native mobile app, languages other than English, and real-time updates.

## 2. Users and permissions

There are two roles. Users come from seed data.

| Action | Manager | Technician |
|---|---|---|
| See work orders | All | Only those assigned to them |
| Create and edit work orders | Yes | No |
| Assign, reassign, unassign | Yes | No |
| Start, wait for parts, resume, complete | Yes | Own orders |
| Reopen, close, cancel | Yes | No |
| Add notes | Yes | Own orders |
| Add, edit, remove labour and parts | Yes | Own orders |
| Customers | Full access | Only name, phone and address, shown on own orders |
| Dashboard | Whole company | Own orders |
| Excel export and monthly report | Yes | No |

A technician who opens someone else's order gets **404**, so the app doesn't reveal that it exists.
A technician who calls a manager-only endpoint gets **403**.

## 3. Work order rules

### Statuses

| From | Action | To | Who | Condition |
|---|---|---|---|---|
| New | Assign | Assigned | Manager | Active technician |
| Assigned | Unassign | New | Manager | |
| Assigned | Start | In progress | Manager, assigned technician | |
| In progress | Wait for parts | Waiting for parts | Manager, assigned technician | Comment required |
| Waiting for parts | Resume | In progress | Manager, assigned technician | |
| In progress | Complete | Completed | Manager, assigned technician | At least one labour line |
| Completed | Reopen | In progress | Manager | Comment required |
| Completed | Close | Closed | Manager | |
| New, Assigned, In progress, Waiting for parts | Cancel | Cancelled | Manager | Comment required |

Any other change is rejected. **Closed** and **Cancelled** are final.

### Other rules

1. **Reassign:** a manager can change the technician while the order is Assigned, In progress or Waiting for parts. The status stays the same.
2. **Final orders are read-only:** no edits, notes, labour or parts.
3. **Order details** (title, description, appliance, priority, due date) can be edited by a manager until the order is final. The customer can be changed only while the order is New.
4. **Labour and parts** can be changed while the order is In progress or Waiting for parts. A manager can also correct them when it is Completed.
5. **Completed date:** set on Complete, cleared on Reopen.
6. **History:** every status change and assignment change is recorded with who, when, from, to and comment. History can't be edited or deleted.
7. **Overdue:** the due date is before today and the order is not Completed, Closed or Cancelled. "Today" uses the company time zone.
8. **Customers** are archived, never deleted. An archived customer can't get new orders. Existing orders stay.
9. **Two people editing:** if the order changed after it was loaded, saving returns **409**, and the page asks the user to reload. Nobody's work is overwritten silently.

## 4. Data model

| Table | Main columns |
|---|---|
| users (ASP.NET Core Identity) | id, email, display_name, role, is_active |
| customers | id, name, email, phone, address, is_archived |
| work_orders | id, number, customer_id, title, description, appliance, priority, status, assigned_technician_id, due_date, created_at, created_by, completed_at, version |
| work_order_lines | id, work_order_id, kind (Labour or Part), description, quantity, unit_price |
| work_order_notes | id, work_order_id, author_id, text, created_at |
| work_order_history | id, work_order_id, kind (StatusChanged or AssignmentChanged), from_value, to_value, comment, changed_by, changed_at |

- Order numbers come from a PostgreSQL sequence and look like `WO-000123`. Gaps are fine.
- Priorities: Low, Normal, High, Urgent.
- `version` uses PostgreSQL's `xmin` through EF Core's row version support.
- Times are stored in UTC. The due date is a date without time.
- All amounts are in EUR, without tax. Line total = quantity x unit price.
- Time zone comes from the setting `Company:TimeZone`, default `Europe/Berlin`.

### Limits

| Field | Rule |
|---|---|
| Title | 3 to 120 characters |
| Description, notes, comments | Up to 2,000 characters |
| Customer name | 2 to 120 characters |
| Quantity | More than 0, up to 1,000 |
| Unit price | 0 to 100,000 |
| Page size | Default 25, maximum 100 |

## 5. Screens

**Login.** Email and password. In the demo, two buttons: "Enter as manager" and "Enter as technician".

**Dashboard.** Open orders by status, overdue, unassigned (manager only), completed this month. Each number opens the matching filtered list.

**Work order list.** Number, title, customer, technician, priority, status, due date.
- Filters: status (several), priority, technician (manager only), customer, overdue only, created from and to, and text search in number, title and customer name.
- Sorting on number, priority, due date and created date. Paging happens on the server.
- Filters stay in the URL, so a link opens the same list.
- Managers can export the filtered list to Excel.
- On a phone, the table becomes cards.

**Work order details.** Order and customer data, labour and parts with totals, notes, and the history as a timeline. Buttons show only the actions allowed for this user now.

**Create and edit work order.** Manager only.

**Customers.** Manager only. Search, create, edit, archive, and the customer's orders.

**Monthly report.** Manager only. Choose a month and see one row per technician:
- orders completed in that month
- average time from created to completed, in hours
- completed after the due date
- labour total and parts total

Report rules: an order counts in the month of its completed date in the company time zone, with status Completed or Closed, for the technician assigned to it. Active technicians without completed orders show zeros and no average. The query is hand-written SQL. Orders with several lines must not be counted more than once.

## 6. API

All paths start with `/api`.

| Method and path | Purpose |
|---|---|
| GET /auth/antiforgery | Issue the antiforgery token (no login needed) |
| POST /auth/login | Log in (no login needed) |
| POST /auth/logout | Log out |
| GET /auth/me | Current user |
| GET /dashboard | Dashboard numbers |
| GET /work-orders | Filtered, sorted, paged list |
| POST /work-orders | Create |
| GET /work-orders/{id} | Details with `allowedActions` and `version` |
| PUT /work-orders/{id} | Edit details |
| PUT /work-orders/{id}/assignee | Assign, reassign, or unassign with null |
| POST /work-orders/{id}/status | Start, wait, resume, complete, reopen, close, cancel |
| POST /work-orders/{id}/notes | Add a note |
| POST, PUT, DELETE /work-orders/{id}/lines | Labour and parts |
| GET /work-orders/export | Excel file for the current filters |
| GET, POST /customers, GET, PUT /customers/{id} | Customers |
| POST /customers/{id}/archive | Archive |
| GET /technicians | Active technicians for filters and assignment (manager) |
| GET /reports/monthly?year=&month= | Monthly report |
| GET /health | Health check, including the database (no login needed) |

- Changes to an order or its lines send `version`. A stale version returns 409.
- Status codes: 400 invalid input, 401 not logged in, 403 wrong role, 404 not found or not yours, 409 stale version or action not allowed in this status.
- Errors use problem details with a stable `code`, for example `work_order.stale_version`.
- The OpenAPI document and an API page are available in Development.
- Excel export is limited to 10,000 rows. Above that, return 400 and ask the user to narrow the filters.

## 7. Technical decisions

Each one becomes a short file in `docs/decisions/`: context, decision, what we gave up.

| Decision | Reason | Given up |
|---|---|---|
| Clean Architecture with four projects: Domain, Application, Infrastructure, Api | Rules don't depend on the database or the web, and many .NET teams know this structure | More files and more jumping between projects. For an app this size, two projects would also be enough. |
| One app, not microservices | One small team, one database, and changes that belong in one transaction | Separate releases and scaling for each part |
| `IAppDbContext` in Application | Use cases can use EF Core queries without knowing PostgreSQL or the setup | Application knows about EF Core |
| Feature folders inside Application | The use cases of one feature are in one place | Folders by technical type |
| No repository layer or mediator | EF Core already does this job, and the app is small | Swapping the ORM easily |
| Cookie login instead of JWT | Angular and the API share one address, and JavaScript can't read an HttpOnly cookie | A ready login for mobile apps or other API users |
| Server sends allowed actions | The rules exist in one place | A slightly bigger response |
| Hand-written SQL for the report | Clearer and easier to tune than a large LINQ query | Compile-time checks, covered by integration tests |
| Tests use real PostgreSQL | An in-memory database hides real errors | Slower tests that need Docker |

### Structure

```
Api  ->  Application  ->  Domain
 |            ^             ^
 +->  Infrastructure  ------+
```

- **Domain:** entities, statuses and all rules from section 3.
- **Application:** one handler per use case, for example `AssignWorkOrder`, plus the few interfaces it needs from outside.
- **Infrastructure:** EF Core with PostgreSQL, Identity, Excel export and the report SQL.
- **Api:** endpoints, cookies, antiforgery and error responses.

### Why this is not microservices

`docs/decisions/` includes a file with this title. It answers:

1. Why one app fits here.
2. What would justify a split: separate teams, very different load, or parts that must be released or fail independently.
3. Which part would be split first, and why. Reports are the likely candidate, because they only read data and can be slightly behind.
4. What the split would cost: messaging, delayed data, more deployments and harder debugging.

### Login details

- ASP.NET Core Identity password hashing. Lockout after 5 failed attempts, and rate limiting on the login endpoint.
- Cookie: HttpOnly, SameSite=Strict, Secure outside local development.
- The API returns 401 or 403, never a redirect to a login page.
- Angular asks for a new antiforgery token at start and after login and logout, because the token belongs to the user.
- The same login error is shown for a wrong email and a wrong password.

### Running the app

- One Docker image: ASP.NET Core serves the API and the built Angular files.
- `docker compose up --build` starts PostgreSQL and the app, applies migrations and adds sample data.
- Applying migrations at startup is only for Development and Demo. The README explains using a migration bundle in production.

### Performance

- The seeder has a large option: 50,000 orders.
- With that data, check the list and report queries with `EXPLAIN (ANALYZE, BUFFERS)`.
- Add indexes only where the plan shows a need, and record the plan before and after in `docs/performance.md`, with the real numbers.

## 8. Live demo

The demo is the Angular app with sample data in the browser. It has no backend.

- A separate Angular build configuration named `demo` replaces the HTTP layer with an in-memory version of `/api`. None of this code is in the normal build.
- It needs a small copy of the status rules. This is the only allowed copy, and the file says so at the top.
- Changes disappear on refresh. A banner says: "Demo with sample data. Changes are not saved."
- Excel export is disabled, with a note that it works in the full version.
- Output is static files that can be hosted anywhere.

## 9. Sample data

- 2 managers, 5 technicians, 40 customers, 300 work orders over the last 12 months, in every status.
- Realistic repairs: washing machines, coffee machines, printers, fridges, air conditioners.
- Same data on every run (fixed random seed), with dates relative to today so the dashboard always looks alive.
- Some orders overdue, some unassigned, some without a due date, and one with a very long title.

## 10. Tests

| Level | What it covers |
|---|---|
| Domain unit tests | Every allowed status change, every rejected one, and all rules in section 3 |
| API integration tests | Main path, permissions, validation, stale version, filters and paging for each endpoint |
| Report tests | Month borders in the company time zone, reopened orders, several lines per order, technicians with no orders |
| Angular unit tests | Filters to URL and back, form validation, error states |
| Playwright | Manager creates and assigns an order. Technician starts and completes it. Manager closes it. Technician can't open another technician's order. |

There is no coverage target. Every rule in this document has a test.

## 11. Phases

Each phase is one branch and one pull request, and leaves `main` working.

| Phase | Result |
|---|---|
| 0. Foundation | Solution with the four projects and their references, Angular app, code style, database in Compose, health check, GitHub Actions running build, tests, lint and format |
| 1. Domain | Entities and all rules from section 3 with unit tests. No database yet. |
| 2. Database and login | Application and Infrastructure basics, EF Core mapping, first migration, sample data, login, logout, current user, roles |
| 3. Work order API | All work order and customer endpoints with integration tests |
| 4. Angular basics | Login, layout, navigation, work order list with filters and paging |
| 5. Angular features | Order details with actions, create and edit, customers |
| 6. Dashboard and reports | Dashboard, Excel export, monthly report |
| 7. Release | Full Compose setup, performance check, Playwright, demo build, README, decision files |

### Done means

- Build, tests, lint and format pass locally and in GitHub Actions.
- Every new endpoint has permission tests.
- I have read all the code in the pull request.
- The spec is updated if a decision changed.

## 12. README

1. One sentence about the app, then the demo link and one good screenshot.
2. "This is a sample project with invented data, not client work."
3. What it does, in five or six bullets.
4. How to run it, with the demo logins.
5. How it is built: one small diagram and the folder layout.
6. Main decisions, with links to `docs/decisions/`.
7. What would change for a larger system.
8. Licence: MIT.

Keep it to about two screens. State only what is true and measured.