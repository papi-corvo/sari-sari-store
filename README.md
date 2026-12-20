# Sari-Sari Store

A local-first point-of-sale and utang tracker for a family sari-sari store in the Philippines. It runs on one computer, keeps all store data in a single SQLite file, and works without an internet connection.

## Features

- **Owner PIN login** — one 4 to 8 digit PIN protects the app. Only a salted PBKDF2 hash is stored, never the PIN itself.
- **New Sale (POS)** — sell with Cash, Utang, or Kupit. Includes change calculation, a round-change tip for cash payments, smart cash pills that adapt to the cart total, and quick customer add.
- **Products** — add, edit, hide, and organize products by category.
- **Inventory** — receive deliveries, correct stock counts after a physical count, and review the stock movement ledger.
- **Utang ledger** — track customer balances, record payments, and review each customer's history.
- **Sales history and reports** — review sales by date range, daily totals, profit, utang, kupit, and top products.
- **Settings and backups** — change the store name or Owner PIN, download a backup, and restore an automatic backup.
- **Input validation** — browser and server checks keep characters and numbers clean.
- **Automatic backups** — a daily SQLite backup is saved under `App_Data/backups/` and the latest 14 copies are kept.

## Tech stack

- ASP.NET Core Razor Pages (.NET 10)
- Entity Framework Core with SQLite
- Tailwind CSS v4
- Vanilla JavaScript
- Self-hosted Bricolage Grotesque fonts

## Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js](https://nodejs.org/) 20 or newer with npm
- Windows PowerShell for the optional `dev` scripts (the app also runs directly with `dotnet run`)

## Getting started

```bash
npm install
npm run css:build
dotnet run
```

Open <http://localhost:5080> in your browser.

On first run, the app creates `App_Data/sari-sari.db`, applies the database migrations, adds starter categories, products, and sample customers, and asks you to set an Owner PIN.

### Development on Windows

```bash
npm run dev          # start CSS watcher and dotnet watch at http://localhost:5080
npm run dev:status   # check whether the app is running
npm run dev:restart  # restart the running app
npm run dev:stop     # stop the app
```

`npm run dev` starts only one copy. Running it again does not start a second server.

### Database migrations

```bash
dotnet tool restore
dotnet ef migrations add <MigrationName>
```

## Project structure

```text
Data/               EF Core DbContext and first-run seeder
Migrations/         EF Core migrations
Models/             Product, Customer, Sale, CreditEntry, StockMovement, Setting, Category
Pages/              Razor Pages (POS, Sales, Products, Inventory, Customers, Reports, Settings, Login)
Services/           Sales, inventory, utang, backup, PIN, validation, and helper services
scripts/            Local development launcher
wwwroot/            CSS source, JavaScript, fonts, favicon, and product images
App_Data/           Local database and backups (ignored by Git)
```

## Data and privacy

`App_Data/` is listed in `.gitignore`. It holds the store database, automatic backups, database write-ahead logs, and local server state. Do not commit it. To back up the store, use **Settings → Download backup** in the app.

The app listens only on `http://localhost:5080` and is not exposed to the network.
