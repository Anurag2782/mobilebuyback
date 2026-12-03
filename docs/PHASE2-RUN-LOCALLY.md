# Phase 2: run and verify on your own computer

Prerequisites: .NET 10 SDK, Docker Desktop (for PostgreSQL), internet access (to download NuGet packages).

1. Start the development database (from the project root):
   `docker compose -f docker-compose.dev.yml up -d`
   (starts PostgreSQL 17 on localhost:5432; wait ~10 seconds)

2. Download packages and build (from `backend/`):
   `dotnet restore`
   `dotnet build`
   -> Expected: 0 errors. If you see errors, paste them to me and I will fix them in the next phase.

3. Install the EF tool and create the first migration (from `backend/`):
   `dotnet tool restore`
   `dotnet ef migrations add InitialCreate --project src/MobileBuyback.Api --output-dir Data/Migrations`
   -> Creates the `Data/Migrations` folder. These files are the database "recipe"; commit them to Git.

4. Run the API (from `backend/src/MobileBuyback.Api`):
   `dotnet run`
   On first start it creates the tables, seeds questions/rules, sample phones and a DEV-ONLY admin
   (admin@example.com / DevOnlyPassword123 - only in the Development environment).

5. Check: open http://localhost:5000/api/health (the port is printed in the console) -> {"status":"ok"}
   and /api/health/ready -> {"status":"ready"} (means the database connection works).
