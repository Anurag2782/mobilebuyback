using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.RateLimiting;
using MobileBuyback.Api.Controllers;
using Xunit;

namespace MobileBuyback.Tests.Security;

/// <summary>
/// Safety net for the whole API surface. If someone adds an endpoint and forgets to protect it,
/// or exposes a database entity directly, one of these tests fails.
/// </summary>
public class EndpointProtectionTests
{
    private record Endpoint(string Verb, string Route, Type Controller, MethodInfo Method)
    {
        public string Key => $"{Verb} {Route}";
        public bool IsAdminRoute => Route.StartsWith("api/admin", StringComparison.OrdinalIgnoreCase);
    }

    private static readonly Assembly ApiAssembly = typeof(QuotesController).Assembly;

    private static List<Endpoint> All()
    {
        var list = new List<Endpoint>();
        foreach (var type in ApiAssembly.GetTypes().Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract))
        {
            var prefix = type.GetCustomAttribute<RouteAttribute>()?.Template;
            foreach (var m in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                foreach (var http in m.GetCustomAttributes<HttpMethodAttribute>())
                {
                    var template = http.Template;
                    var route = template is not null && template.StartsWith("api/")
                        ? template
                        : string.Join("/", new[] { prefix, template }.Where(x => !string.IsNullOrEmpty(x)));
                    list.Add(new Endpoint(http.HttpMethods.First(), route, type, m));
                }
        }
        return list;
    }

    // The ONLY endpoints that may be used without an admin login. Adding to this list must be a conscious decision.
    private static readonly HashSet<string> PublicEndpoints = new()
    {
        "GET api/brands", "GET api/devices", "GET api/devices/{id:int}/variants", "GET api/condition-questions",
        "POST api/quotes/calculate", "POST api/buyback-requests", "GET api/buyback-requests/{reference}/status",
        "GET api/pincodes/{pincode}/check", "GET api/pickup/options", "POST api/buyback-requests/track",
        "POST api/buyback-requests/recover/start", "POST api/buyback-requests/recover/verify", "POST api/buyback-requests/invoice", "GET api/invoices/{token}",
        "GET api/site-config", "POST api/buyback-requests/report", "POST api/enquiries", "GET api/brands/{id:int}/image", "GET api/devices/{id:int}/image",
        "POST api/admin/auth/login",
    };

    // Pickup agents have their own routes (api/agent/...). They must never reach an api/admin route, except these three
    // account endpoints that every logged-in staff member needs.
    private static readonly HashSet<string> AnyStaffEndpoints = new() { "GET api/admin/auth/me", "POST api/admin/auth/change-password", "POST api/admin/auth/logout" };

    private static bool Has(Endpoint e, string policy)
     {
         var attrs = e.Controller.GetCustomAttributes<AuthorizeAttribute>().Concat(e.Method.GetCustomAttributes<AuthorizeAttribute>());
         var anonymous = e.Method.GetCustomAttributes<AllowAnonymousAttribute>().Any() || e.Controller.GetCustomAttributes<AllowAnonymousAttribute>().Any();
        return !anonymous && attrs.Any(a => a.Policy == policy);
     }
 
    private static bool RequiresAdmin(Endpoint e) => AnyStaffEndpoints.Contains(e.Key) ? Has(e, "AnyStaff") : Has(e, "AdminOnly");
    private static bool IsAgentRoute(Endpoint e) => e.Route.StartsWith("api/agent", StringComparison.OrdinalIgnoreCase);

    [Fact]
    public void The_api_has_endpoints_to_check()
    {
        Assert.True(All().Count >= 43, $"Only {All().Count} endpoints were found: the reflection scan is probably broken.");
    }

    [Fact]
    public void Every_admin_endpoint_requires_the_AdminOnly_policy_except_login()
    {
        var offenders = All().Where(e => e.IsAdminRoute && e.Key != "POST api/admin/auth/login" && !RequiresAdmin(e)).Select(e => e.Key).ToList();
        Assert.True(offenders.Count == 0, "Admin endpoints without login protection: " + string.Join(", ", offenders));
    }

    [Fact]
    public void Every_agent_endpoint_requires_the_AgentOnly_policy()
    {
        var agent = All().Where(IsAgentRoute).ToList();
        Assert.NotEmpty(agent);
        var offenders = agent.Where(e => !Has(e, "AgentOnly")).Select(e => e.Key).ToList();
        Assert.True(offenders.Count == 0, "Agent endpoints without the AgentOnly policy: " + string.Join(", ", offenders));
    }

