# 9. Hand-written SQL for the monthly report

## Context

Everything else in this app reads the database with LINQ. The monthly report is different. For each technician it counts the completed orders of a month, averages the hours from created to completed, counts the late ones, and adds up labour and parts.

Two things make it easy to get wrong:

- An order has several lines. A join from orders to lines repeats the order once per line, and then the count and the average are too high.
- "Late" compares the day an order was completed at the company with its due date. That needs the time zone inside the query.

In LINQ this needs a group inside a group and a left join, and the C# no longer shows what SQL comes out. For a query where the SQL is the point, that is the wrong way round.

## Decision

The report is one SQL statement in `MonthlyReportQuery` in Infrastructure, behind `IMonthlyReportQuery`. The handler in Application picks the month, turns it into two points in time, and calls the query.

The statement has two named steps and a final select:

- `done`: the orders with status Completed or Closed and a completed time inside the month.
- `totals`: the lines of those orders, added up to one row per order. Each line is rounded first.
- The select starts at the users, joins both steps, and keeps active technicians and everyone with an order in `done`.

Because `totals` has one row per order, no join repeats an order.

The values go in as parameters. `SqlQuery` takes an interpolated string and turns each value in braces into a parameter, so no value is ever part of the SQL text. The time zone name is a parameter too. PostgreSQL only knows IANA names, so the app checks the setting at startup and doesn't start with another kind of name.

The month is given as two times, from and to. The query compares `completed_at` with them directly, without a function around the column, so an index on it can be used. There is no such index. With 50,000 orders the query takes 16 to 18 ms without it, as [performance.md](../performance.md) shows.

## What I give up

- The compiler doesn't check the SQL. A renamed column breaks the report at run time. The integration tests run the query against real PostgreSQL, so a broken column fails the build on the next push.
- The enum values are written as text in the SQL, like `'Completed'`. If one is renamed in C#, the SQL has to follow by hand. The tests cover each status.
- The query works only on PostgreSQL. The rest of the app is close to that already, and the tests use nothing else.
