using MobileBuyback.Api.Domain.Enums;

namespace MobileBuyback.Api.Quotes;

/// <summary>Pure rules for the physical inspection: what may be edited, what is still missing, what changed. No database.</summary>
public static class InspectionRules
{
    /// <summary>Answers can be corrected until a final offer exists. To revise after an offer, move the request back to Under review first.</summary>
    public static bool StatusAllows(RequestStatus s) => s is RequestStatus.New or RequestStatus.UnderReview;

    public static List<string> ValidateProposed(IReadOnlyCollection<QuestionDef> defs, IReadOnlyDictionary<int, IReadOnlyList<int>> proposed)
    {
        var errors = new List<string>();
        foreach (var (qid, ids) in proposed)
        {
            var q = defs.FirstOrDefault(d => d.Id == qid);
            if (q is null) { errors.Add($"Question {qid} is not part of the questionnaire."); continue; }
            var distinct = ids.Distinct().ToList();
            foreach (var id in distinct.Where(id => !q.OptionIds.Contains(id))) errors.Add($"Option {id} is not an answer to: {q.Text}");
            if (q.SelectionType == SelectionType.Single && distinct.Count > 1) errors.Add($"Only one answer is allowed for: {q.Text}");
        }
        return errors;
    }

    /// <summary>Questions (among those proposed) whose set of chosen options really differs from the current one. Order does not matter.</summary>
    public static List<int> ChangedQuestions(IReadOnlyDictionary<int, IReadOnlyList<int>> current, IReadOnlyDictionary<int, IReadOnlyList<int>> proposed) =>
        proposed.Where(p => !(current.TryGetValue(p.Key, out var cur) ? cur : Array.Empty<int>()).ToHashSet().SetEquals(p.Value)).Select(p => p.Key).ToList();

    /// <summary>Mandatory-at-inspection questions that still have no answer.</summary>
    public static List<QuestionDef> MissingMandatory(IReadOnlyCollection<QuestionDef> defs, IReadOnlyDictionary<int, IReadOnlyList<int>> current) =>
        defs.Where(d => d.IsRequired && d.OptionIds.Count > 0 && !(current.TryGetValue(d.Id, out var v) && v.Any(d.OptionIds.Contains))).ToList();

    public static List<string> ValidateReason(bool changesACustomerAnswer, string? reason) =>
        changesACustomerAnswer && string.IsNullOrWhiteSpace(reason)
            ? new List<string> { "Write a short reason for changing what the customer answered." }
            : new List<string>();
}
