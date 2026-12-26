# Work Orders: project specification

## 1. Purpose

A web app for a small company that repairs household and office appliances. It replaces a shared spreadsheet and phone calls.

- **Managers** create work orders, assign them, follow progress and see monthly results.
- **Technicians** see their own jobs, update the status and record labour and parts.

This is a sample project. The company and all data are invented. It shows how a small business app is built well with .NET, Angular and PostgreSQL.

**A visitor should be able to:**
1. Understand the project from the README in two minutes.
2. Click through a browser demo without installing anything.
3. Run the full app with one command.
4. Pick any use case and follow the code from request to database.

### Not included

Invoicing, taxes, more than one currency, file uploads, emails, customer login, user management screens, password reset, more than one company, a native mobile app, languages other than English, and real-time updates.

## 2. Users and permissions

There are two roles. Users come from seed data. Inactive users can't log in, and a user who becomes inactive or gets another role is logged out at the next request.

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

- A missing required comment returns **409** with code `work_order.comment_required`. A comment with only spaces counts as missing.
- Complete without a labour line returns **409** with code `work_order.labour_required`.
- An action that the role can never do, such as a technician closing an order, returns **403** with code `work_order.role_not_allowed`. The role is checked first, then the status and the assignment.
- Any other action that the status or the assignment doesn't allow returns **409** with code `work_order.action_not_allowed`.
- **Open** means New, Assigned, In progress or Waiting for parts.

### Error codes

| Code | Status | When |
|---|---|---|
| `work_order.role_not_allowed` | 403 | The role can never do this action |
| `work_order.action_not_allowed` | 409 | The status or the assignment doesn't allow this action |
| `work_order.comment_required` | 409 | The action needs a comment and it is missing or only spaces |
| `work_order.labour_required` | 409 | Complete without a labour line, or removing the last labour line of a Completed order |
| `work_order.technician_not_available` | 409 | Assign or reassign to a user who is inactive or not a technician |
| `work_order.customer_archived` | 409 | A new order for an archived customer, or changing an order to one |
| `work_order.customer_locked` | 409 | Changing the customer when the order is not New |
| `work_order.stale_version` | 409 | The order changed after it was loaded |
| `work_order.line_not_found` | 404 | The line id is not on this order |
| `request.invalid` | 400 | The request has the wrong shape or a field breaks a limit. `errors` names the fields. |
| `antiforgery.invalid` | 400 | The antiforgery token is missing or not valid |
| `auth.not_logged_in` | 401 | There is no login, or the login was ended |
| `auth.invalid_credentials` | 401 | Login with a wrong email or password, a locked account or an inactive user |
| `auth.forbidden` | 403 | The role may not use this endpoint |
| `request.not_found` | 404 | Nothing is at this address |
| `auth.too_many_attempts` | 429 | Too many login attempts from one address |
| `server.error` | 500 | Something broke. The answer gives no details. |

### Other rules

1. **Reassign:** a manager can change the technician while the order is Assigned, In progress or Waiting for parts. The status stays the same. The new technician must be active, otherwise the answer is **409**. Reassigning to the same technician succeeds, with no new version and no history row, also when that technician is no longer active.
2. **Final orders are read-only:** no edits, notes, labour or parts.
3. **Order details** (title, description, appliance, priority, due date) can be edited by a manager until the order is final. Saving the same values again succeeds with no new version. The customer can be changed only while the order is New, and not to an archived customer.
4. **Labour and parts** can be changed while the order is In progress or Waiting for parts. A manager can also correct them when it is Completed. The last labour line of a Completed order can't be removed (**409**, `work_order.labour_required`). The kind of a line can't be changed: delete it and add a new one.
5. **Completed date:** set on Complete, cleared on Reopen.
6. **History:** each of these actions writes one row with who, when, from, to and comment: create, assign, reassign, unassign, start, waitForParts, resume, complete, reopen, close, cancel. Editing details, lines or notes writes no row. History can't be edited or deleted.
7. **Overdue:** the due date is before today and the order is not Completed, Closed or Cancelled. "Today" uses the company time zone. An order that is not Completed, Closed or Cancelled is **due soon** when its due date is today or tomorrow. Due soon changes only how the date is shown.
8. **Customers** are archived, never deleted. An archived customer can't get new orders. Existing orders stay.
9. **Two people editing:** if the order changed after it was loaded, saving returns **409**, and the page asks the user to reload. Nobody's work is overwritten silently. The `version` goes up on every change to details, status, assignment or lines. Adding a note needs no version and doesn't change it.

## 4. Data model

