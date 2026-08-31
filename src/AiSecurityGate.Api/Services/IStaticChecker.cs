using AiSecurityGate.Api.Models;

namespace AiSecurityGate.Api.Services;

public interface IStaticChecker
{
    IReadOnlyList<Finding> Check(string diff);
}
