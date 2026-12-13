using MobileBuyback.Api.Domain.Enums;

namespace MobileBuyback.Api.Quotes;

/// <summary>An active question with its active option ids (what the customer is allowed to answer).</summary>
public record QuestionDef(int Id, string Code, string Text, SelectionType SelectionType, bool IsRequired, IReadOnlyCollection<int> OptionIds);

/// <summary>Checks the customer's selected option ids against the active questionnaire. Pure logic, no database.</summary>
public static class AnswerValidator
{
    /// <param name="enforceRequired">true = every IsRequired question must be answered. The customer path passes false (nothing is compulsory online); IsRequired then means "mandatory at inspection".</param>
    public static List<string> Validate(IReadOnlyCollection<QuestionDef> questions, IReadOnlyCollection<int> selectedOptionIds, bool enforceRequired = true)
    {
        var errors = new List<string>();
        var selected = selectedOptionIds.Distinct().ToList();
        var allKnown = questions.SelectMany(q => q.OptionIds).ToHashSet();

        foreach (var id in selected.Where(id => !allKnown.Contains(id)))
            errors.Add($"Option {id} is not a valid answer.");

        foreach (var q in questions)
        {
            var picked = selected.Count(id => q.OptionIds.Contains(id));
            if (picked == 0 && q.IsRequired && enforceRequired) errors.Add($"Please answer: {q.Text}");
            if (picked > 1 && q.SelectionType == SelectionType.Single) errors.Add($"Only one answer is allowed for: {q.Text}");
        }
        return errors;
    }
}