| Table | Main columns |
|---|---|
| users | id, display_name, role, is_active |
| login accounts (ASP.NET Core Identity) | the same id as the user, email, password hash, lockout. No role tables. The standard Identity tables for claims, external logins and tokens exist and stay empty. |
| customers | id, name, email, phone, address, is_archived |
| work_orders | id, number, customer_id, title, description, appliance, priority, status, assigned_technician_id, due_date, created_at, created_by, completed_at, version |
| work_order_lines | id, work_order_id, kind (Labour or Part), description, quantity, unit_price |
| work_order_notes | id, work_order_id, author_id, text, created_at |
| work_order_history | id, work_order_id, action, from_status, to_status, from_technician_id, to_technician_id, comment, changed_by, changed_at |

- Order numbers come from a PostgreSQL sequence and look like `WO-000123`. Gaps are fine.
- Priorities: Low, Normal, High, Urgent.
- `version` is an integer and the EF Core concurrency token.
- History stores technician ids. The page shows the technician's current name. A row fills only the columns that changed. Assign fills both the status columns and the technician columns.
- Times are stored in UTC. The due date is a date without time.
- All amounts are in EUR, without tax. Line total = quantity x unit price.
- Quantity and unit price have two decimals. Each line total is rounded to two decimals, half away from zero, and then the lines are added. The app, the Excel file and the report give the same totals.
- Time zone comes from the setting `Company:TimeZone`, default `Europe/Berlin`. It must be an IANA name like that one, because the report SQL hands it to PostgreSQL. With a Windows name or an unknown name the app doesn't start, and the message names the setting.

### Limits

| Field | Rule |
|---|---|
| Title | 3 to 120 characters |
| Description, notes, comments | Up to 2,000 characters |
| Appliance | Required, 2 to 120 characters |
| Line description | Required, 2 to 200 characters |
| Customer name | 2 to 120 characters |
| Customer phone | Required, 5 to 30 characters |
| Customer email | Optional, valid format, up to 254 characters |
| Customer address | Optional, up to 300 characters |
| User display name | Up to 120 characters |
| Quantity | More than 0, up to 1,000, two decimals. More decimals return 400. |
| Unit price | 0 to 100,000, two decimals. More decimals return 400. |
| Page size | Default 25, 1 to 100. More returns 400. |
| Page | 1 to 10,000 |
| Search text | Up to 100 characters |
| Date filters | Years 2000 to 2100 |

The limits are constants in Domain. Request validation uses them. The database repeats them as column lengths and check constraints (quantity above 0, unit price 0 or more), as a safety net.

## 5. Screens

The app is called "Repair Shop" in the sidebar, on the login page and in the page titles. The menu item and the list page are called "Work orders".

**Look and layout.**
- A dark sidebar on the left has the logo, the menu, the user's name and role, the choice of the theme and Log out. The page is next to it. When the window is low, the sidebar scrolls by itself, so Log out can always be reached.
- On a phone the sidebar is a bar at the top with the logo and a "Menu" button. The bar stays at the top while the page scrolls, and a field or link that gets the focus is never hidden under it. The button opens the menu with the name, the theme and Log out. Choosing a page, Escape, the button or a tap outside the menu closes it. It also closes when the keyboard focus leaves it.
- The logo is a wrench in a teal square, next to the name "Repair Shop". It is in the sidebar and on the login page, and it is the icon of the browser tab.
- The login page has two halves from 960 px: a dark panel with the logo and one sentence about the app, and the form. On a phone it shows only the logo and the form. The start page and the "can't reach the server" page use the same frame.
- Dashboard, lists and the monthly report use up to 1600 px, order pages up to 1280 px. Forms stay narrow.
- Colors, spacing and corner sizes are CSS variables in one file, `web/src/styles/_tokens.scss`. Pages and components use the variables and have no color values of their own.
- Teal is the main color. Amber means waiting for parts, and an open order that is due today or tomorrow. Red means overdue or an error. Neither is used for anything else.
- The status label "Completed" has a check icon, so it differs from "In progress" by more than its color.
- The app has a light and a dark theme. Above Log out are three choices: System, Light and Dark. System is the default and follows the device, also when the device changes while the app is open. The login page follows the choice too.
- The browser keeps the choice in `localStorage` under `theme`. Nothing else is stored there. When the storage is blocked or holds another value, the app works and follows the system.
- A small script file in the head of the page sets the saved theme before the first paint, so a dark page doesn't start white. It is a file of the app, because the Content-Security-Policy allows no inline scripts.
- Each color in `_tokens.scss` has its light and its dark value next to each other, in the CSS function `light-dark()`. Angular Material, date fields, selects, dialogs and scrollbars follow.
- Dark is a dark blue-green, not black. Cards are a bit lighter than the page. The sidebar keeps its colors from the light theme. It is a bit lighter than the dark page and has a line at its edge. Teal is lighter, with dark text on filled buttons. Amber and red keep their meaning. Status labels and charts keep their color family.
- Text has a contrast of at least 4.5 in both themes. Field outlines, focus rings and chart parts have at least 3.
- A page that loads shows grey blocks in the shape of the page, but only when loading takes longer than 200 ms. A fast answer shows no blocks. A screen reader gets "Loading..." at once. The blocks don't move.
- An empty page has an icon, one sentence and, where it helps, one button, like "Clear filters" or "New order". When the button goes away with the click, the focus is on the heading of the page.

