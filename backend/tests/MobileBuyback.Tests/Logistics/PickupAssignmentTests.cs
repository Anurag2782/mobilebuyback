using MobileBuyback.Api.Domain.Entities;
using MobileBuyback.Api.Domain.Enums;
using MobileBuyback.Api.Logistics;
using Xunit;

namespace MobileBuyback.Tests.Logistics;

public class AssignmentRulesTests
{
    [Theory]
    [InlineData(PickupStatus.Requested)]
    [InlineData(PickupStatus.Confirmed)]
    public void An_open_pickup_can_be_given_to_an_active_agent(PickupStatus s) =>
        Assert.Empty(AssignmentRules.ValidateAssign(s, StaffRole.PickupAgent, true, null, 7));

    [Theory]
    [InlineData(PickupStatus.Completed)]
    [InlineData(PickupStatus.Cancelled)]
    public void A_finished_pickup_cannot_be_assigned(PickupStatus s) =>
        Assert.Single(AssignmentRules.ValidateAssign(s, StaffRole.PickupAgent, true, null, 7));

    [Fact] public void The_owner_account_is_not_a_pickup_agent() =>
        Assert.Contains("Choose a pickup agent.", AssignmentRules.ValidateAssign(PickupStatus.Confirmed, StaffRole.Admin, true, null, 1));
    [Fact] public void A_missing_agent_is_refused() =>
        Assert.Contains("Choose a pickup agent.", AssignmentRules.ValidateAssign(PickupStatus.Confirmed, null, false, null, 1));
    [Fact] public void A_switched_off_agent_is_refused() =>
        Assert.Single(AssignmentRules.ValidateAssign(PickupStatus.Confirmed, StaffRole.PickupAgent, false, null, 7));
    [Fact] public void Assigning_the_same_agent_again_is_refused() =>
        Assert.Single(AssignmentRules.ValidateAssign(PickupStatus.Confirmed, StaffRole.PickupAgent, true, 7, 7));
    [Fact] public void Moving_to_a_different_agent_is_allowed() =>
        Assert.Empty(AssignmentRules.ValidateAssign(PickupStatus.Confirmed, StaffRole.PickupAgent, true, 7, 8));

    [Fact] public void An_agent_can_finish_a_confirmed_pickup() => Assert.Empty(AssignmentRules.ValidateAgentComplete(PickupStatus.Confirmed));
    [Theory]
    [InlineData(PickupStatus.Requested)]
    [InlineData(PickupStatus.Completed)]
    [InlineData(PickupStatus.Cancelled)]
    public void An_agent_cannot_finish_any_other_pickup(PickupStatus s) => Assert.Single(AssignmentRules.ValidateAgentComplete(s));

    [Fact] public void A_valid_new_agent_has_no_problems() =>
        Assert.Empty(AssignmentRules.ValidateNewAgent("Ravi Kumar", "ravi@example.com", false, "98765 43210", true));
    [Fact] public void A_new_agent_needs_name_and_email_and_a_free_email()
    {
        Assert.Equal(2, AssignmentRules.ValidateNewAgent(" ", "nope", false, null, true).Count);
        Assert.Single(AssignmentRules.ValidateNewAgent("Ravi", "ravi@example.com", true, null, true));
    }
    [Fact] public void A_bad_phone_is_refused_but_no_phone_is_fine()
    {
        Assert.Single(AssignmentRules.ValidateNewAgent("Ravi", "ravi@example.com", false, "123", false));
        Assert.Empty(AssignmentRules.ValidateNewAgent("Ravi", "ravi@example.com", false, "", true));
    }
}

public class PickupCompletionTests
{
    private static readonly DateTime Now = new(2026, 12, 10, 8, 0, 0, DateTimeKind.Utc);
    private static PickupBooking WithAgent() => new()
    {
        Status = PickupStatus.Confirmed, AssignedAgentId = 7, AssignedAgentName = "Ravi",
        Assignments = { new PickupAssignment { AgentId = 7, AgentName = "Ravi", Status = AssignmentStatus.Active } },
    };

    [Fact] public void The_assigned_agent_gets_the_credit_even_if_the_owner_clicks_complete()
    {
        var b = WithAgent();
        PickupCompletion.Complete(b, actorId: 1, actorName: "Owner", Now);
        Assert.Equal(PickupStatus.Completed, b.Status);
        Assert.Equal(7, b.CollectedByAdminId); Assert.Equal("Ravi", b.CollectedByName); Assert.Equal(Now, b.CollectedAt);
        Assert.Equal(AssignmentStatus.Completed, b.Assignments[0].Status); Assert.Equal(Now, b.Assignments[0].EndedAt);
    }

    [Fact] public void With_nobody_assigned_the_person_who_completed_it_is_recorded()
    {
        var b = new PickupBooking { Status = PickupStatus.Confirmed };
        PickupCompletion.Complete(b, 1, "Owner", Now);
        Assert.Equal(1, b.CollectedByAdminId); Assert.Equal("Owner", b.CollectedByName);
    }

    [Fact] public void Cancelling_closes_the_active_assignment_and_keeps_it_as_history()
    {
        var b = WithAgent();
        PickupCompletion.EndAssignment(b, AssignmentStatus.Cancelled, Now);
        Assert.Single(b.Assignments); Assert.Equal(AssignmentStatus.Cancelled, b.Assignments[0].Status);
    }

    [Fact] public void Ending_with_no_active_assignment_does_nothing() => PickupCompletion.EndAssignment(new PickupBooking(), AssignmentStatus.Cancelled, Now);
}
