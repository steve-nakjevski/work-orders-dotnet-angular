# 11. Why this is not microservices

## Context

The app has several parts: login, customers, work orders, the dashboard, the Excel export and the monthly report. Each could be a service of its own, with its own database and its own release. The question is whether that would help this company.

## Decision

One app with one database.

**Why one app fits.** It is small enough for one team. The parts also belong together. Creating an order checks that the customer is not archived. Completing one writes the status, the history and the new version, and all of it is saved or nothing is. In one database that is one transaction. The load is no reason to split either: with 50,000 orders every query except the Excel export takes less than 200 ms, as [performance.md](../performance.md) shows.

**What would justify a split.**

- Separate teams that wait for each other's releases.
- One part with a very different load from the rest.
- Parts that must be released or fail independently, for example an order list that has to work while the reports are down.

**What I would split first.** The reports. They only read, nothing else depends on them, and nobody minds when last month's numbers are a few minutes behind. The first step would be a read-only copy of the database for them, which needs no new service. The report is already behind one interface, `IMonthlyReportQuery`, so the rest of the app would not notice.

**What the split would cost.**

- Messaging: the orders have to tell the report service about every change, and a lost or repeated message must not make the numbers wrong.
- Delayed data: the report and the order list can disagree for a while, and users will ask why.
- More deployments: each service has its own pipeline, settings, database and backups.
- Harder debugging: one click runs through several programs, and their logs have to be put together again.

## What I give up

- Every release replaces the whole app, also for a small change to the report.
- I can run more copies of the app, but not more copies of one part.
- A mistake that takes down the process takes down everything.

The four projects keep the parts apart inside the app, so a later split starts from clear borders. See [decision 1](0001-clean-architecture-four-projects.md).
