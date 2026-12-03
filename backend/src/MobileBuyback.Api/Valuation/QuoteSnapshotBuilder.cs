using System.Text.Json;
using MobileBuyback.Api.Domain.Entities;

namespace MobileBuyback.Api.Valuation;

/// <summary>
/// Turns a calculation into an immutable QuoteSnapshot entity. Everything is copied as plain values/text
/// (names, labels, amounts, rule list), so later edits to prices, rules or names cannot change a saved quote.
/// </summary>
public static class QuoteSnapshotBuilder
{
    private static JsonSerializerOptions JsonOptions => SnapshotJson.Options;

    public static QuoteSnapshot Build(string brandName, string modelName, int ramGb, int storageGb,
        ValuationRequest request, ValuationResult result)
    {
        var answers = request.SelectedOptions.Select(o => new
        {
            questionCode = o.QuestionCode, questionText = o.QuestionText,
            optionCode = o.OptionCode, optionLabel = o.OptionLabel
        });

        return new QuoteSnapshot
        {
            BrandName = brandName,
            ModelName = modelName,
            RamGb = ramGb,
            StorageGb = storageGb,
            BaseValue = result.BaseValue,
            TotalDeductions = result.TotalDeductions,
            TotalBonuses = result.TotalBonuses,
            FinalEstimate = result.FinalEstimate ?? 0m,   // Outcome=Ineligible marks "no price"
            Outcome = result.Outcome,
            PricingVersion = result.PricingVersion,
            CalculatedAt = result.CalculatedAtUtc,
            AnswersJson = JsonSerializer.Serialize(answers, JsonOptions),
            AppliedRulesJson = JsonSerializer.Serialize(result.Lines, JsonOptions),
            WarningsJson = JsonSerializer.Serialize(result.Warnings.Concat(result.IneligibleReasons), JsonOptions)
        };
    }
}
