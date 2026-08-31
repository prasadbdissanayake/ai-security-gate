namespace AiSecurityGate.Api.Models;

/// <summary>
/// One rule from Rules/security-rules.json. The same rule set is handed to the LLM
/// (as instructions) and, where a pattern is given, used directly by the static checker.
/// </summary>
public sealed record SecurityRule(
    string Id,
    string Description,
    Severity Severity,
    string? Pattern = null);
