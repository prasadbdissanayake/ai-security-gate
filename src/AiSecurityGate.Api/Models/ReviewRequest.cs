namespace AiSecurityGate.Api.Models;

/// <summary>
/// Incoming payload for POST /review.
/// Diff is a unified git diff (e.g. output of `git diff origin/main...HEAD`).
/// </summary>
public sealed record ReviewRequest(string Diff, string? PullRequestId = null);
