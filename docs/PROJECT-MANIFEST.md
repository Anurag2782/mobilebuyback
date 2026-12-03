# Project Manifest & Progress Tracker

## Environment disclosure (where this was built)
- .NET 10 SDK: installed and working.  Node 22 + Angular 22: working.
- **NuGet is blocked** in the build sandbox, so EF Core, Npgsql, JWT and xUnit packages could NOT be restored here.
  Backend code needing them is written but **not compiled here**; you must run `dotnet build` / `dotnet test` locally.
  The pure valuation engine (no packages) CAN be compiled and checked here.
- Docker and PostgreSQL are not available in the sandbox: compose/Nginx files are untested here.

## Planned layout
MobileBuyback/
  backend/ (MobileBuyback.sln; src/MobileBuyback.Api; tests/MobileBuyback.Tests)
  frontend/ (Angular, routes: / customer, /admin admin)
  deploy/nginx/  scripts/ (backup, restore, deploy)  docs/  uploads/
  docker-compose.dev.yml, docker-compose.prod.yml, .env.example, .gitignore, README.md

## Phase checklist
- [x] Phase 1: solution skeleton, Angular scaffold, dev compose, .env.example, .gitignore (API + Angular build verified)
- [x] Phase 2: entities, DbContext, seed data, auth foundation, Program.cs wiring (see verification table below)
- [ ] Phase 2b (YOU, locally): generate the initial EF migration - see docs/PHASE2-RUN-LOCALLY.md
- [x] Phase 3: valuation engine + tests (39 tests run here: 39 pass; see below)
- [x] Phase 4: public APIs + customer Angular flow (see verification table below)
- [x] Phase 5: admin auth, dashboard, request management (see verification table below)
- [x] Phase 6: final offer, status, payments (see verification table below)
- [x] Phase 6b (not assigned to any phase in the master prompt, added so it is not forgotten): admin catalogue management (brands/models/variants/base prices) and pricing-rule management (rules, settings, audit view) (see verification table below)
- [ ] Phase 7: integration, security, bug fixing
- [ ] Phase 8: Docker, Nginx, deployment docs
- [ ] Phase 9: final docs, verification, MobileBuyback.zip

## Assumptions to confirm with the shop owner
1. Which brands/models does the shop actually buy? Who sets and updates base buyback prices, and how often?
2. Which hard-lock outcomes are "reject" vs "manual verification" (iCloud, FRP, MDM, stolen, water damage, swollen battery)?
3. Maximum deduction cap and minimum estimate floor (e.g. never below 10% of base?).
4. How is ownership checked at the shop (ID viewed in person? Without storing Aadhaar copies).
5. Shop address, hours, phone number and WhatsApp number to show on the confirmation page.
6. Payment modes to record (cash, UPI, bank transfer) and whether GST/invoice records are needed.
7. Retention period for customer data and photos; who handles customer deletion requests (India DPDP Act).
8. Photos: max count and size (proposed: 5 photos, 5 MB each, JPEG/PNG/WebP).
9. Whether customers may check status by reference number (proposed: reference + mobile last-4 or a random token).
10. Single admin account (proposed) or multiple staff accounts.

## Phase 2 verification status
| Item | Status |
|---|---|
| Domain entities + enums | Compiled here (0 errors) |
| AdminPasswordHasher | Compiled and round-trip tested here |
| DbSeeder.cs | Type-checked here against a stub of EF Core (not run against a real DB) |
| AppDbContext.cs, JwtTokenService.cs, Program.cs, csproj packages | Written, NOT compiled here (need NuGet) |
| EF migration | NOT generated (needs NuGet + dotnet-ef) - run the command in docs/PHASE2-RUN-LOCALLY.md |

## Files added in Phase 2
backend/src/MobileBuyback.Api/: Domain/Enums/Enums.cs, Domain/Entities/{BaseEntity,AdminUser,Catalogue,Conditions,Pricing,Requests}.cs,
Data/{AppDbContext,DbSeeder}.cs, Auth/{JwtOptions,AdminPasswordHasher,JwtTokenService}.cs, Program.cs,
appsettings.json, appsettings.Development.json; backend/.config/dotnet-tools.json
Extra tables beyond your list (needed by your requirements): PricingSettings (caps/floor/version), PricingRuleAudits ("view pricing rule changes").

## Phase 3 verification status
| Item | Status |
|---|---|
| ValuationEngine, models, QuoteSnapshotBuilder | Compiled here, 0 errors |
| 39 unit tests (formula, fixed/% deductions, bonuses, caps, floor, overlaps, ineligible, manual review, dates, model scope, rounding, determinism, snapshots) | Compiled and **run here against a stand-in for xUnit: 39 passed, 0 failed** |
| Mutation check | Deliberately broke the engine 3 ways: 9 tests failed as they should |
| Real xUnit run (`dotnet test`) | NOT run here (NuGet blocked). Run `dotnet test` from backend/ locally |
Files: Valuation/{ValuationModels,ValuationEngine,QuoteSnapshotBuilder}.cs, tests/MobileBuyback.Tests/{MobileBuyback.Tests.csproj,Valuation/Fx.cs,ValuationEngineTests.cs,QuoteSnapshotTests.cs}, docs/VALUATION-RULEBOOK.md

