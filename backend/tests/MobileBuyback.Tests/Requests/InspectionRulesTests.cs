using MobileBuyback.Api.Domain.Enums;
using MobileBuyback.Api.Quotes;
using Xunit;

namespace MobileBuyback.Tests.Requests;

public class InspectionRulesTests
{
    // Q1 screen: single, mandatory (options 1,2) ; Q2 issues: multiple, optional (3,4) ; Q3 imei check: single, mandatory (5,6)
    private static readonly QuestionDef[] Defs =
    {
        new(1, "screen", "Screen?", SelectionType.Single, true, new[] { 1, 2 }),
        new(2, "issues", "Issues?", SelectionType.Multiple, false, new[] { 3, 4 }),
        new(3, "imei", "IMEI matches?", SelectionType.Single, true, new[] { 5, 6 }),
    };
    private static IReadOnlyDictionary<int, IReadOnlyList<int>> Map(params (int q, int[] o)[] x) =>
        x.ToDictionary(t => t.q, t => (IReadOnlyList<int>)t.o);

    [Theory]
    [InlineData(RequestStatus.New)]
    [InlineData(RequestStatus.UnderReview)]
    public void Answers_can_be_corrected_before_an_offer_exists(RequestStatus s) => Assert.True(InspectionRules.StatusAllows(s));

    [Theory]
    [InlineData(RequestStatus.OfferMade)]
    [InlineData(RequestStatus.Accepted)]
    [InlineData(RequestStatus.Completed)]
    [InlineData(RequestStatus.Rejected)]
    [InlineData(RequestStatus.Cancelled)]
    public void Answers_are_locked_once_an_offer_exists_or_the_request_is_closed(RequestStatus s) => Assert.False(InspectionRules.StatusAllows(s));

    [Fact] public void Nothing_answered_means_every_mandatory_question_is_missing() =>
        Assert.Equal(new[] { 1, 3 }, InspectionRules.MissingMandatory(Defs, Map()).Select(q => q.Id).ToArray());

    [Fact] public void Optional_questions_are_never_missing() =>
        Assert.Empty(InspectionRules.MissingMandatory(Defs, Map((1, new[] { 1 }), (3, new[] { 5 }))));

    [Fact] public void Only_the_unanswered_mandatory_question_is_reported() =>
        Assert.Equal(new[] { 3 }, InspectionRules.MissingMandatory(Defs, Map((1, new[] { 2 }))).Select(q => q.Id).ToArray());

    [Fact] public void An_empty_answer_counts_as_missing() =>
        Assert.Equal(new[] { 1, 3 }, InspectionRules.MissingMandatory(Defs, Map((1, new int[0]), (3, new int[0]))).Select(q => q.Id).ToArray());

    [Fact] public void A_changed_answer_is_detected() =>
        Assert.Equal(new[] { 1 }, InspectionRules.ChangedQuestions(Map((1, new[] { 1 })), Map((1, new[] { 2 }))).ToArray());

    [Fact] public void The_same_answer_is_not_a_change() =>
        Assert.Empty(InspectionRules.ChangedQuestions(Map((1, new[] { 1 }), (2, new[] { 3, 4 })), Map((1, new[] { 1 }), (2, new[] { 4, 3 }))));

    [Fact] public void Answering_a_question_that_had_no_answer_is_a_change() =>
        Assert.Equal(new[] { 3 }, InspectionRules.ChangedQuestions(Map((1, new[] { 1 })), Map((3, new[] { 5 }))).ToArray());

    [Fact] public void Clearing_an_answer_is_a_change() =>
        Assert.Equal(new[] { 2 }, InspectionRules.ChangedQuestions(Map((2, new[] { 3 })), Map((2, new int[0]))).ToArray());

    [Fact] public void Only_the_questions_that_were_sent_are_compared() =>
        Assert.Empty(InspectionRules.ChangedQuestions(Map((1, new[] { 1 }), (2, new[] { 3 })), Map((1, new[] { 1 }))));

    [Fact] public void Valid_answers_pass() => Assert.Empty(InspectionRules.ValidateProposed(Defs, Map((1, new[] { 2 }), (2, new[] { 3, 4 }), (3, new int[0]))));
    [Fact] public void An_unknown_question_is_rejected() => Assert.Single(InspectionRules.ValidateProposed(Defs, Map((99, new[] { 1 }))));
    [Fact] public void An_option_from_another_question_is_rejected() => Assert.Single(InspectionRules.ValidateProposed(Defs, Map((1, new[] { 3 }))));
    [Fact] public void Two_answers_to_a_single_choice_question_are_rejected() => Assert.Single(InspectionRules.ValidateProposed(Defs, Map((1, new[] { 1, 2 }))));

    [Fact] public void Changing_what_the_customer_said_needs_a_reason()
    {
        Assert.Single(InspectionRules.ValidateReason(true, "  "));
        Assert.Single(InspectionRules.ValidateReason(true, null));
        Assert.Empty(InspectionRules.ValidateReason(true, "Screen has a crack the customer missed"));
    }
    [Fact] public void Filling_in_an_unanswered_question_needs_no_reason() => Assert.Empty(InspectionRules.ValidateReason(false, null));
}
