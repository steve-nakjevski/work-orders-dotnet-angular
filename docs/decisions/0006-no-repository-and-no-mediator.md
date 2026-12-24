# 6. No repository layer and no mediator

## Context

Many .NET projects put two layers between an endpoint and the database. A mediator finds the handler for a request object, and a repository hides the `DbContext`.

Both have a cost for the reader. With a mediator, "go to definition" on the endpoint ends at a `Send` call, and the handler has to be found by name. With repositories, each query is spread over an interface, a class and the handler.

## Decision

The endpoint gets the handler as a parameter and calls `HandleAsync`. The handler uses `IAppDbContext`.

Things a mediator pipeline would do are done by ASP.NET Core here: login, roles, the antiforgery check, the rate limit and the error format are middleware or endpoint settings.

The rules don't need a repository to stay in one place. They are in the entities. A handler loads an entity, calls one method on it and saves.

There is also no mapping library. A read query selects straight into the response record.

## What I give up

- No pipeline that wraps every handler. Logging or timing for each use case would be added by hand or as middleware.
- The handlers know EF Core, see decision 4.
- Every handler is registered by hand in `AddApplication`. A forgotten line fails the first test that calls the endpoint.