**Login.** Email and password. The browser demo has two buttons in their place: "Enter as manager" and "Enter as technician".

**Dashboard.** Four cards, three charts and a list. Every number opens the matching filtered list.
- It is the start page and the first item in the menu. A page that was asked for before the login still wins after it.
- Cards: open, overdue, due this week, done on time. The whole card opens the list, not only the number.
- "Open" has the number of orders that are not assigned below it. That is no separate count: a New order never has a technician, and every other open order has one, so New is that number.
- "Overdue" is red only when it is above 0. Below it is the share of the open orders.
- "Due this week": open orders with a due date from Monday to Sunday of the current week, in company time. Below it is how many are due today. An order can be in this card and in "Overdue".
- "Done on time": of the orders completed this month that have a due date, the share completed on or before that date, by the company's day. With no such orders it shows a dash. It is not a link, because no list shows a share.
- Open orders by status: one bar with a legend and the numbers.
- Completed per week: the last 8 weeks, Monday to Sunday in company time. The current week comes last and is marked as not finished. "Completed this month" is next to the title. Both count by the completed date, so an order that is Closed by now still counts.
- Open orders per technician, for managers: highest first. Everyone who holds an open order has a bar, also a technician who is not active any more. Active technicians without open orders are shown with 0. Below the chart is the number of new orders that have no technician yet.
- "Needs attention": open orders that are overdue or due in the next 7 days, the seventh day included. It shows 5 at most, oldest due date first, with "3 days late" in red, "Due today" or "Due tomorrow" in amber, or "Due in 4 days". Orders without a due date are not in it.
- A technician gets the numbers of their own orders, and no chart per technician.
- Every number is counted with the filters of the list it opens, so the number and the list total are always the same. That holds for each card, bar segment, column and technician bar.
- The day, the week and the month are the company's. The answer has the days, and the links use them. Angular doesn't work them out.
- Every value is on the page as text. Every link in a chart works with the keyboard and has a name a screen reader can read, like "Week of Dec 14: 4 completed".
- Zero is shown as zero: a status without orders stays in the legend, a week without completed orders shows 0, and an empty list says "Nothing needs attention."

**Work order list.** Number, title, customer, technician, priority, status, due date, created date.
- Every item says if the order is overdue, in `isOverdue`, and if it is due soon, in `isDueSoon`. The answer has the company's day in `today`. Angular doesn't work these out itself. It only counts the days between the two dates.
- An overdue order has "3 days late" in red at its due date. An order that is due soon has "Due today" or "Due tomorrow" in amber. These are the words of the dashboard.
- Dates are short, like "Dec 14". The year shows only when it is not the company's current year.
- A technician has a small circle with the initials next to the name, in one neutral color.
- At 1440 px most rows fit on one line. Title and customer get the room that the short columns leave.
- Filters: status (several), priority, technician (manager only), customer, overdue only, created from and to, completed from and to, due from and to, and text search in number, title and customer name.
- Date filters include both days and use the company time zone. A day runs from midnight to the next midnight at the company, which is 23 or 25 hours when the clock changes.
- A due date is a plain day, so the due filters need no time zone. An order without a due date is never in a list filtered by due date.
- A technician who sends the technician filter gets it on top of their own orders. Another technician's id gives an empty list.
- Search doesn't care about case. The number is searched as it is shown, so `WO-000123` and `123` both find it.
- Sorting on number, priority, due date and created date. Paging happens on the server. Without a sort, the newest number comes first.
- Priority sorts from Low to Urgent. Orders without a due date come last in both directions.
- Every sort ends with the order number, so orders with the same value keep their place and no order shows on two pages or on none.
- Filters stay in the URL, so a link opens the same list.
- Back and Forward also update the filter controls. Typing in the search box adds one step to the browser history, not one for every pause.
- A manager picks the customer by typing a part of the name. Archived customers are offered too, because their old orders are still in the list.
- A customer filter in the URL is always shown as a filter that can be removed, also to a technician. A list is never filtered without the user seeing it.
- A page in the URL that comes after the last page says so and offers the first page. It doesn't say that there are no orders.
- After a failed request, Retry and changing a filter load the list again.
- Managers can export the filtered list to Excel. The file has the orders of all pages, with the filters and the sort of the screen.
- Columns of the file: number, title, customer, technician, priority, status, due date, created, completed, and labour, parts and total in EUR. Dates and amounts are real dates and numbers. Times are company time, and so is the date in the file name.
- The header row is bold and stays in place, and it has a filter. No matching orders gives a file with only the header row.
- Text is always written as text. A name that starts with `=`, `+`, `-` or `@` never becomes a formula. Control characters are left out, because the file format can't hold them.
- While an export runs, a second click does nothing. A failed export shows a message and saves no file.
- On a narrow screen, below 1280 px, the table becomes cards and sorting becomes a select. The filters start closed there, unless one is set.
- The six date filters sit under "More filters", closed unless one of them is set. "Overdue only", "More filters" and "Clear filters" share one row.
- A list without rows says why, and offers one button. With filters: "No work orders match these filters." and "Clear filters". Without filters, for a manager: "There are no work orders yet." and "New order". For a technician: "No work orders are assigned to you yet.", with no button.
- A technician doesn't get the technician column, because every order in the list is their own.
- A manager who opens a link with a customer filter sees the customer's name, also when the list is empty. A technician sees "One customer".
- Known limit: dates are shown in the browser's time zone, but the date filters use the company's. For a user in another time zone, an order near midnight can show one day and be found under the next. It stays, because the company works in one time zone.

