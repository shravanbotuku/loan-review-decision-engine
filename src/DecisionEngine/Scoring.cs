namespace DecisionEngine;

// What the caller (loan-review api) sends. amount is in cents.
public record ScoreRequest(string? ApplicationId, long Amount, int TermMonths, string? Purpose);

// What we answer. Recommendation is "approve", "reject" or "manual-review".
public record ScoreResponse(string ApplicationId, int Score, string Recommendation, string Reason);

// The scoring rules. Plain on purpose: start at 50 points, add or remove points per
// rule, then turn the total into a recommendation. Synthetic rules, not real credit policy.
public static class Scoring
{
    public const long MaxAmount = 10_000_000; // 100,000.00 in cents: above this we always reject
    public const int MaxTermMonths = 360;

    // Returns an error text when the input is not usable, otherwise null.
    public static string? Validate(ScoreRequest r)
    {
        if (string.IsNullOrWhiteSpace(r.ApplicationId) || r.ApplicationId.Length > 64)
            return "applicationId is required (max 64 characters)";
        if (r.Amount <= 0)
            return "amount must be greater than 0 (cents)";
        if (r.TermMonths < 1 || r.TermMonths > MaxTermMonths)
            return $"termMonths must be between 1 and {MaxTermMonths}";
        if (string.IsNullOrWhiteSpace(r.Purpose) || r.Purpose.Length > 64)
            return "purpose is required (max 64 characters)";
        return null;
    }

    // Call Validate first; this assumes a valid request.
    public static ScoreResponse Score(ScoreRequest r)
    {
        var reasons = new List<string>();
        var score = 50;

        // Rule 1: smaller loans are less risky.
        if (r.Amount <= 500_000) { score += 20; reasons.Add("small amount"); }
        else if (r.Amount <= 2_000_000) { score += 10; reasons.Add("moderate amount"); }
        else if (r.Amount <= 5_000_000) { score -= 10; reasons.Add("large amount"); }
        else { score -= 25; reasons.Add("very large amount"); }

        // Rule 2: shorter terms are less risky.
        if (r.TermMonths <= 24) { score += 15; reasons.Add("short term"); }
        else if (r.TermMonths <= 60) { score += 0; reasons.Add("medium term"); }
        else { score -= 15; reasons.Add("long term"); }

        // Rule 3: some purposes are safer than others. Anything unknown costs points.
        switch (r.Purpose!.Trim().ToLowerInvariant())
        {
            case "education":
            case "home-improvement":
                score += 10; reasons.Add("low-risk purpose"); break;
            case "debt-consolidation":
            case "car":
                score += 5; reasons.Add("common purpose"); break;
            default:
                score -= 10; reasons.Add("unlisted purpose"); break;
        }

        score = Math.Clamp(score, 0, 100);

        // Hard rule: above the maximum amount we reject, whatever the score.
        if (r.Amount > MaxAmount)
            return new ScoreResponse(r.ApplicationId!, score, "reject", "amount above the maximum");

        var recommendation = score >= 70 ? "approve" : score < 40 ? "reject" : "manual-review";
        return new ScoreResponse(r.ApplicationId!, score, recommendation, string.Join(", ", reasons));
    }
}
