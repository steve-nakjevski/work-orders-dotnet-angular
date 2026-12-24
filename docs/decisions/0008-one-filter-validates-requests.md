# 8. One endpoint filter validates every request

## Context

Every request has limits: a title has 3 to 120 characters, a page size is 1 to 100. A request that breaks one gets a 400 that names the field, before anything reads the database.

Login was the first endpoint, and it called `request.Validate()` in its first line. That works for one endpoint. This app gets about twenty. If one of them forgets that line, a request without checks reaches the entities, and no compiler or test for the other endpoints notices.

## Decision

A request with rules implements `IValidatedRequest`, which has one method, `Validate()`. It returns the errors by field. The rules are plain C# in the request record, written with a small helper class, `Rules`, and the limits come from `Limits` in Domain.

One endpoint filter sits on the `/api` group. It looks at the arguments of the endpoint, and if one is an `IValidatedRequest` with errors, it answers 400. Endpoints and handlers never call `Validate()`.

The filter runs after the checks for login, role and antiforgery token, so the order of the status codes stays 401, 403, 400.

Query strings go the same way. The filters of a list are one record with `[AsParameters]`, and the filter sees that record too.

I looked at two other ways:

- Data annotation attributes with the built-in validation. Rules like "two decimals" or "not only spaces" need custom attributes, and the rule is then far from the request.
- A validation library. It is one more package for something that about 140 lines do here: about a hundred in `Rules`, the rest in the filter and the interface.

## What I give up

- `IValidatedRequest` is an interface with many implementations in the same project. Everywhere else in this code an interface exists only when the implementation lives in an outer project.
- A request that forgets to implement the interface is not validated. That is one place to forget instead of two, and a test with an invalid value for each endpoint catches it.
- The messages are fixed English text. Translating them would need another step.
