using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using MobileBuyback.Api.Admin;
using MobileBuyback.Api.Auth;
using MobileBuyback.Api.Common;
using MobileBuyback.Api.Data;
using MobileBuyback.Api.Quotes;
using MobileBuyback.Api.Requests;

// Local development: read the ".env" file (searched upwards from the working folder). Real environment variables always win.
DotNetEnv.Env.NoClobber().TraversePath().Load();
foreach (var (from, to) in new[] { ("EMAIL_USER", "Email__User"), ("EMAIL_APP_PASSWORD", "Email__Password"),
                                   ("EMAIL_HOST", "Email__Host"), ("EMAIL_PORT", "Email__Port"), ("EMAIL_USE_SSL", "Email__UseSsl"),
                                   ("SMS_PROVIDER", "Sms__Provider"), ("SMS_AUTH_KEY", "Sms__AuthKey"), ("SMS_TEMPLATE_ID", "Sms__TemplateId") })
{
    var value = Environment.GetEnvironmentVariable(from);
    if (!string.IsNullOrWhiteSpace(value) && Environment.GetEnvironmentVariable(to) is null) Environment.SetEnvironmentVariable(to, value);
}

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// ---------- Configuration (secrets come from environment variables, never from source code) ----------
var jwt = config.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
if (string.IsNullOrWhiteSpace(jwt.SigningKey) || jwt.SigningKey.Length < 32)
    throw new InvalidOperationException("Jwt:SigningKey must be set to at least 32 characters (environment variable Jwt__SigningKey).");
if (!builder.Environment.IsDevelopment() && jwt.SigningKey.StartsWith("DEV-ONLY", StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("The development signing key must not be used outside Development. Set Jwt__SigningKey to a long random secret.");

// Small default request size; only the photo upload endpoint raises its own limit.
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 1_048_576);
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(o =>
{
    o.MultipartBodyLengthLimit = 6 * 1024 * 1024;   // per file (the app itself enforces 5 MB with a friendly message)
    o.ValueCountLimit = 20;
    o.MultipartHeadersCountLimit = 20;
});
var connectionString = config.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default is not configured (environment variable ConnectionStrings__Default).");

builder.Services.Configure<JwtOptions>(config.GetSection(JwtOptions.SectionName));
builder.Services.AddDbContext<AppDbContext>(o => o.UseNpgsql(connectionString));
builder.Services.AddSingleton<AdminPasswordHasher>();
builder.Services.AddSingleton<JwtTokenService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.Configure<UploadOptions>(config.GetSection(UploadOptions.SectionName));
builder.Services.Configure<ShopOptions>(config.GetSection(ShopOptions.SectionName));
builder.Services.Configure<MobileBuyback.Api.Quotes.InspectionOptions>(config.GetSection(MobileBuyback.Api.Quotes.InspectionOptions.SectionName));
builder.Services.Configure<MobileBuyback.Api.Notifications.EmailOptions>(config.GetSection(MobileBuyback.Api.Notifications.EmailOptions.SectionName));
builder.Services.AddSingleton<MobileBuyback.Api.Notifications.IEmailSender, MobileBuyback.Api.Notifications.SmtpEmailSender>();
builder.Services.AddSingleton<MobileBuyback.Api.Notifications.EmailQueue>();
builder.Services.AddHostedService<MobileBuyback.Api.Notifications.EmailWorker>();
builder.Services.AddScoped<MobileBuyback.Api.Notifications.RecoveryService>();
builder.Services.AddScoped<MobileBuyback.Api.Invoicing.InvoiceService>();
builder.Services.AddScoped<QuoteService>();
builder.Services.AddScoped<MobileBuyback.Api.Quotes.InspectionService>();
builder.Services.AddScoped<AdminAuthService>();
builder.Services.AddScoped<AdminRequestService>();
builder.Services.AddScoped<AdminWorkflowService>();
builder.Services.AddScoped<AdminCatalogueService>();
builder.Services.AddScoped<AdminPricingService>();
builder.Services.AddScoped<MobileBuyback.Api.Logistics.PincodeService>();
builder.Services.AddScoped<MobileBuyback.Api.Logistics.PickupService>();
builder.Services.AddScoped<MobileBuyback.Api.Logistics.PickupAssignmentService>();
builder.Services.AddScoped<MobileBuyback.Api.Logistics.AgentSaleService>();
builder.Services.AddScoped<StaffService>();
builder.Services.AddScoped<CatalogueImageService>();
builder.Services.AddScoped<StaffProfileService>();
builder.Services.AddScoped<RequestExtrasService>();
builder.Services.AddScoped<MobileBuyback.Api.Quotes.SaleCheckService>();
builder.Services.Configure<MobileBuyback.Api.Notifications.SmsOptions>(config.GetSection(MobileBuyback.Api.Notifications.SmsOptions.SectionName));
builder.Services.AddSingleton<MobileBuyback.Api.Notifications.SmsSender>();
builder.Services.AddScoped<MobileBuyback.Api.Import.AdminImportService>();
//builder.Services.AddHttpClient<MobileBuyback.Api.Import.FonoClient>(c => c.Timeout = TimeSpan.FromSeconds(60));
builder.Services.AddScoped<BuybackSubmissionService>();
builder.Services.AddScoped<TrackingService>();
builder.Services.AddSingleton<PhotoStorage>();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();   // consistent RFC 7807 error responses

// ---------- Authentication / authorization (JWT) ----------
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true, ValidIssuer = jwt.Issuer,
            ValidateAudience = true, ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 },   // refuse any other signing algorithm
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            RoleClaimType = "role",
            NameClaimType = "sub"
        };
        // Every admin request re-checks that the admin still exists, is active, and that the token is the current version.
        // This makes logout and "deactivate admin" take effect immediately, not when the token expires.
        o.Events = new JwtBearerEvents
        {
            OnTokenValidated = async ctx =>
            {
                if (!int.TryParse(ctx.Principal?.FindFirst("sub")?.Value, out var id) || !int.TryParse(ctx.Principal?.FindFirst("tv")?.Value, out var tv))
                { ctx.Fail("Invalid token."); return; }
                var db = ctx.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                var valid = await db.AdminUsers.AsNoTracking()
                    .AnyAsync(a => a.Id == id && a.IsActive && a.TokenVersion == tv, ctx.HttpContext.RequestAborted);
                if (!valid) ctx.Fail("Token is no longer valid.");
            }
        };
    });
