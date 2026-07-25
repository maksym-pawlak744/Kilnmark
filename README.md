# Kilnmark

Kilnmark is an ASP.NET Core API for pottery studio kiln inventory and firing queues. Catalog kilns by room and cone rating, queue firings, and keep kiln status in sync as loads move from queued to ready.

## Stack

- .NET 10
- ASP.NET Core Minimal APIs
- Swagger UI
- In-memory store with capacity and active-firing checks
- xUnit + `WebApplicationFactory`

## Features

- Kiln catalog with size, fuel, max cone, and shelf capacity
- Status workflow: `Idle` → `Queued` → `Firing` → `Cooling` (plus `Maintenance`)
- Firings with potter, cone, shelf count, schedule date, and glaze notes
- Validation that firings fit kiln cone/shelf limits
- Only one active loading/firing/cooling job per kiln
- Filter kilns by status, size, room, or search text
- Seeded demo kilns on startup in Development

## Architecture

```
Client
  │
  ▼
Minimal API endpoints
  │
  ▼
KilnService
  │
  └── InMemoryKilnStore
        ├── kilns
        └── firings
```

## Project layout

```
kilnmark/
├── Kilnmark.slnx
├── LICENSE
├── README.md
├── src/Kilnmark.Api/
│   ├── Program.cs
│   ├── Endpoints/
│   ├── Models/
│   ├── Repositories/
│   ├── Services/
│   └── Errors/
└── tests/Kilnmark.Api.Tests/
```

## Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download)

## Setup

```bash
git clone https://github.com/<your-username>/kilnmark.git
cd kilnmark
dotnet restore
```

## Run

```bash
dotnet run --project src/Kilnmark.Api
```

- API root: http://localhost:5000/
- Health: http://localhost:5000/health
- Swagger: http://localhost:5000/swagger
- Kilns: http://localhost:5000/api/v1/kilns

## API overview

| Method | Path | Description |
|--------|------|-------------|
| `GET` | `/health` | Liveness check |
| `GET` | `/api/v1/kilns` | List kilns (`status`, `size`, `room`, `q`, `limit`, `offset`) |
| `POST` | `/api/v1/kilns` | Create a kiln |
| `GET` | `/api/v1/kilns/{id}` | Get one kiln |
| `PATCH` | `/api/v1/kilns/{id}` | Update a kiln |
| `DELETE` | `/api/v1/kilns/{id}` | Delete a kiln (+ firings) |
| `GET` | `/api/v1/kilns/{id}/firings` | List firings (`status`) |
| `POST` | `/api/v1/kilns/{id}/firings` | Queue a firing |
| `GET` | `/api/v1/kilns/{id}/firings/{firingId}` | Get one firing |
| `PATCH` | `/api/v1/kilns/{id}/firings/{firingId}` | Update firing / advance status |

### Example

```bash
# Create a kiln
curl -X POST http://localhost:5000/api/v1/kilns \
  -H "Content-Type: application/json" \
  -d "{\"code\":\"K-01\",\"studioRoom\":\"Main Bay\",\"size\":\"Medium\",\"fuel\":\"Electric\",\"maxCone\":8,\"shelfCapacity\":4}"

# Queue a firing
curl -X POST http://localhost:5000/api/v1/kilns/<kiln-id>/firings \
  -H "Content-Type: application/json" \
  -d "{\"title\":\"Celadon cups\",\"potterName\":\"Maya Chen\",\"cone\":6,\"shelfCount\":2,\"scheduledOn\":\"2026-08-10\"}"

# Start the firing
curl -X PATCH http://localhost:5000/api/v1/kilns/<kiln-id>/firings/<firing-id> \
  -H "Content-Type: application/json" \
  -d "{\"status\":\"Firing\"}"
```

## Tests

```bash
dotnet test
```

## License

MIT
