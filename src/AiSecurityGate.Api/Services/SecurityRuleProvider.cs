using System.Text.Json;
using AiSecurityGate.Api.Models;

namespace AiSecurityGate.Api.Services;

public sealed class SecurityRuleProvider : ISecurityRuleProvider
{
    private readonly List<SecurityRule> _rules;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    public SecurityRuleProvider(IWebHostEnvironment env)
    {
        var path = Path.Combine(env.ContentRootPath, "Rules", "security-rules.json");
        var json = File.ReadAllText(path);
        _rules = JsonSerializer.Deserialize<List<SecurityRule>>(json, JsonOptions)
                 ?? throw new InvalidOperationException("security-rules.json could not be parsed.");
    }

    public IReadOnlyList<SecurityRule> GetRules() => _rules;
}
