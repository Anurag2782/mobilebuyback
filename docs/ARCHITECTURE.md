# Architecture

A **modular monolith** on one Ubuntu VPS: one Angular site, one ASP.NET Core API, one PostgreSQL database.

```
Browser --HTTPS--> Nginx container (serves Angular site: / and /admin)
                      | /api/*  (Docker network "web")
                      v
                   API container (ASP.NET Core 10, non-root, read-only filesystem)
                      | Docker network "private" (no internet, no published ports)
                      v
                   PostgreSQL container (volume pgdata)      API volume "uploads" = customer photos
```
Only Nginx publishes ports (80, 443). PostgreSQL and the API are never reachable from the internet.

## Code layout
`backend/src/MobileBuyback.Api`: `Domain` · `Valuation` (the calculator, pure C#) · `Quotes`, `Requests` (public flows) · `Logistics` (pincodes, pickup slots) · `Import` (Excel/CSV reader+writer, price import) · `Admin` · `Controllers` · `Dtos` · `Data` · `Auth` · `Common`.
`frontend/src/app`: `core` · `shared` · `pages` (customer) · `admin`. `contracts/api-shapes.json` ties backend DTOs to frontend types (`npm run check:contracts`).

## Key decisions
1. **Only the server calculates prices.** Estimate = Base − Deductions + Bonuses (percentages always on the original base). On submit the server recalculates; if it differs from what the customer saw, the site shows the new number first.
2. **Quote snapshots are copies**; editing prices later never changes a past quote. Estimate and final offer are stored side by side.
3. **Pickup is a request, not logistics.** The customer chooses same-day/next-day + a slot; the owner confirms manually. Times are India time (UTC+5:30, no daylight saving).
4. **Pincode list is owner-managed** (add, paste, or upload Excel/CSV). Customers can only book pickup in active pincodes.
5. **Excel import is preview-then-apply and all-or-nothing**, implemented without third-party packages (an .xlsx is zipped XML; DTDs/XML bombs are refused).
6. Auditable: pricing version + audit table (rules, limits, base prices incl. imports); every request/pickup/payment action is in the request history.
7. Nothing a request depends on is deleted: catalogue items are hidden, not removed.

## Security summary
JWT (HS256 only, 60 min) + per-admin token version (real logout, instant revocation) · PBKDF2 passwords, 5-failure lockout · identical login errors · every admin endpoint requires `AdminOnly` (checked by an automated test that scans all controllers; public endpoints are an explicit allow-list) · rate limits in API and Nginx · Nginx overwrites `X-Forwarded-For` · uploads: random names, real file-signature check, private, served only to admins · HSTS/CSP/nosniff headers · secrets only in `.env` · API refuses the dev key in production · logs avoid personal data.
Known gaps: photo EXIF/GPS not stripped; one admin role; no SMS/email alerts.
