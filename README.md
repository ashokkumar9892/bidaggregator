# BidAggregator

Asks every COBID-certified firm in a project's trades whether it is bidding, and turns the answers into reports that plan rooms order. Bid prices never enter the system.

| Folder | What it is |
| --- | --- |
| `backend/` | ASP.NET Core 10 API, SQL Server, background worker, tests |
| `frontend/` | Next.js website. It only calls the API; every access rule is enforced there |
| `database/` | Scripts for production |

## Run it on your machine

You need .NET 10, Node 22 or later, and SQL Server on `localhost` with an `IEHappyNews_Dev` database.

```sh
cd backend/src/BidAggregator.Api && dotnet run     # http://localhost:5090
cd frontend && npm ci && npm run dev               # http://localhost:3000
```

The first start creates the `bidagg` tables and adds made-up firms and one project.

| Sign in as | Email | Password (development only) |
| --- | --- | --- |
| Administrator | `admin@bidaggregator.example` | `Demo-Password-1` |
| Plan room | `staff@riverbend.example` | `Demo-Password-1` |

No real email is sent in development. Messages are saved as `.eml` files in `backend/src/BidAggregator.Api/App_Data/outbox`; open one to get a firm's answer links.

Tests (they drop and recreate a separate `BidAggregator_Tests` database):

```sh
cd backend && dotnet test tests/BidAggregator.Tests
```

## How it uses the IE Happy News database

All tables, and the migration history, are in their own `bidagg` schema. The newspaper's `dbo` tables are never read or changed, and accounts are separate.

After changing the data model, add a migration and regenerate the production script from `backend/src/BidAggregator.Api`:

```sh
dotnet ef migrations add NAME -o Data/Migrations
dotnet ef migrations script --idempotent -o ../../../database/bidagg_schema.sql
```

## Put it online

1. Back up `iehappynews`, then run `database/bidagg_schema.sql` on it (safe to run again), then `database/create_app_login.sql`.
2. Give the API the settings in `appsettings.Production.example.json`. It does not start without a database, public address, link secret, sender postal address and mail server. Keep `App:Secret` unchanged: changing it breaks links already emailed.
3. Keep `DataProtection:KeysPath` on storage that survives a redeploy, or everyone is signed out each time.
4. Build the website with `API_INTERNAL_URL` set to the API's address, and make the API reachable only through the website or a trusted proxy. Set `ForwardedHeaders:ForwardLimit` to the number of proxies in front of the API.
5. Create the first administrator: `dotnet BidAggregator.Api.dll create-admin you@example.com`. The password is printed once.
6. Under Firms, import the complete COBID directory. Under Plan rooms, set the prices.

**Email.** Any SMTP provider sends notices. Delivery, open and bounce tracking and email replies need Postmark: point its webhooks, and its inbound webhook, at `https://user:WEBHOOK_PASSWORD@your-site/api/webhooks/postmark`, and set `App:InboundAddress`. Set up SPF, DKIM and DMARC for the sending domain.

**AI.** `Anthropic:ApiKey` lets Claude sort written replies. Without it, every written reply waits in Replies to review. Dollar amounts are removed before text is stored or sent.

**Licence.** PDFs use QuestPDF, which is free for companies with under $1M a year in revenue.

## Rules the code keeps

- A plan room sees only its own orders. Before ordering it sees that a job exists, with its dates and trades.
- A supplier list is always exactly one trade, and leaves out firms that chose not to be shared with suppliers.
- Opening an emailed link records nothing. Only pressing Send answer does, because mail scanners open links.
- A firm gets one email per project covering all its trades, and at most one reminder, in the last 24 hours.
- Reports are delivered after the answer deadline, then never change. Later answers are marked late.
- Outreach history can only be added to; the database refuses edits.

## To confirm before real use

- The import has not been tried on a real COBID export. Column names are matched loosely in `CobidImporter.cs`.
- The trade-to-NAICS map in `AppDbContext.cs` (`TradeCatalog`) is a starting point for someone in the trade to review.
- The outreach record costs $25. The other two reports cannot be ordered until a price is set.
