using AiSecurityGate.Api.Models;

namespace AiSecurityGate.Api.Services;

public interface ISecurityRuleProvider
{
    IReadOnlyList<SecurityRule> GetRules();
}
