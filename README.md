# BidAggregator

Asks every COBID-certified firm in a project's trades whether it is bidding, and turns the answers into reports that plan rooms order. Bid prices never enter the system.

| Folder | What it is |
| --- | --- |
| `frontend/` | Next.js website, hosted on Netlify. It only calls the API; every access rule is enforced there |

**The API, its tests and the database scripts moved to the IEHappyNews repo** (`backend/src/BidAggregator.Api`,
`backend/tests/BidAggregator.Tests`, `database/bidaggregator/`). It runs inside the IE Happy News API app,
`iehappynews-api`, under `/api/bid`. How to deploy it: `BIDAGGREGATOR_DEPLOYMENT.md` in that repo. `frontend/netlify.toml`
forwards `/api/*` to `https://iehappynews-api.azurewebsites.net/api/bid/*`.

## Run it on your machine

You need .NET 10, Node 22 or later, and SQL Server on `localhost` with an `IEHappyNews_Dev` database.

```sh
cd ../IEHappyNews/backend/src/IEHappyNews.Api && dotnet run       # http://localhost:5080
cd frontend && npm ci && npm run dev                              # http://localhost:3000
```

The first start creates the `bidagg` tables and adds made-up firms and one project.

| Sign in as | Email | Password (development only) |
| --- | --- | --- |
| Administrator | `admin@bidaggregator.example` | `Demo-Password-1` |
| Plan room | `staff@riverbend.example` | `Demo-Password-1` |

These accounts exist only on a developer's computer. Online, create the first administrator as the deployment guide says.

## Home page contact form

The home page's contact form emails each message to the owner through [Resend](https://resend.com). The address is kept
on the server and never appears on the site. [Cloudflare Turnstile](https://www.cloudflare.com/products/turnstile/) blocks spam. Set these in Netlify
(Site configuration > Environment variables), then redeploy:

| Variable | What it is |
| --- | --- |
| `NEXT_PUBLIC_TURNSTILE_SITE_KEY` | Turnstile site key. Read when the site is built |
| `TURNSTILE_SECRET_KEY` | Turnstile secret key |
| `RESEND_API_KEY` | Resend API key |
| `CONTACT_TO_EMAIL` | Where messages go |
| `CONTACT_CC_EMAIL` | Optional. People copied on every message, separated by commas |
| `CONTACT_FROM_EMAIL` | Sender, such as `BidAggregator <hello@your-domain>`, on a domain verified in Resend |

Without the Turnstile secret or the Resend settings, the form refuses messages online. On a developer's computer
(`npm run dev`) it uses Cloudflare's test keys and prints messages in the terminal instead of sending them.

## How it uses the IE Happy News database

All tables, and the migration history, are in their own `bidagg` schema. The newspaper's `dbo` tables are never read or changed, and accounts are separate.

After changing the data model, add a migration and regenerate the production script from `backend/src/BidAggregator.Api`:

```sh
dotnet ef migrations add NAME -o Data/Migrations
dotnet ef migrations script --idempotent -o ../../../database/bidagg_schema.sql
```

## Put it online

See `BIDAGGREGATOR_DEPLOYMENT.md` in the IEHappyNews repo.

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