**Work order details.** Order and customer data, labour and parts with totals, notes, and the history as a timeline. A technician gets the customer's name, phone and address, but not the email. Buttons come from `allowedActions` in the response. The list depends only on status, role and assignment. So Complete is offered even without a labour line, and the server answers with a clear error.
- At the top are five steps: New, Assigned, In progress, Completed, Closed. A finished step has a check and its date. The current step stands out and has its date too. The date is the last time the order moved into that step. Resume after waiting for parts doesn't count as a new start.
- Waiting for parts is shown on the In progress step, in amber and with its name. After a reopen, In progress is the current step again, and Completed and Closed are open.
- A cancelled order shows no steps. It shows one line with the date and the comment, like "Cancelled on Dec 21, 2026".
- Below 600 px the steps are one line, like "Step 3 of 5: In progress", with a thin bar. While the order waits for parts, the line says so and the bar is amber.
- From 1280 px the page has two columns: labour, parts and notes on the left, order data, customer and history on the right. The columns don't share a height, so a long history leaves no gap on the left, and many lines leave none on the right. Below 1280 px it is one column, with order and customer first.
- The history has a small icon per action. The entries keep their order, oldest first. An entry shows the new status as a label only when its text doesn't name it already. "Cancelled" has no label, "Started" has "In progress".
- A long email breaks after the @ or at a dot, not inside a word. The customer list does the same.
- All amounts are shown in EUR.
- The list shows dates. Notes and history show the date and the time.
- After every change the page shows the order from the answer, with its new version and buttons.
- An action that needs a comment asks for it first. Close and Remove line ask "Are you sure?", because they can't be undone. The other actions are sent straight away.
- Labour, parts and the note field show only when the order allows them. An action the app doesn't know gets no button.
- If someone else changed the order in between, the page says so and offers Reload. It never sends the change again by itself, and typed text stays until the reload.
- If a change gets no answer, the page doesn't say that it failed, because it may have been saved. It says "No answer from the server. Reload to see if it was saved."
- A server error (5xx) on a change is treated the same way. The API saves first and then reads the order for the answer, so the change may be saved.
- If Reload fails, the order, the open dialog and the typed text stay, and the page says that the server still can't be reached.
- If the login ends while a dialog is open, the dialog closes and the login page shows.
- Other refusals show the server's message next to the action, and errors for a field next to that field.
- An order that is gone or not assigned to the user shows a "not found" page, also when it is reassigned while a technician has it open.
- "Back to the list" opens the list with the filters it had. Logging out forgets them.

**Create and edit work order.** Manager only.
- The list has a "New order" button. After saving, the new order opens. After an edit, the order opens again.
- The Edit button shows when `allowedActions` has `edit`. The customer can be changed when it has `changeCustomer`. Otherwise the form shows the name as text and sends the order's own customer, also when another one was picked before a Reload.
- The edit address of an order that can't be edited says so and shows no form.
- The customer is picked by typing a part of the name. Archived customers are not offered. An order whose own customer is archived can keep it.
- The edit sends the `version` the form was loaded with. With a stale version the typed text stays and the page offers Reload. After the Reload the fields the user did not touch show the saved values.

**Forms.** For the order form and the customer form.
- The first field has the focus, Enter saves and Cancel goes back without saving.
- Errors of the server show next to their field. A double click sends one request.
- A date field with only a part of the date typed says "Enter a full date." and nothing is sent. The date filters of the order list do the same.
- If a new order or a new customer gets no answer or a server error (5xx), the page says that it may have been saved, keeps the text and links to the list. A second send could create it twice, so the user checks first.
- A technician who opens the address of a form or of the customers sees the "not found" page, and no request is sent.
- Known limit: if the login ends while a form is open, the typed text is lost. The user comes back to an empty form after the next login. It stays, because the login is renewed while the user works and the forms are short.

