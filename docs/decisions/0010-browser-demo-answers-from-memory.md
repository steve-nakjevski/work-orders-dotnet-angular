# 10. The browser demo answers /api from memory

## Context

A visitor should be able to click through the app without installing anything. A hosted copy of the full app needs a server, a database and someone who looks after both. Static files on GitHub Pages need none of that, but they have no API.

## Decision

The Angular build has a configuration named `demo`. It starts from its own `main.ts`, which gives Angular's `HttpClient` another backend. That backend answers every `/api` request from data in memory. The pages and the services are the same files as in the normal app. Only two components are replaced: the login page, and the export button.

All of this is in `web/src/demo`. The normal build doesn't compile that folder, and a test looks at the list of files that went into it.

The demo needs a second copy of the rules, in TypeScript. These things keep it close to the real one:

- `tests/allowed-actions.json` lists the allowed actions for every status and role. A .NET test and an Angular test both check their rules against it.
- `web/src/demo/sample-data.json` is written by the real seeder. A .NET test runs the seeder and compares, so a change in the seeder fails until the file is written again.

The dates in that file belong to a fixed day. The demo moves them to today when it starts.

The files work in any folder. The base address is relative and the page address is behind a `#`, so a reload asks the server only for `index.html`. A Content-Security-Policy in the page forbids every connection, so the browser itself makes sure that nothing is sent.

## What I give up

- A new rule has to be written twice. The JSON table catches a difference in the allowed actions. The limits and the messages have their own tests in `web/src/demo`, but nothing compares those with the API.
- The export is off, because the Excel file is made on the server.
- Changes are gone after a reload. That is on purpose, and a banner says so.
