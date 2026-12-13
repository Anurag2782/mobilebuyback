using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MobileBuyback.Api.Common;
using MobileBuyback.Api.Data;
using MobileBuyback.Api.Domain.Entities;
using MobileBuyback.Api.Dtos;
using MobileBuyback.Api.Requests;

namespace MobileBuyback.Api.Notifications;

/// <summary>
/// "I forgot my reference number." The customer gives their mobile number; a 6-digit code goes to the email address(es) they gave
/// with their request(s). After entering the code they see their requests. The answer to "start" is ALWAYS the same, so nobody can find
/// out which mobile numbers have requests, and codes are throttled per mobile number as well as per IP.
/// </summary>
public class RecoveryService(AppDbContext db, TimeProvider time, EmailQueue queue, IOptions<ShopOptions> shop)
{
    public const string SameAnswer = "If this mobile number has a request with an email address, we have emailed a 6-digit code to that address. It works for 10 minutes. " +
        "If nothing arrives, check your spam folder or call the shop.";

    public async Task StartAsync(string? rawMobile, CancellationToken ct)
    {
        if (!MobileNumber.TryNormalize(rawMobile, out var mobile)) return;
        var now = time.GetUtcNow().UtcDateTime;

        var emails = await db.BuybackRequests.AsNoTracking().Where(r => r.CustomerMobile == mobile && r.CustomerEmail != null)
            .OrderByDescending(r => r.CreatedAt).Select(r => r.CustomerEmail!).Distinct().Take(3).ToListAsync(ct);
        if (emails.Count == 0) return;

        var since = now.AddHours(-1);
        var recent = await db.RecoveryCodes.AsNoTracking().Where(c => c.Mobile == mobile && c.CreatedAt >= since).OrderByDescending(c => c.CreatedAt).Select(c => c.CreatedAt).ToListAsync(ct);
        if (!RecoveryRules.CanSend(recent.Count, recent.Count == 0 ? null : recent[0], now)) return;

        var code = RecoveryRules.NewCode();
        db.RecoveryCodes.Add(new RecoveryCode { Mobile = mobile, CodeHash = RecoveryRules.Hash(mobile, code), ExpiresAt = now + RecoveryRules.Lifetime });
        await db.SaveChangesAsync(ct);
        foreach (var to in emails) queue.Enqueue(EmailTemplates.Otp(to, shop.Value.Name, code, (int)RecoveryRules.Lifetime.TotalMinutes));
    }

    public async Task<RecoverVerifyResponse> VerifyAsync(string? rawMobile, string? code, CancellationToken ct)
    {
        var bad = new ApiException(400, "Code not accepted", "That code is not correct or has expired. Please ask for a new one.");
        if (!MobileNumber.TryNormalize(rawMobile, out var mobile) || string.IsNullOrWhiteSpace(code)) throw bad;
        var now = time.GetUtcNow().UtcDateTime;

        var row = await db.RecoveryCodes.Where(c => c.Mobile == mobile && c.UsedAt == null).OrderByDescending(c => c.CreatedAt).FirstOrDefaultAsync(ct);
        if (row is null || !RecoveryRules.IsUsable(row.ExpiresAt, row.UsedAt, row.Attempts, now)) throw bad;
        if (!RecoveryRules.Matches(mobile, code, row.CodeHash))
        {
            row.Attempts++;           // 5 wrong tries and this code is dead
            await db.SaveChangesAsync(ct);
            throw bad;
        }
        row.UsedAt = now;
        await db.SaveChangesAsync(ct);

        var list = await db.BuybackRequests.AsNoTracking().Where(r => r.CustomerMobile == mobile).OrderByDescending(r => r.CreatedAt).Take(20)
            .Select(r => new RecoveredRequestDto(r.Reference, r.QuoteSnapshot!.BrandName + " " + r.QuoteSnapshot.ModelName, r.Status, r.CreatedAt, r.Invoice != null))
            .ToListAsync(ct);
        return new RecoverVerifyResponse(mobile, list);
    }
}
