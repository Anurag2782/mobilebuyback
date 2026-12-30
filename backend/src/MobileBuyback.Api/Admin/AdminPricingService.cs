using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MobileBuyback.Api.Common;
using MobileBuyback.Api.Data;
using MobileBuyback.Api.Domain.Entities;
using MobileBuyback.Api.Domain.Enums;
using MobileBuyback.Api.Dtos;
using MobileBuyback.Api.Valuation;

namespace MobileBuyback.Api.Admin;

/// <summary>
/// Questionnaire, pricing rules and limits. Every change to a rule or to the limits increases the pricing version
/// and writes an audit row (before/after), in the same database save.
/// Existing quote snapshots are separate copies, so none of this ever alters a saved quote.
/// </summary>
public class AdminPricingService(AppDbContext db, TimeProvider time)
{
    private static ApiException Conflict(string message) => new(409, "Conflict", message);
    private static void Require(List<string> errors, string field) { if (errors.Count > 0) throw ApiException.Validation(field, errors.ToArray()); }
    private static string Json(object o) => JsonSerializer.Serialize(o, SnapshotJson.Options);

    // ---------------- Questions & options ----------------
    public async Task<List<QuestionAdminDto>> ListQuestionsAsync(CancellationToken ct)
    {
        var questions = await db.ConditionQuestions.AsNoTracking().Include(q => q.Options).OrderBy(q => q.SortOrder).ToListAsync(ct);
        var counts = (await db.PricingRules.AsNoTracking().GroupBy(r => r.ConditionOptionId)
            .Select(g => new { OptionId = g.Key, Count = g.Count() }).ToListAsync(ct)).ToDictionary(x => x.OptionId, x => x.Count);
        return questions.Select(q => ToDto(q, counts)).ToList();
    }

    private static QuestionAdminDto ToDto(ConditionQuestion q, IReadOnlyDictionary<int, int> counts) =>
        new(q.Id, q.Code, q.Text, q.HelpText, q.Category, q.SelectionType, q.IsRequired, q.IsActive, q.SortOrder,
            q.Options.OrderBy(o => o.SortOrder).ThenBy(o => o.Id)
                .Select(o => new OptionAdminDto(o.Id, o.ConditionQuestionId, o.Code, o.Label, o.Description, o.IsActive, o.SortOrder,
                    counts.TryGetValue(o.Id, out var c) ? c : 0)).ToList(), q.ShowWhenOptionId, q.ModelKeywords);

    private async Task CheckFollowUpAsync(int? questionId, int optionId, CancellationToken ct)
    {
        // Walk up the chain of parents: it must end, and must never come back to this question.
        var seen = new HashSet<int>();
        int? next = optionId;
        while (next is { } o)
        {
            var parent = await db.ConditionOptions.AsNoTracking().Where(x => x.Id == o)
                .Select(x => new { x.ConditionQuestionId, x.Question!.ShowWhenOptionId }).FirstOrDefaultAsync(ct)
                ?? throw ApiException.Validation("showWhenOptionId", "That answer no longer exists.");
            if (parent.ConditionQuestionId == questionId || !seen.Add(parent.ConditionQuestionId))
                throw ApiException.Validation("showWhenOptionId", "A question cannot depend on its own answers, directly or through other questions.");
            next = parent.ShowWhenOptionId;
        }
    }

    public async Task<QuestionAdminDto> SaveQuestionAsync(int? id, SaveQuestionRequest req, CancellationToken ct)
    {
        Require(PricingManagementRules.ValidateQuestion(req.Text, req.HelpText, req.SortOrder), "question");
        ConditionQuestion q;
        if (id is null)
        {
            var baseCode = Slug.Code(req.Text); var code = baseCode; var n = 2;
            while (await db.ConditionQuestions.AnyAsync(x => x.Code == code, ct)) code = $"{baseCode}_{n++}";
            q = new ConditionQuestion { Code = code };
            db.ConditionQuestions.Add(q);
        }
        else q = await db.ConditionQuestions.Include(x => x.Options).FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw ApiException.NotFound("Question");

        if (req.ShowWhenOptionId is { } parent) await CheckFollowUpAsync(id, parent, ct);
        q.ShowWhenOptionId = req.ShowWhenOptionId;
        q.ModelKeywords = string.IsNullOrWhiteSpace(req.ModelKeywords) ? null : req.ModelKeywords.Trim();
        q.Text = req.Text.Trim(); q.HelpText = string.IsNullOrWhiteSpace(req.HelpText) ? null : req.HelpText.Trim();
        q.Category = req.Category; q.SelectionType = req.SelectionType; q.IsRequired = req.IsRequired; q.IsActive = req.IsActive; q.SortOrder = req.SortOrder;
        await db.SaveChangesAsync(ct);
        return ToDto(q, new Dictionary<int, int>());
    }