**Customers.** Manager only. Search, create, edit, archive, and the customer's orders.
- The list is paged like the order list and sorted by name. Search looks in the name.
- Archived customers are left out unless the request has `includeArchived=true`.
- Archiving a customer twice succeeds and changes nothing.
- The customer's orders are the order list with the customer filter.
- In the web app the search, "show archived" and the page live in the address, like the filters of the order list.
- A list without rows says why, and offers one button. With a search: "No customers match this search." and "Clear search". When every customer is archived: "There are no active customers." and "Show archived". With no customers at all: "There are no customers yet." and "New customer".
- Archive asks first and says what it means: the customer can't get new orders, its orders stay, and it can't be undone. After archiving the focus is on the heading of the page.
- Save and Cancel in the customer form open the list with the search and page it had. Logging out forgets them.
- Known limit: a customer has no `version`. If two managers edit the same customer, the last save wins. It stays, because a customer changes rarely and only managers can change it.

**Monthly report.** Manager only. Choose a month and see one row per technician:
- orders completed in that month
- average time from created to completed, in hours
- completed after the due date
- labour total and parts total

Report rules: an order counts in the month of its completed date in the company time zone, with status Completed or Closed, for the technician assigned to it. Active technicians without completed orders show zeros and no average. The query is hand-written SQL. Orders with several lines must not be counted more than once. Completed after the due date means the completed date in the company time zone is after the due date. Completed on the due date is on time. An order without a due date is never late.

- Everyone with a completed order in the month has a row, also a technician who is inactive now or has another role now. No completed order is missing from the report: the rows together have as many orders as the order list with the same completed dates.
- An inactive technician without a completed order in the month has no row.
- The average is in calendar hours, nights and weekends included, rounded to one decimal by the server. Each order counts once in it, however many lines it has.
- The month runs from midnight to midnight at the company. A month with a clock change is one hour shorter or longer.
- Without `year` and `month` the answer is the current month of the company. The answer always names its year and month.
- `year` is 2000 to 2100 and `month` is 1 to 12. A value outside, or one of the two without the other, returns 400.
- A month in the future is allowed and shows zeros.
- In the web app the month lives in the address. One control changes it: an arrow, the name of the month, an arrow. A wrong month in the address counts as no month. While the report loads, the control shows the month of the address. Without one its place stays empty at the same size, so nothing jumps.
- Completed, labour and parts have a thin bar under the number, so the technicians are easy to compare. The highest value of a column fills the bar. The numbers stay as text.
- A month without completed orders says so above the table. The table stays, with the zeros.
- On a phone the table becomes one card per technician.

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
| POST /work-orders/{id}/status | start, waitForParts, resume, complete, reopen, close, cancel |
| POST /work-orders/{id}/notes | Add a note |
| POST /work-orders/{id}/lines | Add a labour or part line |
| PUT, DELETE /work-orders/{id}/lines/{lineId} | Edit or remove a line |
| GET /work-orders/export | Excel file for the current filters |
| GET, POST /customers, GET, PUT /customers/{id} | Customers |
| POST /customers/{id}/archive | Archive |
| GET /technicians | Active technicians for filters and assignment (manager) |
| GET /reports/monthly?year=&month= | Monthly report |
| GET /health | Health check, including the database (no login needed) |

