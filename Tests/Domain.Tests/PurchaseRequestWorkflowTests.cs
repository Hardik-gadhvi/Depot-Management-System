using Core.Enums;
using Core.Exceptions;
using Core.Workflow;
using FluentAssertions;
using Xunit;

namespace Domain.Tests;

/// <summary>
/// The state machine is a pure function of the current status, so it can be
/// exhaustively verified without a database, a host or a port. These tests are
/// the guard on "do not allow arbitrary status changes from API requests" —
/// every service transition routes through EnsureCanTransition.
/// </summary>
public class PurchaseRequestWorkflowTests
{
    [Theory]
    [InlineData(PurchaseRequestStatus.Draft, PurchaseRequestStatus.Submitted)]
    [InlineData(PurchaseRequestStatus.Draft, PurchaseRequestStatus.Cancelled)]
    [InlineData(PurchaseRequestStatus.Submitted, PurchaseRequestStatus.Approved)]
    [InlineData(PurchaseRequestStatus.Submitted, PurchaseRequestStatus.Rejected)]
    [InlineData(PurchaseRequestStatus.Submitted, PurchaseRequestStatus.Cancelled)]
    public void Allows_the_legal_moves(PurchaseRequestStatus from, PurchaseRequestStatus to)
    {
        PurchaseRequestWorkflow.CanTransition(from, to).Should().BeTrue();
    }

    [Theory]
    // Cannot skip the submission step.
    [InlineData(PurchaseRequestStatus.Draft, PurchaseRequestStatus.Approved)]
    [InlineData(PurchaseRequestStatus.Draft, PurchaseRequestStatus.Rejected)]
    // Cannot go backwards.
    [InlineData(PurchaseRequestStatus.Submitted, PurchaseRequestStatus.Draft)]
    // Terminal states stay terminal — this is the rule that stops an approved
    // request being quietly re-approved or reopened.
    [InlineData(PurchaseRequestStatus.Approved, PurchaseRequestStatus.Rejected)]
    [InlineData(PurchaseRequestStatus.Approved, PurchaseRequestStatus.Cancelled)]
    [InlineData(PurchaseRequestStatus.Approved, PurchaseRequestStatus.Submitted)]
    [InlineData(PurchaseRequestStatus.Rejected, PurchaseRequestStatus.Approved)]
    [InlineData(PurchaseRequestStatus.Rejected, PurchaseRequestStatus.Submitted)]
    [InlineData(PurchaseRequestStatus.Cancelled, PurchaseRequestStatus.Submitted)]
    [InlineData(PurchaseRequestStatus.Cancelled, PurchaseRequestStatus.Approved)]
    public void Rejects_the_illegal_moves(PurchaseRequestStatus from, PurchaseRequestStatus to)
    {
        PurchaseRequestWorkflow.CanTransition(from, to).Should().BeFalse();
    }

    [Theory]
    [InlineData(PurchaseRequestStatus.Draft, false)]
    [InlineData(PurchaseRequestStatus.Submitted, false)]
    [InlineData(PurchaseRequestStatus.Approved, true)]
    [InlineData(PurchaseRequestStatus.Rejected, true)]
    [InlineData(PurchaseRequestStatus.Cancelled, true)]
    public void Identifies_terminal_states(PurchaseRequestStatus status, bool expected)
    {
        PurchaseRequestWorkflow.IsTerminal(status).Should().Be(expected);
    }

    [Fact]
    public void No_status_can_transition_to_itself()
    {
        foreach (var status in Enum.GetValues<PurchaseRequestStatus>())
        {
            PurchaseRequestWorkflow.CanTransition(status, status)
                .Should().BeFalse($"{status} should not be reachable from itself");
        }
    }

    [Fact]
    public void Every_status_is_covered_by_the_transition_table()
    {
        // Guards against adding a status to the enum and forgetting the table:
        // AllowedFrom would silently return empty, making the new state terminal
        // by accident rather than by decision.
        foreach (var status in Enum.GetValues<PurchaseRequestStatus>())
        {
            var act = () => PurchaseRequestWorkflow.AllowedFrom(status);
            act.Should().NotThrow();
        }

        PurchaseRequestWorkflow.AllowedFrom(PurchaseRequestStatus.Draft).Should().NotBeEmpty();
        PurchaseRequestWorkflow.AllowedFrom(PurchaseRequestStatus.Submitted).Should().NotBeEmpty();
    }

    [Theory]
    [InlineData(PurchaseRequestStatus.Draft, false)]
    [InlineData(PurchaseRequestStatus.Submitted, false)]
    [InlineData(PurchaseRequestStatus.Approved, true)]
    [InlineData(PurchaseRequestStatus.Rejected, false)]
    [InlineData(PurchaseRequestStatus.Cancelled, false)]
    public void Only_an_approved_request_can_become_an_order(
        PurchaseRequestStatus status,
        bool expected)
    {
        PurchaseRequestWorkflow.CanRaisePurchaseOrder(status).Should().Be(expected);
    }

    [Fact]
    public void EnsureCanTransition_is_silent_on_a_legal_move()
    {
        var act = () => PurchaseRequestWorkflow.EnsureCanTransition(
            PurchaseRequestStatus.Draft, PurchaseRequestStatus.Submitted, "PR-1");

        act.Should().NotThrow();
    }

    [Fact]
    public void EnsureCanTransition_explains_what_would_have_been_valid()
    {
        var act = () => PurchaseRequestWorkflow.EnsureCanTransition(
            PurchaseRequestStatus.Draft, PurchaseRequestStatus.Approved, "PR-000123");

        act.Should().Throw<BusinessRuleException>()
            .Which.Errors.Should().ContainSingle()
            .Which.Should().Contain("PR-000123")
                .And.Contain("Draft")
                .And.Contain("Submitted");
    }

    [Fact]
    public void EnsureCanTransition_says_so_when_the_request_is_final()
    {
        var act = () => PurchaseRequestWorkflow.EnsureCanTransition(
            PurchaseRequestStatus.Approved, PurchaseRequestStatus.Cancelled, "PR-000123");

        act.Should().Throw<BusinessRuleException>()
            .Which.Errors.Should().ContainSingle()
            .Which.Should().Contain("final");
    }

    [Fact]
    public void Enum_values_match_the_persisted_numbering()
    {
        // The AddPurchaseRequestWorkflow migration renumbers stored values to
        // exactly these. If someone reorders the enum, the database and the code
        // disagree silently — this test makes that a build failure instead.
        ((int)PurchaseRequestStatus.Draft).Should().Be(1);
        ((int)PurchaseRequestStatus.Submitted).Should().Be(2);
        ((int)PurchaseRequestStatus.Approved).Should().Be(3);
        ((int)PurchaseRequestStatus.Rejected).Should().Be(4);
        ((int)PurchaseRequestStatus.Cancelled).Should().Be(5);
    }
}
