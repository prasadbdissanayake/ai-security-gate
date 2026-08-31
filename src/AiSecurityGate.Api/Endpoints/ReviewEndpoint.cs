using AiSecurityGate.Api.Models;
using AiSecurityGate.Api.Services;

namespace AiSecurityGate.Api.Endpoints;

public static class ReviewEndpoint
{
    public static void MapReviewEndpoint(this WebApplication app)
    {
        app.MapPost("/review", async (
            ReviewRequest request,
            ISecurityRuleProvider ruleProvider,
            VerdictAggregator aggregator,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.Diff))
            {
                return Results.BadRequest(new { error = "Diff must not be empty." });
            }

            var rules = ruleProvider.GetRules();
            var result = await aggregator.BuildVerdictAsync(request.Diff, rules, ct);

            return Results.Ok(result);
        })
        .WithName("ReviewDiff")
        .Produces<ReviewResponse>(StatusCodes.Status200OK)
        .ProducesValidationProblem();
    }
}