- `GET /dashboard` answers with days and counts only: `today`, the open orders by status, overdue, due this week and today, done on time, completed this month and per week, the open orders per technician (`null` for a technician) and up to five orders of "Needs attention" in the shape of list items.
- Changes to an order or its lines send `version`. A stale version returns 409. DELETE sends `version` in the query string.
- Every change to an order, its lines or its notes returns the updated order details with the current `version` and `allowedActions`. Creating an order answers 201, every other change 200.
- `allowedActions` is a list of `{ action, commentRequired }`. The action names are: edit, changeCustomer, assign, reassign, unassign, start, waitForParts, resume, complete, reopen, close, cancel, addNote, editLines. `POST /work-orders/{id}/status` sends the same names.
- The customer is changed with `PUT /work-orders/{id}`. Changing it when the order is not New returns 409. The customer is checked before the details, so a refused request changes nothing.
- Every POST, PUT, PATCH and DELETE needs the antiforgery token, also login. Without a valid token the answer is 400 with code `antiforgery.invalid`.
- Status codes: 400 antiforgery or invalid input, 401 not logged in, 403 wrong role, 404 not found or not yours, 409 stale version or broken rule, 429 too many login attempts, with `Retry-After`.
- Checks run in this order: 401, 403, 400 (antiforgery and the shape of the request, before any database read), 404, 409 stale version, 409 broken rule.
- One exception: `work_order.role_not_allowed` is decided by the order itself, so the order is loaded first. A technician who tries a manager-only action on another technician's order still gets 404, not 403.
- An unknown customer or technician id in a request body returns 400, with the field in `errors`. It is checked after the 404. For a change to an order, the id is also checked after the stale version, because the 404 and the stale version come from the same step, loading the order.
- `PUT /work-orders/{id}/assignee` must send the field `technicianId`. Only a written `null` unassigns. A request without the field returns 400.
- A new order for an archived customer returns 409.
- An address that doesn't exist returns 401 without a login and 404 with one.
- Login checks run in this order: 429, 400, 401. A wrong email, a wrong password, a locked account and an inactive user get the same 401 and the same message.
- Errors use problem details with a stable `code`, for example `work_order.stale_version`.
- Invalid input returns 400 with `errors`, a list of messages for each field. A body or a value that can't be read at all, like text where a number belongs, returns 400 without that list.
- The list filters are query parameters: `status` (can repeat), `priority`, `technicianId`, `customerId`, `overdue`, `createdFrom`, `createdTo`, `completedFrom`, `completedTo`, `dueFrom`, `dueTo`, `search`, `sort` (number, priority, dueDate, createdAt), `direction` (asc, desc), `page`, `pageSize`. Names are written as in the JSON, in any case. Dates are `2026-03-29`.
- A list answers with `items`, `page`, `pageSize` and `total`. The order list also has `today`, the company's day.
- The OpenAPI document and an API page are available in Development.
- Excel export is limited to 10,000 rows. Above that, return 400 with a message that asks the user to narrow the filters. No single field is wrong, so there is no `errors` list. The orders are counted first and not loaded.

## 7. Technical decisions

Each one has a short file in `docs/decisions/`: context, decision, what we gave up.

| Decision | Reason | Given up |
|---|---|---|
| [Clean Architecture with four projects](decisions/0001-clean-architecture-four-projects.md): Domain, Application, Infrastructure, Api | Rules don't depend on the database or the web, and many .NET teams know this structure | More files and more jumping between projects. For an app this size, two projects would also be enough. |
| [One app, not microservices](decisions/0011-why-this-is-not-microservices.md) | One small team, one database, and changes that belong in one transaction | Separate releases and scaling for each part |
| [`IAppDbContext` in Application](decisions/0004-application-uses-ef-core-through-iappdbcontext.md) | Use cases can use EF Core queries without knowing PostgreSQL or the setup | Application knows about EF Core |
| [Feature folders inside Application](decisions/0005-one-folder-per-feature.md) | The use cases of one feature are in one place | Folders by technical type |
| [No repository layer or mediator](decisions/0006-no-repository-and-no-mediator.md) | EF Core already does this job, and the app is small | Swapping the ORM easily |
| [Cookie login instead of JWT](decisions/0007-cookie-login-instead-of-jwt.md) | Angular and the API share one address, and JavaScript can't read an HttpOnly cookie | A ready login for mobile apps or other API users |
| [Server sends allowed actions](decisions/0003-server-sends-allowed-actions.md) | The rules exist in one place | A slightly bigger response |
| [Hand-written SQL for the report](decisions/0009-hand-written-sql-for-the-report.md) | Clearer and easier to tune than a large LINQ query | Compile-time checks, covered by integration tests |
| [One endpoint filter validates every request](decisions/0008-one-filter-validates-requests.md) | A new endpoint can't forget the check | A small interface in Application that the filter looks for |
| [Tests use real PostgreSQL](decisions/0002-tests-use-real-postgresql.md) | An in-memory database hides real errors | Slower tests that need Docker |
| [The browser demo answers from memory](decisions/0010-browser-demo-answers-from-memory.md) | Static files need no server or database to look after | A second copy of the rules in TypeScript, checked against a shared table |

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

[The decision with this title](decisions/0011-why-this-is-not-microservices.md) answers:

1. Why one app fits here.
2. What would justify a split: separate teams, very different load, or parts that must be released or fail independently.
3. Which part would be split first, and why. Reports are the likely candidate, because they only read data and can be slightly behind.
4. What the split would cost: messaging, delayed data, more deployments and harder debugging.

### Login details

