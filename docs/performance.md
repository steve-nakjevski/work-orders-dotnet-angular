# Performance

I filled the database with 50,000 orders and measured the SQL that the app sends. The goal was less than 200 ms for every query except the Excel export.

One query missed the goal: page 2000 of the list, sorted by due date, with 242 ms. It takes 56 ms now. The cause was how the list query was written, and the same fix made nearly every other list request read less. I added no index.

## Machine and data

- Intel Core Ultra 7 258V with 8 cores, 32 GB of memory, NVMe SSD, Windows 11.
- Docker Desktop 29.1.2 on WSL 2, with 8 CPUs and 15 GB of memory. Other containers were running at the same time.
- PostgreSQL 18.7 with its default settings.
- 50,000 orders over 12 months, with 61,203 lines, 15,259 notes and 249,370 history entries, 40 customers and 7 users. 37,891 orders are closed and 4,969 are open.
- I measured the dashboard again after I rebuilt it. The sample data has more finished orders in the last weeks since then: 37,984 are closed and 4,511 are open.
- The table of the orders is 12 MB and its five indexes are 3.7 MB. Everything fits in memory, so these numbers are for a database that has its data in the cache.

To get the same data, in its own project next to the normal one (the first line is for Bash, in PowerShell set the three variables with `$env:` first):

```
APP_PORT=8082 DB_PORT=5434 SAMPLE_ORDERS=50000 docker compose --project-name workorders-perf up --detach --build
docker compose --project-name workorders-perf exec db psql -U workorders -d workorders -c ANALYZE
docker compose --project-name workorders-perf down --volumes
```

The app was ready 24 seconds after the containers started. The last command removes everything again.

## How I measured

I called the API and took the statements with their values from the PostgreSQL log. Each one ran seven times with `EXPLAIN (ANALYZE, BUFFERS)`, after `ANALYZE`. The numbers are the middle value of the execution time in milliseconds. A block is 8 kB that PostgreSQL reads. HTTP is the middle value of seven whole requests, login check included.

Differences of a few milliseconds between two runs are noise. Queries I didn't change show how large it is.

## The list

Every list request runs two queries: one counts the orders, the other reads the 25 rows of the page.

