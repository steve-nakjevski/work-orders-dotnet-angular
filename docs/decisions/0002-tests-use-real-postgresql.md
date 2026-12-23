# 2. Integration tests run against real PostgreSQL

## Context

The API tests send HTTP requests to the app and check the answers. The app needs a database for that. The choices are the EF Core in-memory provider, SQLite, or the same PostgreSQL version the app runs on.

Parts of this app depend on PostgreSQL itself: the monthly report is written in SQL, the technician limits are applied in the query, and concurrency checks and constraints behave the way PostgreSQL defines them. Another database would let tests pass that fail against the real one.

## Decision

The API tests start PostgreSQL 18 in Docker with Testcontainers. One container serves the whole test assembly, because starting one per test class would make every class wait for a new database.

The connection string of the container replaces the configured one, so the tests never touch the development database.

## What I give up

- Docker must be running to run `dotnet test`.
- The first test run downloads the PostgreSQL image, and every run waits a few seconds for the container.
- Tests share one database server, so each test has to work with data other tests left behind, or clean up after itself.
