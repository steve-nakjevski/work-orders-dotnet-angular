# 4. Application uses EF Core through IAppDbContext

## Context

The handlers in Application need to load and save entities. The database code lives in Infrastructure, and Application must not reference it.

The usual way out is a repository interface for each entity. In this app that would mean a `IWorkOrderRepository` with one method for each query, and behind it a class that only passes the call on to EF Core.

## Decision

Application has one interface, `IAppDbContext`. It exposes the three `DbSet`s and `SaveChangesAsync`. `AppDbContext` in Infrastructure implements it.

So Application references the `Microsoft.EntityFrameworkCore` package, and handlers write LINQ queries directly. Everything that is about PostgreSQL stays in Infrastructure: the provider, the mapping, the migrations and the hand-written SQL.

A test checks the built assemblies. Application must not use Npgsql, ASP.NET Core, Identity or ClosedXML.

## What I give up

- Application depends on EF Core. Moving to another data access library would touch every handler.
- A handler can't be tested with a fake in memory. I don't want that anyway. The tests run against a real PostgreSQL, see decision 2.
- A query is written where it is used. Two handlers that need the same filter have to share it on purpose.