| Request | Count before | Count after | Rows before | Rows after | Blocks before | Blocks after | HTTP before | HTTP after |
|---|--:|--:|--:|--:|--:|--:|--:|--:|
| List, no filter | 3.4 | 3.7 | 4.0 | 0.1 | 1,579 | 94 | 10 | 8 |
| Sort by number, up | 3.5 | 3.6 | 4.2 | 0.1 | 1,565 | 80 | 10 | 8 |
| Sort by priority, up | 3.4 | 3.6 | 16.9 | 16.0 | 3,074 | 1,589 | 26 | 21 |
| Sort by priority, down | 3.3 | 3.6 | 17.9 | 16.4 | 3,074 | 1,589 | 22 | 28 |
| Sort by due date, up | 3.4 | 3.7 | 16.3 | 11.9 | 3,074 | 1,638 | 21 | 17 |
| Sort by due date, down | 3.4 | 3.4 | 18.6 | 13.5 | 3,074 | 1,638 | 23 | 24 |
| Sort by created, up | 3.7 | 3.4 | 14.9 | 11.0 | 3,074 | 1,589 | 20 | 18 |
| Sort by created, down | 3.5 | 3.5 | 17.0 | 19.7 | 3,074 | 1,589 | 20 | 19 |
| Page 2000 | 3.4 | 3.4 | **152.3** | **9.4** | 124,086 | 22,651 | 151 | 14 |
| Page 2000, sorted by due date | 3.3 | 3.5 | **241.6** | **56.1** | 103,077 | 1,638 | 228 | 46 |
| Status New | 3.3 | 3.1 | 4.2 | 0.1 | 1,597 | 112 | 12 | 11 |
| Status Closed | 8.3 | 5.7 | 4.4 | 0.5 | 3,378 | 1,893 | 13 | 10 |
| The four open statuses | 4.0 | 4.1 | 4.0 | 0.1 | 1,579 | 94 | 13 | 9 |
| Priority Urgent | 3.8 | 3.9 | 4.3 | 0.1 | 1,606 | 121 | 14 | 8 |
| One technician | 0.7 | 0.7 | 4.0 | 0.1 | 1,623 | 138 | 9 | 5 |
| One customer | 0.1 | 0.1 | 4.1 | 0.3 | 2,094 | 609 | 12 | 6 |
| Overdue | 4.0 | 3.9 | 4.8 | 0.1 | 1,679 | 194 | 16 | 9 |
| Overdue, sorted by due date | 3.8 | 4.1 | 8.3 | 4.6 | 3,074 | 1,638 | 21 | 18 |
| Created in one month | 3.1 | 3.2 | 10.0 | 3.3 | 13,879 | 12,394 | 16 | 11 |
| Completed in one month | 3.2 | 3.4 | 7.3 | 3.6 | 14,098 | 12,613 | 16 | 12 |
| Search a title, many hits | 19.3 | 20.1 | 4.3 | 0.2 | 1,603 | 118 | 29 | 26 |
| Search a title, one hit | 20.1 | 21.6 | 29.0 | 27.6 | 24,089 | 22,580 | 55 | 54 |
| Search a customer | 21.1 | 22.9 | 4.6 | 0.7 | 2,095 | 610 | 31 | 32 |
| Search a number | 22.0 | 29.5 | 27.5 | 27.5 | 24,089 | 22,580 | 54 | 52 |
| Search, no hit | 21.5 | 21.0 | 23.6 | 25.0 | 22,575 | 22,575 | 48 | 51 |
| As technician: list | 0.7 | 0.7 | 4.2 | 0.1 | 1,623 | 138 | 9 | 5 |
| As technician: overdue | 1.8 | 1.9 | 4.2 | 0.2 | 2,193 | 708 | 11 | 8 |
| As technician: search | 4.7 | 4.9 | 4.4 | 0.3 | 2,019 | 534 | 16 | 10 |

I compared the full responses before and after the change. They are the same for every request in the two tables, and the Excel file has the same rows.

## Dashboard, report and details

The report, the details and the customers are as before. The dashboard has charts now and sends more queries than the six counts it had. They all stay far below the goal, so I added no index for it.

| Request | Queries | Slowest query, first run | Slowest query, second run | HTTP, first run | HTTP, second run |
|---|--:|--:|--:|--:|--:|
| Dashboard | 9 | 5.3 | 5.5 | 41 | 44 |
| Dashboard as technician | 7 | 2.2 | 3.0 | 18 | 21 |
| Monthly report | 1 | 16.4 | 18.3 | 25 | 21 |
| Order details | 6 | under 0.1 | under 0.1 | 6 | 6 |
| Customer list | 2 | under 0.1 | under 0.1 | 4 | 4 |

## What was wrong with the list

The query looked up the customer name and the technician name with a subquery for each row. PostgreSQL skips the rows before the page only at the end, so for page 2000 it looked up both names 50,000 times and then threw away all but 25 rows. This is the plan of one run before the change, shortened:

```
Limit  (actual time=254.922..255.047 rows=25)
  Buffers: shared hit=103077
  ->  Gather Merge  (rows=50000)
        ->  Sort  (rows=25000 loops=2)
              Sort Method: external merge  Disk: 6536kB
              ->  Parallel Seq Scan on work_orders
        SubPlan 1
          ->  Seq Scan on customers  (loops=50000)
        SubPlan 2
          ->  Seq Scan on users  (loops=50000)
        SubPlan 4
          ->  Seq Scan on work_orders  (rows=1212, removed by filter: 48788)
JIT:  Total 147.561 ms
Execution Time: 267.108 ms
```