    [Fact]
    public void Only_the_three_account_endpoints_are_open_to_agents_on_admin_routes()
    {
        var shared = All().Where(e => e.IsAdminRoute && Has(e, "AnyStaff")).Select(e => e.Key).OrderBy(k => k).ToList();
        Assert.Equal(AnyStaffEndpoints.OrderBy(k => k).ToList(), shared);
    }

    [Fact]
     public void Only_the_listed_public_endpoints_are_reachable_without_login()
     {
        var unexpected = All().Where(e => !e.IsAdminRoute && !IsAgentRoute(e) && !PublicEndpoints.Contains(e.Key)).Select(e => e.Key).ToList();
         Assert.True(unexpected.Count == 0, "Endpoints outside /api/admin that are not on the public list: " + string.Join(", ", unexpected));
     }

    [Fact]
    public void Every_listed_public_endpoint_really_exists()
    {
        var keys = All().Select(e => e.Key).ToHashSet();
        var missing = PublicEndpoints.Where(k => !keys.Contains(k)).ToList();
        Assert.True(missing.Count == 0, "Listed but not found: " + string.Join(", ", missing));
    }

    [Fact]
    public void Abusable_public_endpoints_are_rate_limited()
    {
        var mustLimit = new[] { "POST api/quotes/calculate", "POST api/buyback-requests", "GET api/buyback-requests/{reference}/status", "GET api/pincodes/{pincode}/check", "GET api/pickup/options", "POST api/buyback-requests/track", "POST api/admin/auth/login" };
        var notLimited = All().Where(e => mustLimit.Contains(e.Key) && e.Method.GetCustomAttribute<EnableRateLimitingAttribute>() is null).Select(e => e.Key).ToList();
        Assert.True(notLimited.Count == 0, "Missing rate limit: " + string.Join(", ", notLimited));
    }

    [Fact]
    public void Login_is_the_only_admin_endpoint_open_to_anonymous_callers()
    {
        var open = All().Where(e => e.IsAdminRoute && e.Method.GetCustomAttributes<AllowAnonymousAttribute>().Any()).Select(e => e.Key).ToList();
        Assert.Equal(1, open.Count);
        Assert.Equal("POST api/admin/auth/login", open[0]);
    }

    [Fact]
    public void Destructive_and_changing_endpoints_are_never_public()
    {
        var risky = All().Where(e => e.Verb is "PUT" or "DELETE" or "PATCH" && PublicEndpoints.Contains(e.Key)).Select(e => e.Key).ToList();
        Assert.True(risky.Count == 0, "Public PUT/DELETE: " + string.Join(", ", risky));
    }

    [Fact]
    public void Endpoints_never_accept_or_return_database_entities_directly()
    {
        static IEnumerable<Type> Flatten(Type t)
        {
            yield return t;
            if (t.IsGenericType) foreach (var a in t.GetGenericArguments()) foreach (var x in Flatten(a)) yield return x;
            if (t.IsArray && t.GetElementType() is { } el) foreach (var x in Flatten(el)) yield return x;
        }
        var offenders = new List<string>();
        foreach (var e in All())
        {
            var types = e.Method.GetParameters().Select(p => p.ParameterType).Append(e.Method.ReturnType).SelectMany(Flatten);
            foreach (var t in types.Where(t => t.Namespace == "MobileBuyback.Api.Domain.Entities")) offenders.Add($"{e.Key} uses entity {t.Name}");
        }
        Assert.True(offenders.Count == 0, string.Join("; ", offenders));
    }

    [Fact]
    public void Request_bodies_never_contain_fields_that_would_let_a_caller_set_internal_values()
    {
        // Names that must never be bindable from outside (ids of owners, hashes, internal status, timestamps...).
        var forbidden = new[] { "PasswordHash", "StatusTokenHash", "TokenVersion", "CreatedAt", "UpdatedAt", "RecordedByAdminId", "ChangedByAdminId", "FinalOfferByAdminId", "Reference", "EstimatedAmount" };
        var offenders = new List<string>();
        foreach (var t in ApiAssembly.GetTypes().Where(t => t.Namespace == "MobileBuyback.Api.Dtos" && t.IsClass && !t.Name.EndsWith("Dto") && !t.Name.EndsWith("Response")))
            foreach (var p in t.GetProperties().Where(p => p.CanWrite && forbidden.Contains(p.Name))) offenders.Add($"{t.Name}.{p.Name}");
        Assert.True(offenders.Count == 0, "Request types with internal fields: " + string.Join(", ", offenders));
    }
}
