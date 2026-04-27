# SentinelPay — Transaction Monitoring API

SentinelPay is a real-time fraud detection REST API built with ASP.NET Core 9. It ingests bank transactions, calculates a composite fraud risk score using Z-score anomaly detection combined with velocity checks, country-of-origin flags, and unusual-hour detection, then automatically generates alerts for suspicious activity via a background monitoring service. Analysts can review and resolve alerts through JWT-protected endpoints, while a Swagger UI provides an interactive console for integration and testing.

---

## Architecture

```
┌──────────────────────────────────────────────────────────┐
│                        Clients                           │
│           (Mobile App / Web / Analyst Dashboard)         │
└───────────────────────┬──────────────────────────────────┘
                        │ HTTP/HTTPS
                        ▼
┌──────────────────────────────────────────────────────────┐
│                  SentinelPay.Api                         │
│                                                          │
│  ┌─────────────┐  ┌─────────────┐  ┌─────────────────┐  │
│  │Transactions │  │   Alerts    │  │      Auth       │  │
│  │ Controller  │  │ Controller  │  │   Controller    │  │
│  └──────┬──────┘  └──────┬──────┘  └────────┬────────┘  │
│         │                │                   │ JWT       │
│         ▼                ▼                   ▼           │
│  ┌─────────────────────────────────────────────────────┐ │
│  │               Application Services                  │ │
│  │  ┌──────────────────┐  ┌───────────────────────┐   │ │
│  │  │ FraudScorerService│  │  UserStatsService     │   │ │
│  │  │ (Z-score, velocity│  │  (Welford's algorithm)│   │ │
│  │  │  country, hour)   │  │                       │   │ │
│  │  └──────────────────┘  └───────────────────────┘   │ │
│  └─────────────────────────────────────────────────────┘ │
│                           │                              │
│  ┌─────────────────────────────────────────────────────┐ │
│  │         TransactionMonitor (IHostedService)         │ │
│  │   Runs every 60s · Queries unreviewed transactions  │ │
│  │   Calls FraudScorer · Creates Alerts (score > 0.5)  │ │
│  └─────────────────────────────────────────────────────┘ │
│                           │                              │
│  ┌─────────────────────────────────────────────────────┐ │
│  │              AppDbContext (EF Core 9)                │ │
│  │       Transactions │ UserStats │ Alerts              │ │
│  └─────────────────────────────────────────────────────┘ │
└──────────────────────────┬───────────────────────────────┘
                           │
                           ▼
              ┌────────────────────────┐
              │    MySQL 8.x Database  │
              │     (Pomelo driver)    │
              └────────────────────────┘
```

---

## How to Run Locally

### Prerequisites

- [.NET 9 SDK](https://dotnet.microsoft.com/download)
- MySQL 8.x running locally (or via Docker)

### 1. Configure the database

Edit `SentinelPay.Api/appsettings.json` (or use user-secrets):

```json
"ConnectionStrings": {
  "DefaultConnection": "Server=localhost;Port=3306;Database=sentinelpay;User Id=root;Password=YOUR_PASSWORD;"
}
```

### 2. Apply migrations

```bash
cd SentinelPay.Api
dotnet ef database update
```

### 3. Run the API

```bash
cd SentinelPay.Api
dotnet run
```

Swagger UI is available at **http://localhost:5000** (or whichever port is shown in terminal).

### 4. Run unit tests

```bash
cd SentinelPay.Tests
dotnet test
```

### 5. Quick demo via curl

```bash
# Authenticate
TOKEN=$(curl -s -X POST http://localhost:5000/api/auth/login \
  -H "Content-Type: application/json" \
  -d '{"username":"analyst","password":"sentinel123"}' | jq -r .token)

# Ingest a transaction
curl -s -X POST http://localhost:5000/api/transactions \
  -H "Content-Type: application/json" \
  -d '{"userId":"user-001","amount":12000,"currency":"MXN","merchantCategory":"electronics","countryCode":"RU","ipAddress":"10.0.0.1"}'

# Resolve an alert (replace ALERT_ID)
curl -s -X PATCH http://localhost:5000/api/alerts/ALERT_ID/resolve \
  -H "Authorization: Bearer $TOKEN"
```

---

## API Reference

| Method | Path                     | Auth    | Description                                           |
| ------ | ------------------------ | ------- | ----------------------------------------------------- |
| POST   | /api/auth/login          | None    | Authenticate and receive a JWT token                  |
| POST   | /api/transactions        | None    | Ingest a new transaction; returns transaction + score |
| GET    | /api/transactions        | None    | Paginated list of transactions (`page`, `pageSize`)   |
| GET    | /api/transactions/{id}   | None    | Single transaction detail                             |
| GET    | /api/alerts              | None    | Paginated alerts, filterable by `status` query param  |
| PATCH  | /api/alerts/{id}/resolve | **JWT** | Analyst resolves an open alert                        |
| GET    | /api/health              | None    | Service + database health check                       |

---

## Fraud Scoring Logic

The risk score **R** is a composite value between 0–1:

| Signal                                | Contribution |
| ------------------------------------- | ------------ |
| Amount z-score > 3 (extreme outlier)  | +0.4         |
| Amount z-score > 2 (moderate outlier) | +0.2         |
| > 5 transactions in last 10 minutes   | +0.3         |
| Country not in MX / US / CA           | +0.2         |
| Transaction hour between 00:00–05:59  | +0.1         |

Alerts are created automatically for **R > 0.5**.

---

## Checklist

- ✅ ASP.NET Core 9
- ✅ EF Core 9 + MySQL (Pomelo provider) with migrations
- ✅ JWT Bearer authentication
- ✅ Background service (`IHostedService`) — monitors every 60 s
- ✅ xUnit unit tests (9 tests, all passing)
- ✅ Swagger / OpenAPI with JWT security definition
- ✅ Serilog structured logging (console + rolling file)
- ✅ Database seeder (200 normal + 10 fraudulent transactions)
- ✅ Welford's online algorithm for incremental mean/stddev
