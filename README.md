# Alora

A small desk for independent estate agents: viewings (with notice for occupied homes) and client birthdays, on one Today page.
Made-up data only.

## Run locally (macOS or Windows, .NET 8 SDK)

    dotnet dev-certs https --trust
    dotnet run

Locally the app uses a SQLite file (`alora.db`), created and seeded on first start.
If the data model changes while developing, stop the app, delete `alora.db`, and run again.

## Demo accounts (password: `Seed:DemoPassword` in config)

| Role     | Email                 |
|----------|-----------------------|
| Agent    | agent@alora.test      |
| Buyer    | buyer@alora.test      |
| Occupant | tenant@alora.test     |

## Demo data

A small background job (`DemoDataKeeper`) tops up the demo agent's data every few hours: open viewing windows for the next 14 days,
viewings today, and birthdays around today's date. It only runs where `Seed:DemoPassword` is set, and it never deletes anything.

## Production config (not committed)

Create `appsettings.Production.json` on the host:

    { "Database": { "Provider": "SqlServer" },
      "ConnectionStrings": { "Default": "<host SQL Server connection string>" },
      "Seed": { "DemoPassword": "<test password you give the assessors>" } }
