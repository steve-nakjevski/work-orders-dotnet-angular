# API

All addresses start with `/api`. Every endpoint needs a login, except the health check, the antiforgery token and the login itself. The rules behind them are in [the specification](PROJECT.md): who may do what in section 2, the details of the API in section 6.

## Endpoints

| Method and path | Purpose |
|---|---|
| GET /api/health | Answers `Healthy` when the database answers, otherwise 503 `Unhealthy` |
| GET /api/auth/antiforgery | Sets the `XSRF-TOKEN` cookie. Send its value back in the `X-XSRF-TOKEN` header with every POST, PUT, PATCH and DELETE. |
| POST /api/auth/login | Takes `email` and `password`, sets the login cookie |
| POST /api/auth/logout | Removes the login cookie |
| GET /api/auth/me | The current user: id, name and role |
| GET /api/dashboard | Days and counts for the dashboard: open orders by status, overdue, due this week and today, done on time, completed this month and per week, open orders per technician (manager), and the five orders that need attention. A technician gets the numbers of their own orders. |
| GET /api/technicians | Active technicians (manager) |
| GET, POST /api/customers | List with `search`, `includeArchived`, `page` and `pageSize`, and create (manager) |
| GET, PUT /api/customers/{id} | Read and edit a customer (manager) |
| POST /api/customers/{id}/archive | Archive a customer (manager) |
| GET /api/work-orders | The list with filters, search, sorting and paging |
| GET /api/work-orders/export | The same list as an Excel file, up to 10,000 orders (manager) |
| GET /api/work-orders/{id} | One order with lines, totals, notes, history and the actions the current user may take |
| POST /api/work-orders | Create an order (manager) |
| PUT /api/work-orders/{id} | Edit the details and the customer (manager) |
| PUT /api/work-orders/{id}/assignee | Assign or reassign with `technicianId`, unassign with `null` (manager) |
| POST /api/work-orders/{id}/status | Takes `action` (start, waitForParts, resume, complete, reopen, close, cancel) and a `comment` where the action needs one |
| POST /api/work-orders/{id}/notes | Add a note. Needs no `version`. |
| POST /api/work-orders/{id}/lines | Add a labour or part line |
| PUT, DELETE /api/work-orders/{id}/lines/{lineId} | Edit or remove a line. DELETE takes `version` in the query string. |
| GET /api/reports/monthly?year=&month= | The monthly report, one row per technician (manager). Without year and month it is the current month. |

Every change to an order answers with the whole order, like `GET /api/work-orders/{id}`. All of them except a note send the `version` from the last answer. An old version answers 409.

Another technician's order answers 404, the same as an order that doesn't exist.

## Login limits

Five wrong passwords lock an account for 15 minutes. The login endpoint accepts 10 attempts a minute from one address. Both numbers are in the `Login` section of `appsettings.json`.

## Try it

In Development the API has a page that lists the endpoints and sends requests: http://localhost:5080/scalar. The description behind it is at http://localhost:5080/openapi/v1.json. Neither exists in other environments. How to start it is in [development.md](development.md).

The page runs on the same address as the API, so the browser sends the cookies along. To log in from the page:

1. Send `GET /api/auth/antiforgery`.
2. Open the browser's developer tools and copy the value of the `XSRF-TOKEN` cookie.
3. Send `POST /api/auth/login` with the header `X-XSRF-TOKEN` set to that value, and an email and password from the [README](../README.md#run-it).
4. Send `GET /api/auth/antiforgery` again and copy the new cookie value. The token belongs to the user, so the one from before the login is no longer accepted.

After that, GET requests work as they are. Every POST, PUT and DELETE needs the `X-XSRF-TOKEN` header with the current value.

The page writes the query parameters with a capital letter, like `PageSize`. Both spellings work.