builder.Services.AddAuthorization(o =>
{
    o.AddPolicy("AdminOnly", p => p.RequireRole("Admin"));            // the store owner: everything
    o.AddPolicy("AgentOnly", p => p.RequireRole("PickupAgent"));      // pickup agents: only /api/agent/*
    o.AddPolicy("AnyStaff", p => p.RequireRole("Admin", "PickupAgent"));   // /me, change password, logout
});
// ---------- CORS (only needed in development; in production Nginx serves site and API on one domain) ----------
var origins = config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
{
    if (origins.Length > 0) p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod();
}));

// ---------- Rate limiting for public/abusable endpoints (per client IP) ----------
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    static RateLimitPartition<string> PerIp(HttpContext ctx, int permits, TimeSpan window) =>
        RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = window, QueueLimit = 0 });
    o.AddPolicy("public-calculate", ctx => PerIp(ctx, 30, TimeSpan.FromMinutes(1)));
    o.AddPolicy("public-submit", ctx => PerIp(ctx, 5, TimeSpan.FromMinutes(10)));
    o.AddPolicy("public-pincode", ctx => PerIp(ctx, 60, TimeSpan.FromMinutes(1)));
    o.AddPolicy("public-status", ctx => PerIp(ctx, 20, TimeSpan.FromMinutes(1)));
    o.AddPolicy("public-recover", ctx => PerIp(ctx, 10, TimeSpan.FromMinutes(10)));
    o.AddPolicy("admin-login", ctx => PerIp(ctx, 5, TimeSpan.FromMinutes(1)));
});

// ---------- Behind Nginx: trust X-Forwarded-* so we see the real client IP ----------
// Safe because the API port is NOT published to the internet; only Nginx can reach it.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});

var app = builder.Build();

app.UseForwardedHeaders();

// Defensive headers on every API response (the website's own headers are set by Nginx).
app.Use(async (ctx, next) =>
{
    var h = ctx.Response.Headers;
    h["X-Content-Type-Options"] = "nosniff";
    h["X-Frame-Options"] = "DENY";
    h["Referrer-Policy"] = "no-referrer";
    h["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    h["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
    if (ctx.Request.Path.StartsWithSegments("/api/admin") || ctx.Request.Path.StartsWithSegments("/api/agent")) h["Cache-Control"] = "no-store";   // never cache admin data
    await next();
});
app.UseExceptionHandler();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

// Liveness: process is up. Readiness: database reachable. Neither returns sensitive data.
app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));
app.MapGet("/api/health/ready", async (AppDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct) ? Results.Ok(new { status = "ready" }) : Results.StatusCode(503));
app.MapControllers();

// ---------- Apply migrations and seed on startup ----------
if (config.GetValue("Database:MigrateOnStartup", true))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (db.Database.GetMigrations().Any())
        await db.Database.MigrateAsync();
    else if (config.GetValue("Database:AllowEnsureCreated", false))
    {
        // Convenience for local development only: no migration has been generated yet, so build the tables directly.
        app.Logger.LogWarning("No EF migrations found: creating the schema with EnsureCreated (development only).");
        await db.Database.EnsureCreatedAsync();
    }
    else
        throw new InvalidOperationException(
            "No database migrations were found. Generate the first one before deploying: " +
            "cd backend && dotnet ef migrations add InitialCreate --project src/MobileBuyback.Api --output-dir Data/Migrations");
    await DbSeeder.SeedAsync(db, scope.ServiceProvider.GetRequiredService<AdminPasswordHasher>(), config,
        app.Logger);
}

// Password recovery without email: run on the server by someone who controls it (see scripts/reset-admin-password.sh).
var resetAt = Array.IndexOf(args, "--reset-admin-password");
if (resetAt >= 0)
{
    using var scope = app.Services.CreateScope();
    var email = resetAt + 1 < args.Length ? args[resetAt + 1] : "";
    var (ok, message) = await scope.ServiceProvider.GetRequiredService<AdminAuthService>()
        .ResetPasswordAsync(email, Environment.GetEnvironmentVariable("NEW_ADMIN_PASSWORD") ?? "", CancellationToken.None);
    Console.WriteLine(message);
    Environment.ExitCode = ok ? 0 : 1;
    return;
}

app.Run();

public partial class Program { }   // lets integration tests start the app
