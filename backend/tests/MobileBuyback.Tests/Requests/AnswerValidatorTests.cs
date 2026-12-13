using MobileBuyback.Api.Domain.Enums;
using MobileBuyback.Api.Quotes;
using Xunit;

namespace MobileBuyback.Tests.Requests;

public class AnswerValidatorTests
{
    // Q1 single required (options 1,2) ; Q2 multiple optional (options 3,4) ; Q3 single optional (option 5)
    private static readonly QuestionDef[] Questions =
    {
        new(1, "screen", "Screen?", SelectionType.Single, true, new[] { 1, 2 }),
        new(2, "issues", "Issues?", SelectionType.Multiple, false, new[] { 3, 4 }),
        new(3, "box", "Box?", SelectionType.Single, false, new[] { 5 })
    };

    [Fact]
    public void Valid_answers_have_no_errors() =>
        Assert.Empty(AnswerValidator.Validate(Questions, new[] { 1, 3, 4 }));

    [Fact]
    public void Missing_required_question_is_reported()
    {
        var errors = AnswerValidator.Validate(Questions, new[] { 3 });
        Assert.Equal(1, errors.Count);
        Assert.Contains("Screen?", errors[0]);
    }

    [Fact]
    public void Required_questions_are_not_enforced_on_the_customer_path() =>
        Assert.Empty(AnswerValidator.Validate(Questions, new int[0], enforceRequired: false));

    [Fact]
    public void Wrong_answers_are_still_rejected_when_required_is_not_enforced() =>
        Assert.Single(AnswerValidator.Validate(Questions, new[] { 1, 2 }, enforceRequired: false));

    [Fact]
    public void Two_answers_for_a_single_choice_question_are_rejected()
    {
        var errors = AnswerValidator.Validate(Questions, new[] { 1, 2 });
        Assert.Equal(1, errors.Count);
        Assert.Contains("Only one answer", errors[0]);
    }

    [Fact]
    public void Multiple_choice_allows_several_answers() =>
        Assert.Empty(AnswerValidator.Validate(Questions, new[] { 2, 3, 4 }));

    [Fact]
    public void Unknown_or_inactive_option_ids_are_rejected()
    {
        var errors = AnswerValidator.Validate(Questions, new[] { 1, 999 });
        Assert.Equal(1, errors.Count);
        Assert.Contains("999", errors[0]);
    }

    [Fact]
    public void Duplicate_ids_do_not_count_as_two_answers() =>
        Assert.Empty(AnswerValidator.Validate(Questions, new[] { 1, 1 }));

    [Fact]
    public void Disabled_questions_are_simply_not_in_the_list_so_they_are_not_required()
    {
        var onlyOptional = new QuestionDef[] { new(3, "box", "Box?", SelectionType.Single, false, new[] { 5 }) };
        Assert.Empty(AnswerValidator.Validate(onlyOptional, new int[0]));
    }
}
