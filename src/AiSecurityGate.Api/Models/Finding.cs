namespace AiSecurityGate.Api.Models;

public enum Severity
{
    Low,
    Medium,
    High,
    Critical
}

public enum FindingSource
{
    StaticRule,
    Llm
}

/// <summary>
/// A single issue found in the diff, by either the static checker or the LLM reviewer.
/// </summary>
public sealed record Finding(
    string File,
    int? Line,
    string Issue,
    Severity Severity,
    FindingSource Source);