The high estimated cost also made PostgreSQL compile the query first (JIT). It reports 148 ms for that, added up over its two processes.

SubPlan 4 answers whether an order is overdue. It read the whole table to answer that for 25 rows, on every page, also the first one. That is why the plain list took 4 ms.

Now the query takes the page first and joins the names to these 25 rows. One run after the change:

```
Nested Loop Left Join  (actual time=43.846..43.921 rows=25)
  Buffers: shared hit=1649
  ->  Nested Loop  (rows=25)
        ->  Limit  (rows=25)
              ->  Sort  (rows=50000)
                    Sort Method: external merge  Disk: 6368kB
                    ->  Seq Scan on work_orders
        ->  Index Scan using pk_customers  (loops=25)
  ->  Seq Scan on users  (loops=1)
  SubPlan 1
    ->  Index Scan using pk_work_orders  (loops=25)
Execution Time: 45.001 ms
```

What is left is the sort of 50,000 orders. The rule for overdue is still the one in the domain, but PostgreSQL now checks it through the primary key for the 25 orders of the page.

## Excel export

9,936 orders with 8,089 lines, close to the limit of 10,000. I didn't change the export.

| | First run | Second run |
|---|--:|--:|
| Count | 3.5 ms | 3.5 ms |
| Orders | 7.6 ms | 7.5 ms |
| Lines | 12.9 ms | 13.3 ms |
| Whole request, middle of seven | 279 ms | 355 ms |
| First export after a start of the app | 1.6 to 1.8 s | 1.7 to 1.8 s |
| Memory of the container before the first export | 77 to 82 MB | 77 to 82 MB |
| Highest memory during the first export | 165 to 168 MB | 165 to 166 MB |
| Highest memory after nine exports in a row | 266 MB | 239 MB |

The file is 587 kB. The three queries take about 24 ms together. Most of the time goes into building the file. One export needs 80 to 90 MB, because the whole file is built in memory. The limit of 10,000 orders keeps that in bounds.

## What I decided not to do

**An index for the due date.** I tried one on `(due_date IS NULL, due_date, number)`, which matches the sort exactly.

| | Without | With |
|---|--:|--:|
| Sort by due date, up | 11.7 ms | 0.2 ms |
| Page 2000, sorted by due date | 44.1 ms | 11.3 ms |
| Overdue, sorted by due date | 5.2 ms | 7.3 ms |
| Insert 1,000 orders in one statement | 84.2 ms | 81.2 ms |

PostgreSQL uses it. It is 1,552 kB, and the cost of saving orders is smaller than the noise in this test, where all new orders had the same due date. I removed it, because the queries are far below the goal without it, it makes the overdue list slightly slower, and it serves only one sort in one direction: orders without a date come last both ways, so the other direction needs a second index. If the table grows, this is the first index I would add.

**Indexes for status, priority and the dates.** The queries that filter or sort by them take 20 ms or less. I didn't try these indexes.

**An index for the search.** The search looks for a text anywhere in the title, the customer name or the number. A normal index can't help with that. PostgreSQL has the extension `pg_trgm` for it. The slowest search query takes 30 ms, so I didn't add or try it.

**Paging without skipping rows.** The list could continue after the last order it showed. Then late pages would cost the same as the first. But the list has page numbers and a total, and both would go.

**Fewer queries for the dashboard.** One count per number would be about 24 queries. The charts read their numbers in groups instead, one query for all statuses and one for all weeks and the month. The three counts on the cards could be one query too. The slowest query takes about 5 ms, so I kept them apart.

## What is still slow

- The search reads all orders, twice when there are few hits: once for the count and once for the rows. That is about 50 ms per request, and it grows with the number of orders.
- Page 2000 sorted by due date still sorts the whole table, and the sort doesn't fit in the 4 MB that PostgreSQL gives it by default, so it goes to disk.
- The first export after a start of the app takes almost 2 seconds.
