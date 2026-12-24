# 7. Cookie login instead of JWT

## Context

The Angular app and the API are served from one address. The only client is the browser.

With JWT the browser has to keep the token somewhere. In `localStorage` any script on the page can read it, so one XSS bug gives away the login. Short-lived tokens with a refresh token fix part of that and add a second flow to build and test.

## Decision

Login sets a cookie with the ASP.NET Core cookie handler.

- The cookie is HttpOnly, so scripts can't read it.
- It is SameSite=Strict, so the browser doesn't send it with requests that start on another site.
- It is always Secure, except in Development and Demo, where the app runs over plain http.
- The API answers 401 or 403 and never redirects to a login page.

A cookie is sent by the browser on its own, so every POST, PUT, PATCH and DELETE also needs an antiforgery token. The app gets it from `GET /api/auth/antiforgery` and sends it back in the `X-XSRF-TOKEN` header. Angular does this by default for a cookie named `XSRF-TOKEN`. Without a valid token the answer is 400 with the code `antiforgery.invalid`. The token belongs to the user, so the app asks for a new one after login and logout, and after a 401, because a 401 can mean the server ended the login.

ASP.NET Core Identity is used for three things only: the password hash, finding the account by email, and the lockout. The cookie holds the user id and the role. The role comes from the user in the domain, not from Identity role tables.

The cookie lives for 8 hours and is renewed while the user works, so what it says can get old. Every request that needs a login looks the user up again. If the user is gone, inactive or has another role, the cookie is removed and the answer is 401. A role change ends the session, and the user logs in again with the new role. Endpoints that allow anonymous access skip the lookup, so the health check still answers 503 when the database is down.

I don't use `SignInManager` or the ready-made Identity endpoints. They bring registration, password reset and two-factor login, and none of that is in this app.

## What I give up

- A ready login for a mobile app or another API client. They would need a token endpoint.
- The API and the Angular app have to stay on one site. On two sites SameSite=Strict would block the cookie.
- One small query per request. It reads one row by its primary key. For a company of this size I can't measure it next to the query the request runs anyway.
- A copied cookie stays valid after logout until it expires. Logout removes the cookie from the browser, and the server keeps no list of sessions. Closing that gap needs a stored session or a stamp in the cookie that changes at logout. I accept it here, because the cookie is HttpOnly and Secure, so a script can't read it and it doesn't travel over plain http. Someone who can copy it already controls the browser. Deactivating the user ends every session at once.
- Anyone who knows an email can lock that account for 15 minutes with five wrong passwords, again and again. I keep the lockout, because without it a password can be guessed without a limit. The lock ends by itself, and the limit of 10 attempts a minute for each address slows the attack down. Stopping it needs something this app doesn't have, such as a second factor or a captcha.