    public async Task<OptionAdminDto> SaveOptionAsync(int? questionId, int? optionId, SaveOptionRequest req, CancellationToken ct)
    {
        Require(PricingManagementRules.ValidateOption(req.Label, req.Description, req.SortOrder), "option");
        ConditionOption o;
        if (optionId is null)
        {
            var qid = questionId ?? throw ApiException.Validation("questionId", "Choose a question.");
            if (!await db.ConditionQuestions.AnyAsync(q => q.Id == qid, ct)) throw ApiException.NotFound("Question");
            var baseCode = Slug.Code(req.Label); var code = baseCode; var n = 2;
            while (await db.ConditionOptions.AnyAsync(x => x.ConditionQuestionId == qid && x.Code == code, ct)) code = $"{baseCode}_{n++}";
            o = new ConditionOption { ConditionQuestionId = qid, Code = code };
            db.ConditionOptions.Add(o);
        }
        else o = await db.ConditionOptions.FirstOrDefaultAsync(x => x.Id == optionId, ct) ?? throw ApiException.NotFound("Answer option");

        o.Label = req.Label.Trim(); o.Description = string.IsNullOrWhiteSpace(req.Description) ? null : req.Description.Trim();
        o.IsActive = req.IsActive; o.SortOrder = req.SortOrder;
        await db.SaveChangesAsync(ct);
        return new OptionAdminDto(o.Id, o.ConditionQuestionId, o.Code, o.Label, o.Description, o.IsActive, o.SortOrder,
            await db.PricingRules.CountAsync(r => r.ConditionOptionId == o.Id, ct));
    }

    // ---------------- Pricing rules ----------------
    public async Task<List<PricingRuleAdminDto>> ListRulesAsync(int? optionId, int? questionId, CancellationToken ct)
    {
        var rules = await db.PricingRules.AsNoTracking()
            .Include(r => r.ConditionOption).ThenInclude(o => o!.Question)
            .Include(r => r.DeviceModel).Include(r => r.RequiresConditionOption)
            .Where(r => (optionId == null || r.ConditionOptionId == optionId) && (questionId == null || r.ConditionOption!.ConditionQuestionId == questionId))
            .OrderBy(r => r.ConditionOption!.Question!.SortOrder).ThenBy(r => r.ConditionOption!.SortOrder).ThenBy(r => r.Id)
            .ToListAsync(ct);
        return rules.Select(ToDto).ToList();
    }

    private static PricingRuleAdminDto ToDto(PricingRule r) => new(r.Id, r.ConditionOptionId, r.ConditionOption?.Label ?? "", r.ConditionOption?.Question?.Text ?? "",
        r.DeviceModelId, r.DeviceModel?.Name, r.Name, r.Kind, r.ValueKind, r.Value, r.OverlapGroup, r.RequiresConditionOptionId,
        r.RequiresConditionOption?.Label, r.CustomerMessage, r.IsActive, r.EffectiveFrom, r.EffectiveTo, r.UpdatedAt);

    private static object AuditView(PricingRule r) => new
    {
        r.Id, r.Name, r.Kind, r.ValueKind, r.Value, r.OverlapGroup, r.ConditionOptionId, r.RequiresConditionOptionId,
        r.DeviceModelId, r.CustomerMessage, r.IsActive, r.EffectiveFrom, r.EffectiveTo
    };

    public async Task<PricingRuleAdminDto> SaveRuleAsync(int? id, int adminId, SavePricingRuleRequest req, CancellationToken ct)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var from = PricingManagementRules.ToUtc(req.EffectiveFrom ?? now);
        DateTime? to = req.EffectiveTo is null ? null : PricingManagementRules.ToUtc(req.EffectiveTo.Value);
        Require(PricingManagementRules.ValidateRule(req.Name, req.Kind, req.ValueKind, req.Value, req.OverlapGroup, req.CustomerMessage, from, to), "rule");

        if (!await db.ConditionOptions.AnyAsync(o => o.Id == req.ConditionOptionId, ct)) throw ApiException.Validation("conditionOptionId", "Choose a valid answer option.");
        if (req.DeviceModelId is { } mid && !await db.DeviceModels.AnyAsync(m => m.Id == mid, ct)) throw ApiException.Validation("deviceModelId", "Choose a valid model.");
        if (req.RequiresConditionOptionId is { } rid)
        {
            if (rid == req.ConditionOptionId) throw ApiException.Validation("requiresConditionOptionId", "A rule cannot require its own answer.");
            if (!await db.ConditionOptions.AnyAsync(o => o.Id == rid, ct)) throw ApiException.Validation("requiresConditionOptionId", "Choose a valid required answer.");
        }

