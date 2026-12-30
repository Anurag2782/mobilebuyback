using Microsoft.EntityFrameworkCore;
using MobileBuyback.Api.Common;
using MobileBuyback.Api.Data;
using MobileBuyback.Api.Domain.Enums;
using MobileBuyback.Api.Dtos;
using MobileBuyback.Api.Valuation;

namespace MobileBuyback.Api.Quotes;

/// <summary>Everything produced by one authoritative server-side calculation.</summary>
public record QuoteComputation(
    int VariantId, string Brand, string Model, int RamGb, int StorageGb,
    ValuationRequest Request, ValuationResult Result, IReadOnlyDictionary<int, int> RuleOptionIds);

/// <summary>
/// Loads the variant, questionnaire, rules and settings from the database, validates the answers and runs the
/// ValuationEngine. Used by BOTH the "calculate" endpoint and the "submit" endpoint, so the server price is the only price.
/// </summary>
public class QuoteService(AppDbContext db, TimeProvider time)
{
    public async Task<QuoteComputation> ComputeAsync(int variantId, IReadOnlyCollection<int> optionIds, CancellationToken ct)
    {
        var variant = await db.DeviceVariants.AsNoTracking()
            .Include(v => v.DeviceModel).ThenInclude(m => m!.Brand)
            .FirstOrDefaultAsync(v => v.Id == variantId && v.IsActive
                                      && v.DeviceModel!.IsActive && v.DeviceModel.Brand!.IsActive, ct)
            ?? throw ApiException.NotFound("This phone variant");

        if (variant.BaseBuybackValue <= 0)
            throw new ApiException(422, "Price unavailable",
                "This phone is not being bought online right now. Please contact the store.");

        // Active questions with their active options only.
        var questions = (await db.ConditionQuestions.AsNoTracking().Where(q => q.IsActive)
                .Include(q => q.Options).OrderBy(q => q.SortOrder).ToListAsync(ct))
            .Where(q => AnswerValidator.AppliesToModel(q.ModelKeywords, variant.DeviceModel!.Name))
            .Select(q => (Question: q, Options: q.Options.Where(o => o.IsActive).ToList()))
            .ToList();

        var defs = questions
            .Select(x => new QuestionDef(x.Question.Id, x.Question.Code, x.Question.Text, x.Question.SelectionType,
                x.Question.IsRequired, x.Options.Select(o => o.Id).ToList(), x.Question.ShowWhenOptionId))
            .ToList();

        var distinctIds = optionIds.Distinct().ToList();
        var problems = AnswerValidator.Validate(defs, distinctIds, enforceRequired: false);   // nothing is compulsory online
        if (problems.Count > 0) throw ApiException.Validation("optionIds", problems.ToArray());

        // Answers to follow-up questions that no longer apply do not count.
        var visible = AnswerValidator.VisibleQuestions(defs, distinctIds);
        var hidden = defs.Where(d => !visible.Contains(d.Id)).SelectMany(d => d.OptionIds).ToHashSet();
        distinctIds = distinctIds.Where(id => !hidden.Contains(id)).ToList();

        var selected = questions
            .SelectMany(x => x.Options.Where(o => distinctIds.Contains(o.Id))
                .Select(o => new SelectedOption(o.Id, x.Question.Code, x.Question.Text, o.Code, o.Label)))
            .ToList();

        var ruleRows = await db.PricingRules.AsNoTracking()
            .Where(r => r.IsActive && distinctIds.Contains(r.ConditionOptionId)).ToListAsync(ct);
        var rules = ruleRows
            .Select(r => new RuleDefinition(r.Id, r.ConditionOptionId, r.DeviceModelId, r.Name, r.Kind, r.ValueKind, r.Value,
                r.OverlapGroup, r.RequiresConditionOptionId, r.CustomerMessage, r.IsActive, r.EffectiveFrom, r.EffectiveTo))
            .ToList();

        var s = await db.PricingSettings.AsNoTracking().FirstAsync(ct);
        var settings = new ValuationSettings(s.MaxDeductionPercent, s.MaxDeductionAmount, s.MaxBonusPercent,
            s.MaxBonusAmount, s.MinimumEstimateAmount, s.PercentageBonusesEnabled, s.PricingVersion, s.Disclaimer);

        var request = new ValuationRequest(variant.BaseBuybackValue, variant.DeviceModelId, selected,
            time.GetUtcNow().UtcDateTime);
        var result = ValuationEngine.Calculate(request, rules, settings);

        // Skipped questions are fine: the estimate simply starts from the base price and is flagged for physical inspection.
        var askable = defs.Where(d => d.OptionIds.Count > 0 && visible.Contains(d.Id)).ToList();
        var skipped = askable.Count(d => !d.OptionIds.Any(distinctIds.Contains));
        if (skipped > 0 && result.Outcome != QuoteOutcome.Ineligible)
        {
            var note = skipped == askable.Count
                ? "You did not answer any condition questions, so this estimate is the base price. The store will check your phone and make the final offer after inspection."
                : $"{skipped} question(s) were skipped. The store will check them when it inspects your phone.";
            result = result with { Outcome = QuoteOutcome.ManualReviewRequired, Warnings = result.Warnings.Append(note).ToList() };
        }

        return new QuoteComputation(variant.Id, variant.DeviceModel!.Brand!.Name, variant.DeviceModel.Name,
            variant.RamGb, variant.StorageGb, request, result,
            ruleRows.ToDictionary(r => r.Id, r => r.ConditionOptionId));
    }

    /// <summary>Customer-facing view: only charged lines, labelled with the question and answer text.</summary>
    public static QuoteResponse ToResponse(QuoteComputation c)
    {
        var byOption = c.Request.SelectedOptions.ToDictionary(o => o.OptionId);
        QuoteLineDto ToLine(AppliedRuleLine l)
        {
            var o = byOption[c.RuleOptionIds[l.RuleId]];
            return new QuoteLineDto(o.QuestionText, o.OptionLabel, l.Amount);
        }
        var charged = c.Result.Lines.Where(l => l.Applied && l.Amount > 0).ToList();
        var r = c.Result;
        return new QuoteResponse(c.VariantId, c.Brand, c.Model, c.RamGb, c.StorageGb, r.Outcome, r.BaseValue,
            charged.Where(l => l.Kind == RuleKind.Deduction).Select(ToLine).ToList(),
            charged.Where(l => l.Kind == RuleKind.Bonus).Select(ToLine).ToList(),
            r.TotalDeductions, r.TotalBonuses, r.FinalEstimate, r.Warnings, r.IneligibleReasons,
            r.DeductionCapApplied, r.BonusCapApplied, r.Disclaimer);
    }
}
