using AiSecurityGate.Api.Models;

namespace AiSecurityGate.Api.Services;

public interface ILlmReviewer
{
    Task<IReadOnlyList<Finding>> ReviewAsync(string diff, IReadOnlyList<SecurityRule> rules, CancellationToken ct = default);
}