        var n = PricingManagementRules.Normalize(req.Kind, req.ValueKind, req.Value, req.OverlapGroup);
        PricingRule rule; object? before = null; string action;
        if (id is null) { rule = new PricingRule(); db.PricingRules.Add(rule); action = "Created"; }
        else
        {
            rule = await db.PricingRules.FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw ApiException.NotFound("Pricing rule");
            before = AuditView(rule); action = "Updated";
        }

        rule.ConditionOptionId = req.ConditionOptionId; rule.DeviceModelId = req.DeviceModelId; rule.Name = req.Name.Trim();
        rule.Kind = req.Kind; rule.ValueKind = n.ValueKind; rule.Value = n.Value; rule.OverlapGroup = n.OverlapGroup;
        rule.RequiresConditionOptionId = req.RequiresConditionOptionId;
        rule.CustomerMessage = string.IsNullOrWhiteSpace(req.CustomerMessage) ? null : req.CustomerMessage.Trim();
        rule.IsActive = req.IsActive; rule.EffectiveFrom = from; rule.EffectiveTo = to;

        var settings = await db.PricingSettings.FirstAsync(ct);
        settings.PricingVersion++;
        await db.SaveChangesAsync(ct);                       // first save gives a new rule its id

        db.PricingRuleAudits.Add(new PricingRuleAudit
        {
            PricingRuleId = rule.Id, Action = action, ChangedByAdminId = adminId, PricingVersionAfter = settings.PricingVersion,
            BeforeJson = before is null ? null : Json(before), AfterJson = Json(AuditView(rule))
        });
        await db.SaveChangesAsync(ct);

        var saved = (await ListRulesAsync(null, null, ct)).First(r => r.Id == rule.Id);
        return saved;
    }

    public async Task DeleteRuleAsync(int id, int adminId, CancellationToken ct)
    {
        var rule = await db.PricingRules.FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw ApiException.NotFound("Pricing rule");
        var settings = await db.PricingSettings.FirstAsync(ct);
        settings.PricingVersion++;
        db.PricingRuleAudits.Add(new PricingRuleAudit
        {
            PricingRuleId = rule.Id, Action = "Deleted", ChangedByAdminId = adminId, PricingVersionAfter = settings.PricingVersion,
            BeforeJson = Json(AuditView(rule))
        });
        db.PricingRules.Remove(rule);
        await db.SaveChangesAsync(ct);
    }

    // ---------------- Limits ----------------
    private static PricingSettingsDto ToDto(PricingSettings s) => new(s.MaxDeductionPercent, s.MaxDeductionAmount, s.MaxBonusPercent,
        s.MaxBonusAmount, s.MinimumEstimateAmount, s.PercentageBonusesEnabled, s.PricingVersion, s.Disclaimer);

    public async Task<PricingSettingsDto> GetSettingsAsync(CancellationToken ct) => ToDto(await db.PricingSettings.AsNoTracking().FirstAsync(ct));

    public async Task<PricingSettingsDto> SaveSettingsAsync(int adminId, SavePricingSettingsRequest req, CancellationToken ct)
    {
        Require(PricingManagementRules.ValidateSettings(req.MaxDeductionPercent, req.MaxDeductionAmount, req.MaxBonusPercent,
            req.MaxBonusAmount, req.MinimumEstimateAmount, req.Disclaimer), "settings");
        var s = await db.PricingSettings.FirstAsync(ct);
        var before = ToDto(s);
        s.MaxDeductionPercent = req.MaxDeductionPercent; s.MaxDeductionAmount = req.MaxDeductionAmount;
        s.MaxBonusPercent = req.MaxBonusPercent; s.MaxBonusAmount = req.MaxBonusAmount; s.MinimumEstimateAmount = req.MinimumEstimateAmount;
        s.PercentageBonusesEnabled = req.PercentageBonusesEnabled; s.Disclaimer = req.Disclaimer.Trim(); s.PricingVersion++;
        db.PricingRuleAudits.Add(new PricingRuleAudit
        {
            Action = "SettingsChanged", ChangedByAdminId = adminId, PricingVersionAfter = s.PricingVersion,
            BeforeJson = Json(before), AfterJson = Json(ToDto(s))
        });
        await db.SaveChangesAsync(ct);
        return ToDto(s);
    }

    // ---------------- Change history ----------------
    public async Task<PagedResult<PricingAuditDto>> AuditAsync(int? page, int? pageSize, CancellationToken ct)
    {
        var paging = PageRequest.Normalize(page, pageSize);
        var q = db.PricingRuleAudits.AsNoTracking();
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id).Skip(paging.Skip).Take(paging.PageSize)
            .Select(a => new PricingAuditDto(a.Id, a.PricingRuleId, a.Action, a.ChangedByAdminId, a.CreatedAt, a.BeforeJson, a.AfterJson, a.PricingVersionAfter))
            .ToListAsync(ct);
        return new PagedResult<PricingAuditDto>(items, paging.Page, paging.PageSize, total);
    }
}
