# 1. Four projects with references pointing inwards

## Context

The app has business rules that matter: which status can follow which, who may do what, when a comment is required. I want to test these rules without a database or a web server. I also want the compiler to stop me when a rule starts to depend on the database or on HTTP.

## Decision

One deployable app, split into four projects:

- `Domain` holds the entities and the rules. It references no other project and no NuGet package.
- `Application` holds one handler per use case. It references `Domain`.
- `Infrastructure` holds the database, the login accounts, the Excel export and the report SQL. It references `Application` and `Domain`.
- `Api` holds the endpoints and the startup code. It references `Application`, and `Infrastructure` only to register services.

Tests keep this in place. One in `WorkOrders.Domain.Tests` fails when `Domain` gets a project or package reference. `ArchitectureTests` in `WorkOrders.Api.Tests` fails when a project references one it should not, when `Application` uses PostgreSQL, ASP.NET Core, Identity or Excel libraries, and when `Api` uses the database libraries directly instead of going through a handler.

I add an interface only when the implementation has to live in an outer project. Handlers are plain classes without interfaces. There is no repository layer and no mediator library.

## What I give up

- Four projects are more files than one project with folders. For an app of this size, folders would also work. But then nothing stops a wrong reference except code review.
- Handlers use EF Core through an interface in `Application`. So `Application` knows EF Core. A repository layer would hide that, but it would add a class per entity and hide what the queries do.
