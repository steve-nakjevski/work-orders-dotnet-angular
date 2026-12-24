# 5. One folder per feature in Application

## Context

A use case has three or four small types: the request, the response, the handler and sometimes its errors. They can be grouped by kind (`Requests`, `Responses`, `Handlers`) or by feature.

## Decision

Application has one folder per feature. `Auth` holds `LoginRequest`, `LoginHandler`, `GetCurrentUserHandler`, `CurrentUserResponse`, `AuthErrors` and `ICredentialCheck`.

A handler is a plain class with one public method, `HandleAsync`. It is registered in dependency injection, and the endpoint asks for it by its type.

To follow a use case, open one folder and read it from the request to the response.

## What I give up

- No single place that lists all requests or all responses.
- A type that two features share needs a home. So far only `IAppDbContext` and `ICurrentUser` are shared, and they sit at the top of the project.
