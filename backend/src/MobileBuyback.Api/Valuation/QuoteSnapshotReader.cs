using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using MobileBuyback.Api.Domain.Entities;
using MobileBuyback.Api.Domain.Enums;

namespace MobileBuyback.Api.Valuation;

internal static class SnapshotJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping   // keeps the rupee sign readable
    };
}

public record SnapshotAnswer(string QuestionCode, string QuestionText, string OptionCode, string OptionLabel);

public record SnapshotView(
    string BrandName, string ModelName, int RamGb, int StorageGb,
    decimal BaseValue, decimal TotalDeductions, decimal TotalBonuses, decimal FinalEstimate,
    QuoteOutcome Outcome, int PricingVersion, DateTime CalculatedAt,
    IReadOnlyList<SnapshotAnswer> Answers, IReadOnlyList<AppliedRuleLine> Rules, IReadOnlyList<string> Warnings);

/// <summary>Reads a stored QuoteSnapshot back into typed data (for the admin screen).</summary>
public static class QuoteSnapshotReader
{
    public static SnapshotView Read(QuoteSnapshot s) => new(
        s.BrandName, s.ModelName, s.RamGb, s.StorageGb, s.BaseValue, s.TotalDeductions, s.TotalBonuses, s.FinalEstimate,
        s.Outcome, s.PricingVersion, s.CalculatedAt,
        Parse<SnapshotAnswer>(s.AnswersJson), Parse<AppliedRuleLine>(s.AppliedRulesJson), Parse<string>(s.WarningsJson));

    private static List<T> Parse<T>(string json)
    {
        try { return JsonSerializer.Deserialize<List<T>>(json, SnapshotJson.Options) ?? new List<T>(); }
        catch (JsonException) { return new List<T>(); }   // a damaged snapshot must not break the admin page
    }
}
