using MobileBuyback.Api.Domain.Enums;
using MobileBuyback.Api.Valuation;

namespace MobileBuyback.Tests.Valuation;

/// <summary>Small helpers so each test reads like a business rule.</summary>
internal static class Fx
{
    public static readonly DateTime Now = new(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);

    public static ValuationSettings Settings(
        decimal maxDedPct = 70m, decimal? maxDedAmt = null, decimal maxBonusPct = 10m, decimal? maxBonusAmt = null,
        decimal minEstimate = 0m, bool pctBonus = true) =>
        new(maxDedPct, maxDedAmt, maxBonusPct, maxBonusAmt, minEstimate, pctBonus, 7, "Indicative only.");

    public static SelectedOption Opt(int id) => new(id, $"q{id}", $"Question {id}", $"o{id}", $"Option {id}");

    public static RuleDefinition Rule(int id, int optionId, RuleKind kind, ValueKind vk = ValueKind.Percentage,
        decimal value = 0m, string? group = null, int? requires = null, int? model = null, bool active = true,
        DateTime? from = null, DateTime? to = null, string? message = null, string? name = null) =>
        new(id, optionId, model, name ?? $"Rule {id}", kind, vk, value, group, requires, message, active,
            from ?? new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), to);

    public static RuleDefinition Ded(int id, int optionId, decimal pct, string? group = null) =>
        Rule(id, optionId, RuleKind.Deduction, ValueKind.Percentage, pct, group);

    public static RuleDefinition FixedDed(int id, int optionId, decimal amount) =>
        Rule(id, optionId, RuleKind.Deduction, ValueKind.Fixed, amount);

    public static ValuationRequest Request(decimal baseValue, int[] optionIds, int model = 1, DateTime? at = null) =>
        new(baseValue, model, optionIds.Select(Opt).ToList(), at ?? Now);

    public static ValuationResult Calc(decimal baseValue, int[] optionIds, RuleDefinition[] rules,
        ValuationSettings? settings = null, int model = 1, DateTime? at = null) =>
        ValuationEngine.Calculate(Request(baseValue, optionIds, model, at), rules, settings ?? Settings());
}
