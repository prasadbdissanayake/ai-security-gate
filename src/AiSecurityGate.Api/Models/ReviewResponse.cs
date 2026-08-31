namespace AiSecurityGate.Api.Models;

public enum Verdict
{
    Pass,
    Fail
}

public sealed record ReviewResponse(
    Verdict Verdict,
    IReadOnlyList<Finding> Findings,
    IReadOnlyList<string> Notes);
