# Production

The Compose file is for a demo on one machine. For a real installation I would change these things.

## Migrations

The app doesn't change the database by itself. Build a migration bundle, one program that holds all migrations:

```
dotnet tool restore
dotnet ef migrations bundle --project src/WorkOrders.Infrastructure --startup-project src/WorkOrders.Infrastructure --self-contained --target-runtime linux-x64 --output migrate
```

Run it against the database before the new version of the app starts. It applies only the migrations the database doesn't have yet:

```
./migrate --connection "$CONNECTION_STRING"
```

The connection string comes from the environment of the release job and is not stored in the repository. The database user of the bundle may change tables. The user of the app only needs to read and write rows.

## Settings

They are set as environment variables, with `__` in place of `:`.

| Setting | Purpose |
|---|---|
| `ConnectionStrings:Default` | The database. |
| `DataProtection:KeysPath` | A folder that outlives the container. The keys in it sign the login cookie. Without it every new container logs everyone out. The keys are not encrypted there, so only the app may read the folder. |
| `ForwardedHeaders:KnownProxies` | The IP addresses of the proxy in front of the app, as `ForwardedHeaders__KnownProxies__0`. Only from these the app accepts `X-Forwarded-For` and `X-Forwarded-Proto`. Empty by default. Without it the login limit counts all users as one address, the proxy's. |
| `Company:TimeZone` | The time zone for due dates and the monthly report, as an IANA name like `Europe/Berlin`. |

## HTTPS

The app speaks HTTP on port 8080. TLS ends at the proxy, and the proxy sends the HSTS header and the redirect to HTTPS. Outside Development and Demo the cookies are always Secure, so the login works only over HTTPS.

## Headers and caching

- `index.html` is sent with `no-cache`, so a new version shows up at the next load. Files with a hash in the name are cached for a year.
- An address the server doesn't know gets `index.html` when it looks like a page. A missing file answers 404, and an unknown `/api` address answers 401 or 404 as JSON.
- Every answer has `X-Content-Type-Options: nosniff`, `Referrer-Policy: no-referrer` and `X-Frame-Options: DENY`.
- Outside Development every answer has a Content-Security-Policy: everything comes from the app's own address. Inline styles are allowed, because Angular adds component styles that way. Inline scripts are not.