## Phase 4 verification status
| Item | Status |
|---|---|
| Pure backend logic (AnswerValidator, MobileNumber, SecureTokens, PhotoValidator) | Compiled; 27 new tests run here with the xUnit stand-in. Total backend tests run here: **66 passed, 0 failed** |
| QuoteService, BuybackSubmissionService, 3 controllers, error handler, Program.cs wiring | Type-checked here (0 errors, 0 warnings) against a stand-in for EF Core. NOT run against a real database; real EF query translation is untested |
| Angular app | `ng build` succeeds with 0 warnings; `ng test`: **31 passed, 0 failed** (Vitest) |
| Browser end-to-end run (UI against the real API) | NOT done: no browser or database in the sandbox |
| API validation / authorization tests (HTTP level) | Planned for Phase 7 (needs the real stack) |

Files added: backend Common/, Dtos/, Quotes/, Requests/, Controllers/; tests/Requests/*; frontend src/app/{core,shared,pages}, app.ts/config/routes, styles.scss, proxy.conf.json; docs/API-DOCUMENTATION.md
Known simplifications: questions are global (no per-device question switches yet; disable a question for everyone via IsActive); customer status page not built (API exists).

## Phase 5 verification status
| Item | Status |
|---|---|
| Pure backend logic (LockoutPolicy, PasswordPolicy, SearchTerm, paging, QuoteSnapshotReader, safe photo path resolving) | Compiled; 21 new tests run here with the xUnit stand-in. Total backend tests run here: **87 passed, 0 failed** |
| AdminAuthService, AdminRequestService, admin controllers, Program wiring | Type-checked here (0 errors, 0 warnings) against EF/JWT stand-ins. NOT run against a real database; JwtTokenService and real JWT validation are uncompiled/unrun |
| Angular admin area (login, shell, dashboard, requests list, request detail, account) | `ng build` 0 warnings; `ng test` **54 passed, 0 failed** (14 files) |
| HTTP-level authorization tests (401 without token, 200 with token) | NOT written yet: need the real stack (Phase 7) |
| Real browser run | NOT done |
Known limits: logout is client-side (stateless JWT, 60-minute life); a deactivated admin keeps access until the token expires; only one role exists ("Admin").

## Phase 6 verification status
| Item | Status |
|---|---|
| Workflow rules (status transitions, offer, payment, status-change checks) | Compiled; 34 new tests run here. Total backend tests run here: **121 passed, 0 failed** |
| AdminWorkflowService + 3 new endpoints | Type-checked here (0 errors, 0 warnings). The real service code was also run through a 25-check scenario (offer, revise, accept, partial UPI + cash payments, duplicate reference, overpayment, early completion, cancel-after-payment, final statuses, 404) against an in-memory stand-in for the database: **25 of 25 passed**. NOT run on a real PostgreSQL database; that scenario script is not part of the repo |
| Angular offer / status / payment panels + detail page | `ng build` 0 warnings; `ng test` **73 passed, 0 failed** (17 files) |
| HTTP-level tests, real browser run | NOT done (Phase 7) |
Known limits: no optimistic-concurrency check (two admins saving at once: last save wins); payment amounts are in INR only; no payment edit/delete (a wrong payment needs a database fix: tracked in FUTURE-ENHANCEMENTS).

## Phase 6b verification status
| Item | Status |
|---|---|
| Validation rules (catalogue, pricing rules, limits, questionnaire text, slugs, UTC dates) | Compiled; 22 new tests run here. Total backend tests run here: **143 passed, 0 failed** |
| AdminCatalogueService, AdminPricingService, controllers | Type-checked here (0 errors, 0 warnings). The real service code was also run through a 51-check scenario (duplicates, slug collisions, safe deletion rules, locked RAM/storage once requests exist, base-price audit, rule create/update/disable/delete, version bumps, before/after audit JSON, validation failures not bumping the version, limits, paging) against an in-memory stand-in for the database: **51 of 51 passed**. NOT run on a real PostgreSQL database; that script is not part of the repo |
| Angular catalogue + pricing screens (brands, models, versions, rules, limits, questions, history) | `ng build` 0 warnings; `ng test` **112 passed, 0 failed** (23 files) |
| HTTP-level tests, real browser run | NOT done (Phase 7) |
Bug found by the tests: text made only of spaces passed Angular's `required`; fixed with a shared `notBlank` validator (server also rejects it).
Known limits: new questions can be added but not deleted (hide them instead); rule dates are interpreted as UTC midnight; changing a rule does not retroactively touch saved quotes (by design).

## Final status (latest)
Added after Phase 7: infrastructure (Dockerfiles, docker-compose.prod.yml, Nginx HTTP/HTTPS templates, scripts), all documents, and the three features requested later: **pincode checker + owner-managed pincode list, home-pickup booking (same-day/next-day slots, manual confirmation), Excel/CSV bulk import/export of phones and prices.**
| Item | Verified here |
|---|---|
| Backend pure logic tests (incl. pickup slots, pincodes, Excel reader/writer vs. an independent Excel library, import planner) | 188 passed |
| Endpoint-protection + contract tests (against real controllers) | 11 passed; 55 types match the frontend (`npm run check:contracts`) |
| Real service code scenarios against an in-memory DB stand-in | auth 19/19, workflow 25/25, management 51/51, pincode+pickup+import 63/63 |
| Angular | build clean; 119 tests passed (new pages built and compiled; no new component tests were written) |
| Nginx configs | tested with real nginx 1.24: redirect, SPA fallback, headers, X-Forwarded-For overwrite, body limits, rate limit |
| Dockerfiles, compose, scripts | scripts pass `bash -n`; **Docker was not available: Dockerfiles/compose never built or run** |
| NOT verified | real PostgreSQL / real EF Core / real JWT package; the migration is NOT generated (you generate it); integration tests (written, never run); browser testing |
