using Microsoft.EntityFrameworkCore;
using MobileBuyback.Api.Auth;
using MobileBuyback.Api.Common;
using MobileBuyback.Api.Data;
using MobileBuyback.Api.Domain.Entities;
using MobileBuyback.Api.Domain.Enums;
using MobileBuyback.Api.Dtos;
using MobileBuyback.Api.Logistics;
using MobileBuyback.Api.Requests;

namespace MobileBuyback.Api.Admin;

/// <summary>The owner creates and manages pickup-agent logins. Only PickupAgent accounts can be touched here, never an Admin.</summary>
public class StaffService(AppDbContext db, AdminPasswordHasher hasher, ILogger<StaffService> logger)
{

    private async Task<StaffDto> ToDtoAsync(AdminUser a, CancellationToken ct)
    {
        var open = await db.PickupBookings.CountAsync(b => b.AssignedAgentId == a.Id && (b.Status == PickupStatus.Requested || b.Status == PickupStatus.Confirmed), ct);
        return new StaffDto(a.Id, a.Email, a.DisplayName, a.Phone, a.Role, a.IsActive, a.LastLoginAt, open);
    }

    public async Task<IReadOnlyList<StaffDto>> ListAgentsAsync(CancellationToken ct)
    {
        var agents = await db.AdminUsers.AsNoTracking().Where(a => a.Role == StaffRole.PickupAgent).OrderByDescending(a => a.IsActive).ThenBy(a => a.DisplayName).ToListAsync(ct);
        var open = await db.PickupBookings.AsNoTracking().Where(b => b.AssignedAgentId != null && (b.Status == PickupStatus.Requested || b.Status == PickupStatus.Confirmed))
            .GroupBy(b => b.AssignedAgentId!.Value).Select(g => new { Id = g.Key, N = g.Count() }).ToListAsync(ct);
        return agents.Select(a => new StaffDto(a.Id, a.Email, a.DisplayName, a.Phone, a.Role, a.IsActive, a.LastLoginAt, open.Where(o => o.Id == a.Id).Select(o => o.N).FirstOrDefault())).ToList();
    }

    public async Task<StaffDto> CreateAgentAsync(CreateAgentRequest req, CancellationToken ct)
    {
        var email = (req.Email ?? "").Trim();
        var normalized = email.ToLowerInvariant();
        var taken = await db.AdminUsers.AnyAsync(a => a.NormalizedEmail == normalized, ct);
        string? phone = null; var phoneOk = true;
        if (!string.IsNullOrWhiteSpace(req.Phone)) { phoneOk = MobileNumber.TryNormalize(req.Phone, out var p); phone = phoneOk ? p : null; }

        var problems = AssignmentRules.ValidateNewAgent(req.DisplayName, email, taken, req.Phone, phoneOk);
        problems.AddRange(PasswordPolicy.Validate(req.Password));
        if (problems.Count > 0) throw ApiException.Validation("agent", problems.ToArray());

        var agent = new AdminUser { Email = email, NormalizedEmail = normalized, DisplayName = req.DisplayName.Trim(), Phone = phone, Role = StaffRole.PickupAgent, IsActive = true };
        agent.PasswordHash = hasher.Hash(agent, req.Password);
        db.AdminUsers.Add(agent);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Pickup agent id {AgentId} created", agent.Id);
        return await ToDtoAsync(agent, ct);
    }

    private async Task<AdminUser> LoadAgentAsync(int id, CancellationToken ct) =>
        await db.AdminUsers.FirstOrDefaultAsync(a => a.Id == id && a.Role == StaffRole.PickupAgent, ct) ?? throw ApiException.NotFound("Agent");

    public async Task<StaffDto> UpdateAgentAsync(int id, UpdateAgentRequest req, CancellationToken ct)
    {
        var a = await LoadAgentAsync(id, ct);
        string? phone = null;
        if (!string.IsNullOrWhiteSpace(req.Phone))
        {
            if (!MobileNumber.TryNormalize(req.Phone, out var p)) throw ApiException.Validation("agent", "Enter a valid 10-digit mobile number or leave it empty.");
            phone = p;
        }
        if (req.DisplayName.Trim().Length < 2) throw ApiException.Validation("agent", "Enter the agent's name.");

        if (a.IsActive && !req.IsActive)
        {
            var open = await db.PickupBookings.CountAsync(b => b.AssignedAgentId == id && (b.Status == PickupStatus.Requested || b.Status == PickupStatus.Confirmed), ct);
            if (open > 0)
                throw new ApiException(409, "Action not allowed", "This agent still has open pickups.",
                    new Dictionary<string, string[]> { ["agent"] = new[] { $"Give this agent's {open} open pickup(s) to someone else before switching them off." } });
            a.TokenVersion++;           // signs them out everywhere straight away
        }
        a.DisplayName = req.DisplayName.Trim(); a.Phone = phone; a.IsActive = req.IsActive;
        await db.SaveChangesAsync(ct);
        return await ToDtoAsync(a, ct);
    }

    public async Task ResetPasswordAsync(int id, string password, CancellationToken ct)
    {
        var a = await LoadAgentAsync(id, ct);
        var problems = PasswordPolicy.Validate(password);
        if (problems.Count > 0) throw ApiException.Validation("password", problems.ToArray());
        a.PasswordHash = hasher.Hash(a, password);
        a.TokenVersion++; a.FailedLoginCount = 0; a.LockedUntil = null;
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Password reset for pickup agent id {AgentId}", a.Id);
    }
}