- Domain has a plain user: id, display name, role, active or not. Infrastructure has the login account with the same id. It uses ASP.NET Core Identity for email, password hash and lockout. The role claim comes from the Domain user.
- Lockout after 5 failed attempts, for 15 minutes.
- Rate limit on the login endpoint: 10 attempts per minute for each IP address, then 429.
- Both limits are settings.
- The rate limit counts by the address the request comes from. Behind a proxy that is the address of the proxy, unless the proxy is named in `ForwardedHeaders:KnownProxies`. Only then the app reads `X-Forwarded-For` and `X-Forwarded-Proto`, and only the last address, the one the proxy wrote. The list is empty by default, so a made-up header changes nothing.
- Cookie: HttpOnly, SameSite=Strict. Secure follows the request only in Development and Demo. In every other environment it is always Secure. The two antiforgery cookies follow the same rule.
- The login lasts 8 hours and is renewed while the user works. It ends after 8 hours without use.
- The API returns 401 or 403, never a redirect to a login page.
- Angular asks for a new antiforgery token at start, after login and logout, and after a 401, because the token belongs to the user. A 401 can mean the server ended the login, and the old token is refused from then on.
- A 401 from `/auth/me` at start means "not logged in". It opens the login page without a message.
- If the API can't be reached at start, Angular shows a message with a Retry button, not an empty page.
- The pages load on demand. If the file of a page can't be loaded, because a new version has replaced it or the connection is down, Angular shows "This page could not be loaded. Reload to try again." with a Reload button that loads the address the user wanted. The app never reloads by itself.
- When a login ends while the user works, Angular opens the login page once, also when several requests get a 401 at the same moment. The page says that the login has ended. After the next login the user is back on the page they were on.
- The return address after login must be inside the app. Anything else opens the start page.
- Log out lands on the login page also when the login has already ended.
- If the API answers `antiforgery.invalid`, for example after a login in another tab, Angular gets a new token and sends the request once more. Only once.
- The same login error is shown for a wrong email, a wrong password, a locked account and an inactive user.
- `is_active` and the role are checked at login and on every request that needs a login. If the user is missing, inactive or has another role than the cookie says, the cookie is removed and the answer is 401.
- Endpoints that allow anonymous access skip this check, so the health check still answers 503 when the database is down.

### Running the app

- One Docker image: ASP.NET Core serves the API and the built Angular files.
- Every address needs a login unless it says otherwise, also one that doesn't exist. The Angular files and the page addresses are the exception: a GET outside `/api` is answered before the login check. An address without a file ending gets `index.html`, so a page opens from its address. A missing file answers 404, and an unknown `/api` address answers 401 or 404 as JSON. Neither ever gets the Angular page.
- `index.html` and files without a hash in the name are sent with `no-cache`. Files with a hash in the name are cached for a year.
- Every answer has `X-Content-Type-Options`, `Referrer-Policy` and `X-Frame-Options`. Outside Development it also has a Content-Security-Policy that allows scripts, styles, images, fonts and requests from the app's own address only. Inline styles are allowed, because Angular adds the component styles that way. Inline scripts are not. Development leaves the policy out, because the API page loads its script from another host.
- The app doesn't send HSTS and doesn't redirect to HTTPS. TLS ends at the proxy in front of it, and both belong there.
- The Data Protection keys sign the login cookie. With `DataProtection:KeysPath` set they are kept in that folder, and Compose puts a volume there, so a new container doesn't log everyone out. They are not encrypted in the volume.
- The container runs as a user without root rights.
- The date filters and the overdue rule need the time zone data for `Company:TimeZone`. The app refuses to start when .NET or PostgreSQL doesn't know the zone, so a container that starts has it. The Playwright tests open the monthly report in the container.
- The container has no fonts installed. The Excel export uses fixed column widths so that it doesn't need any. A Playwright test downloads the export from the container.
- `docker compose up --build` starts PostgreSQL and the app in the Demo environment, applies migrations and adds sample data. The app waits until the database is healthy. It is on http://localhost:8080, open on 127.0.0.1 only.
- Sample data is added only when there are no users, in one transaction. The setting `SampleData:Enabled`, default true, turns it off. `SampleData:Orders`, default 300, sets the number of orders. A number below 1 stops the start.
- Applying migrations at startup is only for Development and Demo. [production.md](production.md) explains using a migration bundle in production.

### Look

- Angular Material stays and is themed. There is no second component library.
- The font is Inter, under the SIL Open Font License 1.1. The app serves the font file itself. Nothing is loaded from another host.
- The icons are Material Symbols, under Apache 2.0. They are SVG files in the repository, and the build puts them next to the app's other files.
- The charts of the dashboard are small components of my own in CSS, without a chart package. Their colors are variables in the same file as the others. Every value is also there as text.
- Angular Material gets its colors from the same CSS variables as the pages.

### Performance

- The seeder has a large option: 50,000 orders. With Compose it is `SAMPLE_ORDERS=50000` on the first start.
- Every query except the export takes less than 200 ms with that data.
- The queries are checked with `EXPLAIN (ANALYZE, BUFFERS)`. The numbers and the plans are in [performance.md](performance.md).
- An index is added only where the plan shows a need. So far none was needed.

## 8. Browser demo

The browser demo is the Angular app with sample data in the browser. It has no backend. It is not the same thing as the Demo environment, which runs the full app.

