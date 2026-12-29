# Slice 61: Safe web server log and honest health check

## Goal
A personal link stays secret when something fails, and a database outage is reported by the check that watches the site from outside.

Two known defects: the link token of a failed portal request is written to logs (found in slice 52), and `/api/health` answers 200 while the database is down (GAP-50.1 of slice 50).

## Scope
- No link token or other secret in an address reaches a log of the web server or the api, and so none reaches Loki.
- `/api/health` reports whether the application can work, which includes the database.
- CI proves both on the real stack.

## Out of scope
A new API route or contract change; a migration; an access log; restarting or repairing the database automatically; a check of Gotenberg or Resend (the application works without them, and Grafana watches errors); cleaning logs on a server (none runs; see "Tokens already written").

## Acceptance Criteria

Status: **CONFIRMED** (gate policy, 2026-12-29; autonomous mode, not the human's approval).

### Logs without secrets
- **AC-61.1** Given the api is down or breaks off its answer, when a request to the candidate portal or the H&S portal fails, then the web server's log entry holds neither the link token from the address nor the one from the referring page. The rest of the address stays readable, and an id (GUID) in it stays.
- **AC-61.2** Given an address of any other form, the web server still leaves out everything after the "?" (AC-52.11), which covers the invitation and password reset tokens, and every part that has the length of a link token (40 characters or more of a token's alphabet).
- **AC-61.3** Given the database is busy (lock or statement timeout), when a portal request is answered 503, then the api's log entry names the endpoint and not the address. The same holds for every entry the api writes about a failed portal request.
- **AC-61.4** A new page or controller route whose address carries a `token` fails a test until the web server's rule covers it.

### Honest health check
- **AC-61.5** Given the database answers, `/api/health` answers 200. Given it does not answer within 3 seconds or refuses connections, it answers 503. When the database is back, it answers 200 again without a restart, at most 10 seconds later.
- **AC-61.6** The answer is one word, without an address, an error text or a version. No sign-in is needed, as before, and a signed-in browser gets the same answer.
- **AC-61.7** However often it is called, the check opens at most one database connection at a time and at most one per 10 seconds. Callers in between get the last result. The route reads nothing else from the database, also with a session cookie.
- **AC-61.8** Given the database is down, no container is restarted because of the check.
- **AC-61.9** The api logs one entry when a call finds that the database stopped answering and one when a call finds it back, not one per call. The entry names the kind of failure, without the connection's address or user.
- **AC-61.10** The outside check, the deploy job, `scripts/e2e.mjs` and CI keep using `/api/health` unchanged, and so notice a database outage.
- **AC-61.11** CI proves it on the real stack: failed portal requests with the api stopped leave no token in the web server's log; with the database stopped, `/api/health` answers 503, the api is not restarted, no container's log holds the token, and it answers 200 after the database is back.

### Gaps
- **GAP-61.1** The check answers when it is asked. Its only regular caller is the outside check (slice 50), which is off until a server runs permanently. Until then nobody is told about an outage. Already on the list for the first real server (`deploy/README.md`, "Check from outside").
- **GAP-61.2** An api that *starts* while the database is down ends, and Docker starts it again, with growing pauses, until the database is there. This was so before and has nothing to do with the check: migrations must run before the first request. The api recovers by itself, so nothing is scheduled.

## Design (Gate 1b)
No database change, no migration, no API contract change (health routes are not in `openapi.json`), no screen change, so no ERD or prototype.

- **Caddyfile**: the two log filters `request>uri` and `request>headers>Referer` get one expression that cuts (a) the part after `/onboard/`, `/hs/`, `/apply/` and `/api/public/<area>/`, (b) any run of 40 or more characters of the token alphabet (a token has 43, a GUID 36), (c) everything from the "?".
- **Api log**: `DatabaseTimeoutExceptionHandler` fell back to the request path. ASP.NET Core clears the endpoint before it calls an exception handler, so the fallback was used every time. It now reads the endpoint from `IExceptionHandlerFeature`, and never the path.
- **Health**: `/api/health` becomes a readiness check with one check, `DatabaseHealthCheck` (`CoreSuite.Api/Observability`). It opens a connection of its own as the application role, not pooled, and closes it. The result is kept for 10 seconds, counted from the start of the probe, and one probe runs at a time with a limit of 3 seconds. The slowest answer thus stays below the time limits of the callers (5 s in `e2e.mjs`, 10 s in the deploy, 15 s in the outside check). It is answered before authentication, because a session cookie is checked against the database.
- **Compose**: unchanged in behaviour. The api has no container health check, and `restart: unless-stopped` acts only when a process ends. A test keeps it so.

## Gate decisions
Gates 1a and 1b, decided by the agent (autonomous mode, `docs/rules/06-gate-decisions.md` §0). The human has approved none.

| No. | Decision | Options | Established practice | Choice | Kind |
|---|---|---|---|---|---|
| 1 | How to keep tokens out of the web server log | (a) filter the log fields; (b) drop the address from the log; (c) move the token out of the address (after a `#`, or in a header) | OWASP Logging Cheat Sheet: remove session ids and access tokens before logging | (a). (b) loses which endpoint failed. (c) breaks links already sent and changes the contract | root-cause fix for the log |
| 2 | What the filter matches | (a) known places; (b) the shape of a token; (c) both | Allow no secret by default | (c): places also catch a shortened or encoded token, shape also catches a route nobody thought of | root-cause fix |
| 3 | Meaning of `/api/health` | (a) readiness, with the database; (b) liveness only, plus a new readiness route | Liveness and readiness are different questions; dependencies belong to readiness | (a): every caller (outside check, deploy, E2E, CI) asks "does the site work". | root-cause fix |
| 4 | A separate liveness route | (a) none; (b) `/api/health/live` | Liveness drives restarts | (a): nothing in Compose asks for liveness, and a crashed process is restarted by its exit. Add it together with the first tool that needs it | YAGNI, easy to add |
| 5 | Load on the database | (a) keep the result 10 s, one probe at a time; (b) probe per call; (c) probe in the background all the time | Cache an unauthenticated health result | (a): the route is public, so (b) would let anybody open connections; (c) works when nobody asks | root-cause fix |
| 6 | Connection of the probe | (a) own, unpooled; (b) from the application's pool | Test the dependency as the application uses it | (a): a pooled connection that broke when the database restarted would report an outage that is over. It does not see an exhausted pool of the application, and reports an outage when PostgreSQL has no free connection left, which is one | easy to change |
| 7 | What the answer says | (a) one word; (b) which dependency failed | No details on a public health route | (a): the reason is in the api's log | root-cause fix |
| 8 | The framework's own health log | (a) off, one own entry per change; (b) leave it | Log state changes, not polls | (a): it writes an error for every call, and anybody can call the public route. The one check catches every failure itself, so nothing is hidden | root-cause fix |
| 9 | Links already written to logs | (a) leave them valid; (b) replace every open link | Rotate exposed secrets | (a): no server runs, so no real link was exposed. Noted for the human, with the remedy | accepted by the agent, not by the human |

The `gate-reviewer` agreed with 1 to 7, marked 9 as a topic for the human (decided by the agent in autonomous mode) and found one defect: a session cookie made the health route read the database before the check ran. Fixed, with a test. Decisions 8 and 9, GAP-61.1, GAP-61.2 and AC-61.11 come from its review.

Postponed (agreed for this run): the comparison with other products and the retrospective.

## Tokens already written
- **Web server**: Docker keeps the log with the container (at most 3 files of 10 MB, no time limit). The deploy that brings this fix replaces the `web` container, and Docker deletes the old container's log with it. Caddy's entries never go to Loki.
- **Api**: entries about a busy database went to the `api` container's log, deleted in the same way, and to Loki, which deletes them after 7 days.
- **Backups** hold no logs.
- Links that were exposed stay valid until they expire or are replaced. No server is running, so there is nothing to clean now. A local stack keeps its old entries until its containers are recreated.
