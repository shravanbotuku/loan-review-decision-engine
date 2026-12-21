using DecisionEngine;
using Xunit;

namespace DecisionEngine.Tests;

public class ScoringTests
{
    private static ScoreRequest Req(long amount, int term, string purpose) =>
        new("app-1", amount, term, purpose);

    [Fact]
    public void SmallShortSafePurpose_IsApproved()
    {
        // 50 + 20 (small) + 15 (short) + 10 (education) = 95
        var r = Scoring.Score(Req(300_000, 12, "education"));
        Assert.Equal(95, r.Score);
        Assert.Equal("approve", r.Recommendation);
    }

    [Fact]
    public void MiddleOfTheRoad_GoesToManualReview()
    {
        // 50 + 10 (moderate) + 0 (medium term) + 5 (debt-consolidation) = 65
        var r = Scoring.Score(Req(1_000_000, 36, "debt-consolidation"));
        Assert.Equal(65, r.Score);
        Assert.Equal("manual-review", r.Recommendation);
    }

    [Fact]
    public void LargeLongUnlistedPurpose_IsRejected()
    {
        // 50 - 10 (large) - 15 (long) - 10 (unlisted) = 15
        var r = Scoring.Score(Req(3_000_000, 72, "vacation"));
        Assert.Equal(15, r.Score);
        Assert.Equal("reject", r.Recommendation);
    }

    [Fact]
    public void AboveMaximumAmount_IsAlwaysRejected()
    {
        var r = Scoring.Score(Req(Scoring.MaxAmount + 1, 12, "education"));
        Assert.Equal("reject", r.Recommendation);
        Assert.Equal("amount above the maximum", r.Reason);
    }

    [Fact]
    public void PurposeIsCaseInsensitive()
    {
        var r = Scoring.Score(Req(300_000, 12, " Education "));
        Assert.Contains("low-risk purpose", r.Reason);
    }

    [Fact]
    public void Response_CarriesTheApplicationId()
    {
        Assert.Equal("app-1", Scoring.Score(Req(300_000, 12, "car")).ApplicationId);
    }

    [Theory]
    [InlineData(null, 1000, 12, "car")]
    [InlineData("app-1", 0, 12, "car")]
    [InlineData("app-1", -5, 12, "car")]
    [InlineData("app-1", 1000, 0, "car")]
    [InlineData("app-1", 1000, 361, "car")]
    [InlineData("app-1", 1000, 12, "")]
    [InlineData("app-1", 1000, 12, null)]
    public void BadInput_IsRejectedByValidate(string? id, long amount, int term, string? purpose)
    {
        Assert.NotNull(Scoring.Validate(new ScoreRequest(id, amount, term, purpose)));
    }

    [Fact]
    public void GoodInput_PassesValidate()
    {
        Assert.Null(Scoring.Validate(Req(1_000_000, 36, "car")));
    }
}
