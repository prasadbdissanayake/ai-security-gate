using AiSecurityGate.Api.Models;
using AiSecurityGate.Api.Services;
using Xunit;

namespace AiSecurityGate.Tests;

/// <summary>
/// Rule provider used only in tests so we don't depend on IWebHostEnvironment /
/// the on-disk Rules/security-rules.json path.
/// </summary>
public sealed class FakeRuleProvider : ISecurityRuleProvider
{
    public IReadOnlyList<SecurityRule> GetRules() =>
    [
        new SecurityRule(
            "HARDCODED_SECRET",
            "A hardcoded API key, password, connection string, or token appears in source.",
            Severity.Critical,
            "(?i)(api[_-]?key|secret|password|token)\\s*[:=]\\s*[\"'][A-Za-z0-9\\-_\\.]{8,}[\"']"),
        new SecurityRule(
            "PERMISSIVE_CORS",
            "CORS policy allows any origin combined with credentials.",
            Severity.High,
            "(?i)AllowAnyOrigin")
    ];
}

public class StaticRuleCheckerTests
{
    private static string ReadSampleDiff(string fileName) =>
        File.ReadAllText(Path.Combine("SampleDiffs", fileName));

    [Fact]
    public void Detects_hardcoded_secret()
    {
        var checker = new StaticRuleChecker(new FakeRuleProvider());
        var diff = ReadSampleDiff("hardcoded-secret.diff");

        var findings = checker.Check(diff);

        Assert.Contains(findings, f => f.Severity == Severity.Critical && f.File.EndsWith("PaymentService.cs"));
    }

    [Fact]
    public void Detects_permissive_cors()
    {
        var checker = new StaticRuleChecker(new FakeRuleProvider());
        var diff = ReadSampleDiff("permissive-cors.diff");

        var findings = checker.Check(diff);

        Assert.Contains(findings, f => f.Issue.Contains("CORS"));
    }

    [Fact]
    public void Clean_diff_produces_no_findings()
    {
        var checker = new StaticRuleChecker(new FakeRuleProvider());
        var diff = ReadSampleDiff("clean.diff");

        var findings = checker.Check(diff);

        Assert.Empty(findings);
    }

    [Fact]
    public void Reports_correct_new_file_line_number()
    {
        var checker = new StaticRuleChecker(new FakeRuleProvider());
        var diff = ReadSampleDiff("hardcoded-secret.diff");

        var findings = checker.Check(diff);
        var finding = Assert.Single(findings);

        // The hunk starts at new-file line 10 (context "public void Configure()" etc.),
        // the offending "+" line is the 4th line into the hunk -> line 13.
        Assert.Equal(13, finding.Line);
    }
}
