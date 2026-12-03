# Mobile Buyback Platform (MVP)

Angular website (`/` customers, `/admin` shop owner) + ASP.NET Core 10 API + PostgreSQL.
See `docs/PROJECT-MANIFEST.md` for exactly what is built and what is verified.

## Features
Customer: brand/model/variant, condition questions, instant estimate (server-side), **pincode checker**, request with photos, **home-pickup booking** (same-day/next-day slots).
Admin: dashboard, requests, final offer, status, payments, **pickup confirmation**, phones/prices, **Excel/CSV import-export**, pricing rules/limits/questions, **pincode list**, change history.
Deployment: `docs/DEPLOYMENT-GUIDE.md` (Docker, Nginx, HTTPS, backups). Read `docs/PROJECT-MANIFEST.md` for what is verified and what is not.

## Run locally (you need: .NET 10 SDK, Node 22+, Docker Desktop)
1. Database:      `docker compose -f docker-compose.dev.yml up -d`
2. Backend (from `backend/`):
   `dotnet restore` then `dotnet build`  (paste any errors to me: the EF/JWT code was never compiled with real packages)
   `dotnet tool restore`
   `dotnet ef migrations add InitialCreate --project src/MobileBuyback.Api --output-dir Data/Migrations`
   `cd src/MobileBuyback.Api && dotnet run`   (API on http://localhost:5000; creates tables + sample data + dev admin)
3. Frontend (from `frontend/`): `npm install` then `npm start`  (http://localhost:4200, proxies /api to the API)
4. Dev admin login (Development only): admin@example.com / DevOnlyPassword123  -> http://localhost:4200/admin
5. Tests:
   `cd backend && dotnet test`
   integration tests (real PostgreSQL): set TEST_DB_CONNECTION="Host=localhost;Port=5432;Username=dev;Password=dev_only_password;Database=postgres" first
   `cd frontend && npx ng test --watch=false` and `npm run check:contracts`

## Before going live
Replace every sample price/rule in the admin dashboard, set the shop name/phone/address (appsettings `Shop`, `frontend/src/app/core/site-config.ts`),
use real secrets (see `.env.example`), and have the terms/privacy text reviewed.
