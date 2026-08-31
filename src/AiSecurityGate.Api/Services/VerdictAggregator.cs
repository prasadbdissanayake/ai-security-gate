using AiSecurityGate.Api.Models;

namespace AiSecurityGate.Api.Services;

/// <summary>
/// Merges static-rule findings and LLM findings into one response, and decides
/// pass/fail. This is where "critically review AI-generated output" becomes code:
/// the LLM's findings are informational, but anything a static rule confirms
/// (or that reaches High/Critical severity) fails the build.
/// </summary>
public sealed class VerdictAggregator
{
    private readonly IStaticChecker _staticChecker;
    private readonly ILlmReviewer _llmReviewer;

    public VerdictAggregator(IStaticChecker staticChecker, ILlmReviewer llmReviewer)
    {
        _staticChecker = staticChecker;
        _llmReviewer = llmReviewer;
    }

    public async Task<ReviewResponse> BuildVerdictAsync(
        string diff,
        IReadOnlyList<SecurityRule> rules,
        CancellationToken ct = default)
    {
        var staticFindings = _staticChecker.Check(diff);
        var llmFindings = await _llmReviewer.ReviewAsync(diff, rules, ct);

        var allFindings = staticFindings.Concat(llmFindings).ToList();
        var notes = new List<string>();

        var staticOnly = staticFindings.Count;
        var llmOnly = llmFindings.Count;
        var agreedFiles = staticFindings.Select(f => f.File)
            .Intersect(llmFindings.Select(f => f.File))
            .Count();

        notes.Add($"Static checker found {staticOnly} issue(s); LLM found {llmOnly} issue(s); " +
                  $"{agreedFiles} file(s) flagged by both.");

        var verdict = allFindings.Any(f => f.Severity is Severity.High or Severity.Critical)
            ? Verdict.Fail
            : Verdict.Pass;

        return new ReviewResponse(verdict, allFindings, notes);
    }
}