- A separate Angular build configuration named `demo` replaces the HTTP layer with an in-memory version of `/api`. None of this code is in the normal build.
- It needs a small copy of the status rules. This is the only allowed copy, and the file says so at the top. `tests/allowed-actions.json` lists status, role and allowed actions, and a .NET test and an Angular test check their rules against it.
- The answers are the same as from the real API, also the errors.
- The sample data is written by the real seeder. The dates move with today.
- Changes disappear on refresh. A banner says: "Demo with sample data. Changes are not saved." It has one link, "See the code", to the repository.
- Excel export is disabled, with a note that it works in the full version.
- Output is static files that work in any folder, also after a reload of a page address. It sends nothing to any server.
- A small Playwright smoke test runs the built files from a subfolder.
- A workflow publishes it to GitHub Pages. It is started by hand only.

## 9. Sample data

- 2 managers, 5 technicians, 40 customers, 300 work orders over the last 12 months, in every status.
- Realistic repairs: washing machines, coffee machines, printers, fridges, air conditioners.
- Same data on every run (fixed random seed), with dates relative to the day the data is created, so the dashboard looks alive. All times are between 08:00 and 18:00 company time. `docker compose down -v` removes the data, and the next start creates it again.
- The steps of one order never happen at the same moment, so its history always has the right order.
- About a quarter of the open orders are overdue, and every finished week of the dashboard has completed orders. Some orders are New with no technician yet, some have no due date, and one has a very long title.

## 10. Tests

| Level | What it covers |
|---|---|
| Domain unit tests | Every allowed status change, every rejected one, and all rules in section 3 |
| API integration tests | Main path, permissions, validation, stale version, filters and paging for each endpoint |
| Report tests | Month borders in the company time zone, reopened orders, several lines per order, technicians with no orders |
| Angular unit tests | Filters to URL and back, form validation, error states. The theme: the default, a saved choice, a wrong value in the storage and a blocked storage. |
| Playwright | Against the real app with the real API and database. Manager creates and assigns an order. Technician starts and completes it. Manager closes it. Technician can't open another technician's order. The Excel file downloads. A page opens from its address. Two numbers of the dashboard open a list with that many orders, as manager and as technician. A page with a saved dark theme is dark before Angular starts. The app follows the system until a theme is chosen. Every other test makes its own order, and any error in the browser console fails it. |
| Browser demo smoke test | The demo build runs from a subfolder. The manager sees the list and assigns an order, and the technician sees it. The numbers of the dashboard open lists with the same total. The bar of a phone stays at the top. The banner has its one link. The normal build has none of the demo code. |

There is no coverage target. Every rule in this document has a test.

## 11. Phases

All phases are done. Each one left `main` working. The larger ones have two pull requests.

| Phase | Result |
|---|---|
| 0. Foundation | Solution with the four projects and their references, two test projects, Angular app, code style, database in Compose, health check, GitHub Actions running build, tests, lint and format, LICENSE and a short README |
| 1. Domain | Entities and all rules from section 3 with unit tests. No database yet. |
| 2. Database and login | Application and Infrastructure basics, EF Core mapping, first migration, sample data, login, logout, current user, roles |
| 3. Work order API | All work order and customer endpoints and `GET /technicians`, with integration tests |
| 4. Angular basics | Login, layout, navigation, work order list with filters and paging |
| 5. Angular features | Order details with actions, create and edit, customers |
| 6. Dashboard and reports | Dashboard, Excel export, monthly report |
| 7. Release | Full Compose setup, performance check, Playwright |
| 8. Browser demo | Browser demo with a smoke test, full README, check for a public repository |
| 9a. New look | Design tokens, the font Inter, icons, logo, sidebar with a phone menu, login page, and the shared parts: buttons, cards, status labels, tables, form fields and dialogs |
| 9b. Dashboard | Number cards, charts and a "Needs attention" list, a due date filter for the list, and a phone bar that stays at the top |
| 9c-1. Other pages | Progress steps and two columns on the order page, icons in the history, initials and clearer due dates in the list, one control for the month and bars in the monthly report, loading placeholders and empty pages |
| 9c-2. Dark mode | A light and a dark theme with the choice in the sidebar, three small fixes, and a new README screenshot in both themes |

### Done means

- Build, tests, lint and format pass locally and in GitHub Actions.
- Every new endpoint has permission tests.
- The spec is updated if a decision changed.

## 12. README

1. One sentence about the app, then the link to the browser demo and one good screenshot, in light and dark.
2. "This is a sample project with invented data, not client work."
3. What it does, in five or six bullets.
4. How to run it, with the demo logins.
5. What I would look at first: four or five links into the code.
6. How it is built: one small diagram and the folder layout.
7. Main decisions, with links to `docs/decisions/`.
8. What would change for a larger system.
9. Licence: MIT, with the licences of the font and the icons.

It is about two screens long and states only what is true and measured. The endpoints, development and production have their own files: [api.md](api.md), [development.md](development.md) and [production.md](production.md).