# Seat Finder

Find movie showings where the seats you actually want are still open.

Tell it your party size, preferred rows, aisle and accessibility needs, and how far you'll travel. Seat Finder searches each showing for blocks of contiguous open seats, scores them against your preferences, and ranks the showings. Planned next is an AI agent, built on the Claude API, that watches showtimes and writes up a report when a strong match appears.

**Status:** in progress. Seat search, scoring, ranked showings, and the preferences form work against mock showtimes. The results list and seat map are next, then the agent.

## Architecture

```
 Full app (runs locally)                         Live demo (static)
 ┌──────────────┐   /api   ┌──────────────────┐   ┌──────────────────────┐
 │ React + TS   │ ───────▶ │ ASP.NET Core API │   │ React build +        │
 │ (Vite)       │          │  seat search     │   │ JSON snapshot of     │
 └──────────────┘          │  scoring         │   │ ranked showings      │
                           │  distance filter │   │ (no API, no AI calls)│
                           │  agent ──▶ Claude│   └──────────────────────┘
                           └────────┬─────────┘
                                    ▼
                               PostgreSQL
```

The agent and the live demo are planned, not built yet.

## Design decisions

- **Showtime data is mocked** behind a provider interface, so a real ticketing feed could be swapped in without touching search or scoring.
- **Validation lives on the server.** Every endpoint rejects bad input with a 400 and details. The agent's tools will check the arguments they receive from the model the same way.
- **The agent will have hard limits:** capped tool calls, run time, tokens per run, and runs per day, with the cost of each run logged.
- **The public demo won't be able to spend money.** It will be a static build over a data snapshot; the agent will only run locally.

## Stack

| Layer | Tech |
|---|---|
| API | ASP.NET Core (.NET 10), EF Core |
| Database | PostgreSQL |
| Web | React, TypeScript, Vite |
| Agent (planned) | Anthropic C# SDK (Claude) |
| Tests | xUnit, `WebApplicationFactory` |

## Roadmap

- [x] API and front end skeletons with a health check
- [x] Test project
- [ ] CI
- [x] Domain model: theaters, auditoriums, seats, showings
- [x] Mock showtime provider and database
- [x] Contiguous seat search and scoring
- [x] Ranked showings endpoint with location and time filters
- [x] Preferences form
- [ ] Results list and seat map
- [ ] Agent: tools, loop, reports, and UI panel
- [ ] Static demo export and publish

## Run locally

Requires the .NET 10 SDK, Node.js, and PostgreSQL (any recent version running locally).

Point the API at your database (stored in user secrets, outside the repo), then create the tables:

```bash
dotnet user-secrets set "ConnectionStrings:SeatFinder" "Host=localhost;Port=5432;Database=seatfinder;Username=postgres;Password=<your password>" --project api/SeatFinder.Api
dotnet tool restore
dotnet ef database update --project api/SeatFinder.Api   # creates the seatfinder database if needed
```

```bash
dotnet run --project api/SeatFinder.Api    # API on http://localhost:5166
```

The tests use an in-memory database, so `dotnet test` doesn't need Postgres.

```bash
cd web
npm install
npm run dev                                # http://localhost:5173
```

## Layout

```
api/SeatFinder.Api/   ASP.NET Core Web API
web/                  React + TypeScript front end
```
