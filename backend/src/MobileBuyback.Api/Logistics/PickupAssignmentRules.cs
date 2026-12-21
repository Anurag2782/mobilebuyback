using MobileBuyback.Api.Domain.Entities;
using MobileBuyback.Api.Domain.Enums;

namespace MobileBuyback.Api.Logistics;

/// <summary>Pure rules for giving a pickup to an agent and for the agent finishing it. No database, so they are easy to test.</summary>
public static class AssignmentRules
{
    public static List<string> ValidateAssign(PickupStatus pickup, StaffRole? agentRole, bool agentActive, int? currentAgentId, int newAgentId)
    {
        var errors = new List<string>();
        if (pickup is not (PickupStatus.Requested or PickupStatus.Confirmed))
            errors.Add($"A {pickup.ToString().ToLowerInvariant()} pickup cannot be given to an agent.");
        if (agentRole != StaffRole.PickupAgent) errors.Add("Choose a pickup agent.");
        else if (!agentActive) errors.Add("This agent is switched off. Choose another agent or switch the agent on first.");
        if (currentAgentId == newAgentId) errors.Add("This pickup is already assigned to that agent.");
        return errors;
    }

    /// <summary>An agent may only finish their OWN pickup. Being given the pickup is the owner's go-ahead: the agent need not wait for a separate confirmation.</summary>
    public static List<string> ValidateAgentComplete(PickupStatus pickup)
    {
        var errors = new List<string>();
        if (pickup is not (PickupStatus.Requested or PickupStatus.Confirmed)) errors.Add($"This pickup is already {pickup.ToString().ToLowerInvariant()}.");
        return errors;
    }

    /// <summary>
    /// May the agent mark the phone as collected NOW? Never when the customer declined, never before the inspection is complete,
    /// and when agents buy phones, only once the customer has agreed to the offer.
    /// </summary>
    public static List<string> ValidateCollect(PickupStatus pickup, RequestStatus request, bool inspectionDone, bool agentCanBuy)
    {
        var errors = ValidateAgentComplete(pickup);
        if (errors.Count > 0) return errors;
        if (request is RequestStatus.Rejected or RequestStatus.Cancelled)
            return new List<string> { $"The customer declined (the request is {request.ToString().ToLowerInvariant()}), so there is nothing to collect." };
        if (!inspectionDone) errors.Add("Complete the inspection first: answers, phone photos and ID proof.");
        if (agentCanBuy && request is not (RequestStatus.Accepted or RequestStatus.Completed))
            errors.Add("Finish the purchase first: make the offer and get the customer's agreement.");
        return errors;
    }

    public static List<string> ValidateNewAgent(string? name, string? email, bool emailTaken, string? phone, bool phoneValid)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length < 2) errors.Add("Enter the agent's name.");
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@') || email.Trim().Length > 200) errors.Add("Enter a valid email address (the agent logs in with it).");
        else if (emailTaken) errors.Add("Someone already uses this email address.");
        if (!string.IsNullOrWhiteSpace(phone) && !phoneValid) errors.Add("Enter a valid 10-digit mobile number or leave it empty.");
        return errors;
    }
}

/// <summary>Changes made to a booking and its assignment rows when a pickup ends.</summary>
public static class PickupCompletion
{
    /// <summary>The agent who was assigned gets the credit for the collection; with nobody assigned the person who clicked does.</summary>
    public static void Complete(PickupBooking b, int actorId, string actorName, DateTime nowUtc)
    {
        var active = b.Assignments.FirstOrDefault(a => a.Status == AssignmentStatus.Active);
        if (active is not null)
        {
            active.Status = AssignmentStatus.Completed; active.EndedAt = nowUtc;
            b.CollectedByAdminId = active.AgentId; b.CollectedByName = active.AgentName;
        }
        else { b.CollectedByAdminId = actorId; b.CollectedByName = actorName; }
        b.CollectedAt = nowUtc;
        b.Status = PickupStatus.Completed;
    }

    public static void EndAssignment(PickupBooking b, AssignmentStatus how, DateTime nowUtc)
    {
        var active = b.Assignments.FirstOrDefault(a => a.Status == AssignmentStatus.Active);
        if (active is null) return;
        active.Status = how; active.EndedAt = nowUtc;
    }
}
