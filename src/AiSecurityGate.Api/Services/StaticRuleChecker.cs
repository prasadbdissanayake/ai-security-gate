using System.Text.RegularExpressions;
using AiSecurityGate.Api.Models;

namespace AiSecurityGate.Api.Services;

/// <summary>
/// Deterministic, regex-based checks over the added lines of a unified diff.
/// Only rules that define a Pattern are evaluated here; rules that need semantic
/// understanding (e.g. MISSING_AUTHORIZE) are left to the LLM reviewer.
/// This exists so the LLM's findings are never the only signal: VerdictAggregator
/// cross-checks the two, which is the point of the whole exercise.
/// </summary>
public sealed class StaticRuleChecker : IStaticChecker
{
    private readonly ISecurityRuleProvider _ruleProvider;

    public StaticRuleChecker(ISecurityRuleProvider ruleProvider)
    {
        _ruleProvider = ruleProvider;
    }

    public IReadOnlyList<Finding> Check(string diff)
    {
        var findings = new List<Finding>();
        var rules = _ruleProvider.GetRules()
            .Where(r => !string.IsNullOrWhiteSpace(r.Pattern))
            .Select(r => (Rule: r, Regex: new Regex(r.Pattern!, RegexOptions.Compiled)))
            .ToList();

        string currentFile = "(unknown)";
        int currentNewLine = 0;

        foreach (var rawLine in diff.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');

            // Track which file we're in: "+++ b/path/to/File.cs"
            if (line.StartsWith("+++ "))
            {
                currentFile = ExtractFilePath(line);
                continue;
            }

            // Track line numbers: "@@ -12,6 +15,8 @@ ..."
            if (line.StartsWith("@@"))
            {
                currentNewLine = ExtractStartingLine(line);
                continue;
            }

            // Skip diff metadata lines
            if (line.StartsWith("---") || line.StartsWith("diff ") || line.StartsWith("index "))
            {
                continue;
            }

            if (line.StartsWith("+"))
            {
                var content = line[1..];

                foreach (var (rule, regex) in rules)
                {
                    if (regex.IsMatch(content))
                    {
                        findings.Add(new Finding(
                            File: currentFile,
                            Line: currentNewLine,
                            Issue: rule.Description,
                            Severity: rule.Severity,
                            Source: FindingSource.StaticRule));
                    }
                }

                currentNewLine++;
            }
            else if (!line.StartsWith("-"))
            {
                // context line, still consumes a line number in the new file
                currentNewLine++;
            }
        }

        return findings;
    }

    private static string ExtractFilePath(string plusPlusPlusLine)
    {
        // "+++ b/src/Foo.cs" -> "src/Foo.cs"; "+++ /dev/null" -> "/dev/null"
        var raw = plusPlusPlusLine.Substring(4).Trim();
        return raw.StartsWith("b/") ? raw[2..] : raw;
    }

    private static int ExtractStartingLine(string hunkHeader)
    {
        // "@@ -12,6 +15,8 @@ optional context" -> 15
        var match = Regex.Match(hunkHeader, @"\+(\d+)");
        return match.Success ? int.Parse(match.Groups[1].Value) : 0;
    }
}
