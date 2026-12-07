# ADR 0001: Live notifications stay on Server-Sent Events, no SignalR

- Status: accepted
- Date: 2026-12-07

## Context

The week task was "SignalR for notifications: first check whether it is really needed". The rule of thumb in the task: if new messages and offers only reach the page by polling, SignalR makes sense; if the notifications are only informative, polling is enough.

What the code already had when we checked (main at `61ff869`):

| What happens | How the other member finds out | Delay |
| --- | --- | --- |
| A new message | `EfUnitOfWork` publishes `message` on `GET /api/v1/members/me/events` (SSE) after the save | at once |
| A new offer, counter-offer, accepted or rejected offer | the slice adds a `Notification` row; `EfUnitOfWork` publishes `notification` | at once |
| Reservation, sale, expired reservation, expired listing, review, cancelled reservation | the same `Notification` row, also from the background services (`ReservationExpiryService`, `ListingExpiryService`), which commit through the same `EfUnitOfWork` | at once |
| A conversation read in another tab | `read` event | at once |
| An Admin suspends the member | `ILiveEvents.Disconnect` ends the stream, a reconnect gets 401 | at once |

So nothing that a member waits for is polled. The only polling left is a fallback: the conversation page asks every 5 s **only while the stream is not connected**, and the badges ask again on navigation at most once a minute. (The Admin page of a retraining run polls every 3 s while the run is open; it is one Admin watching a job, not a notification.)

The parts the task lists for SignalR are already there in the SSE version:

| SignalR would give | What we have |
| --- | --- |
| a hub | `StreamMyEventsEndpoint` + `ILiveEvents` / `InMemoryLiveEvents`, one channel per open tab |
| reconnect | `LiveEventsProvider` reconnects after 2 s, doubling up to 30 s; a ping every 25 s keeps Render's proxy from closing an idle connection |
| auth on the token | the stream is a normal authorized GET with the `Authorization` header (read with `fetch`, not `EventSource`, so the token never goes in the URL); an expired token is refreshed before reconnecting |

## Decision

We do **not** add SignalR. Live notifications stay on Server-Sent Events.

- The data only goes one way, server to browser. Everything the browser sends (a message, an offer) already goes through the normal endpoints, which validate it, save it and log it. SignalR's main gain over SSE is the browser-to-server direction, which we would not use.
- SSE is plain HTTP: the same authentication, CORS, logs and proxy as the rest of the API. ASP.NET Core has it built in (`TypedResults.ServerSentEvents`), so there is no new package on the server and no `@microsoft/signalr` client in the frontend.
- A WebSocket on Render has the same limits as our stream: one instance, the connection drops at each deploy or cold start. SignalR would not remove any of them, and scaling out would need a backplane (Redis) just like our in-memory channels would need a shared broker.
- Render serves the site over HTTP/2 (checked: ALPN answers `h2`), so the browser's limit of 6 connections per host for HTTP/1.1 does not apply; many open tabs share one connection.
- Rewriting a working, tested part (13 integration tests on the stream, the suspension tests, the e2e messaging test) would add risk in the last week and give the user nothing new.

## What was missing, and fixed with this decision

An event is only sent to the connections open at that moment. When the stream was down (network drop, laptop asleep, a proxy closing it, or the up to 30 s the browser waits before reconnecting after a deploy), a message or notification sent meanwhile was lost, and the badges stayed wrong until the next navigation (at most once a minute) or the next event. SignalR would lose it the same way: it does not replay missed messages either.

Fix (frontend only): when the stream opens **again** after it closed, `LiveEventsProvider` sends a `reconnected` event to the pages (it never comes from the API). The notifications badge, the unread-messages badge, the notifications page and the messages list then load again; the conversation page already loaded again when `connected` changed. Not sent on the first connection, where every page loads anyway.

## When to revisit

- The app needs the browser to send many small things fast (typing indicators, live presence): then a two-way channel (SignalR) pays off.
- The API runs on more than one instance: `InMemoryLiveEvents` must be replaced by a shared broker (Postgres `LISTEN/NOTIFY` or Redis) whatever the transport.
- Events must reach a closed tab: that is Web Push (another task this week), not SignalR.
