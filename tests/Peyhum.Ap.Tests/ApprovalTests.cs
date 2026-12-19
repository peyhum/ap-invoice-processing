using Peyhum.Ap.Approval;
using Peyhum.Ap.Core;

namespace Peyhum.Ap.Tests;

public class ApprovalTests
{
    private static readonly ApprovalRouter Router = new(new ApprovalPolicy());

    [Fact]
    public void Any_error_blocks_the_invoice()
    {
        var decision = Router.Decide(TestData.CleanInvoice(), TestData.Po, [new Finding("math.total", Severity.Error, "")]);
        Assert.Equal(ApprovalOutcome.Blocked, decision.Outcome);
    }

    [Fact]
    public void Clean_matched_invoice_under_the_limit_is_auto_approved()
    {
        Assert.Equal(ApprovalOutcome.AutoApproved, Router.Decide(TestData.CleanInvoice(), TestData.Po, []).Outcome);
    }

    [Fact]
    public void Invoice_without_a_po_is_never_auto_approved()
    {
        var decision = Router.Decide(TestData.CleanInvoice(), po: null, []);
        Assert.Equal(ApprovalOutcome.NeedsApproval, decision.Outcome);
        Assert.Equal("location-manager", decision.ApproverRole);
    }

    [Fact]
    public void A_warning_sends_the_invoice_to_a_person()
    {
        var decision = Router.Decide(TestData.CleanInvoice(), TestData.Po, [new Finding("po.price_variance", Severity.Warning, "")]);
        Assert.Equal(ApprovalOutcome.NeedsApproval, decision.Outcome);
    }

    [Theory]
    [InlineData(3_000, "location-manager")]
    [InlineData(5_000, "location-manager")]
    [InlineData(5_000.01, "regional-manager")]
    [InlineData(80_000, "controller")]
    public void Larger_totals_go_to_more_senior_approvers(decimal total, string role)
    {
        var invoice = TestData.CleanInvoice() with { Total = total };
        Assert.Equal(role, Router.Decide(invoice, TestData.Po, []).ApproverRole);
    }

    [Fact]
    public void A_location_can_have_its_own_tiers()
    {
        var policy = new ApprovalPolicy
        {
            LocationTiers = new Dictionary<string, IReadOnlyList<ApprovalTier>>
            {
                ["Halifax"] = [new() { UpTo = null, Role = "halifax-gm" }],
            },
        };
        var invoice = TestData.CleanInvoice() with { BillToLocation = "Halifax", Total = 3_000m };

        Assert.Equal("halifax-gm", new ApprovalRouter(policy).Decide(invoice, TestData.Po, []).ApproverRole);
    }
}
