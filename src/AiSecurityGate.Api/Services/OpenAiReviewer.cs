using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using AiSecurityGate.Api.Models;
using Microsoft.Extensions.Options;

namespace AiSecurityGate.Api.Services;

/// <summary>
/// Calls the OpenAI Chat Completions API and forces a strict JSON schema response,
/// so we get structured findings back instead of parsing free-text prose.
/// Swap this out for an Azure OpenAI or local (Ollama) implementation of ILlmReviewer
/// without touching anything else in the pipeline.
/// </summary>
public sealed class OpenAiReviewer : ILlmReviewer
{
    private readonly HttpClient _http;
    private readonly OpenAiOptions _options;

    public OpenAiReviewer(HttpClient http, IOptions<OpenAiOptions> options)
    {
        _http = http;
        _options = options.Value;
    }

    public async Task<IReadOnlyList<Finding>> ReviewAsync(
        string diff,
        IReadOnlyList<SecurityRule> rules,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            // Fail safe rather than silently skipping the LLM pass in a real pipeline.
            throw new InvalidOperationException(
                "OpenAi:ApiKey is not configured. Set it via `dotnet user-secrets set \"OpenAi:ApiKey\" \"sk-...\"`.");
        }

        var systemPrompt = BuildSystemPrompt(rules);
        var requestBody = BuildRequestBody(systemPrompt, diff);

        using var request = new HttpRequestMessage(HttpMethod.Post, "chat/completions")
        {
            Content = JsonContent.Create(requestBody)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);

        using var response = await _http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(ct);
            throw new InvalidOperationException(
                $"Groq API call failed with status {(int)response.StatusCode} {response.StatusCode}. " +
                $"Request URL: {response.RequestMessage?.RequestUri}. " +
                $"Response body: {errorBody}");
        }

        var payload = await response.Content.ReadFromJsonAsync<JsonNode>(cancellationToken: ct);
        var content = payload?["choices"]?[0]?["message"]?["content"]?.GetValue<string>()
                      ?? throw new InvalidOperationException("OpenAI response did not contain message content.");

        return ParseFindings(content);
    }

    private static string BuildSystemPrompt(IReadOnlyList<SecurityRule> rules)
    {
        var ruleLines = rules.Select(r => $"- [{r.Id}] ({r.Severity}) {r.Description}");

        return "You are a security and authorization reviewer for a banking .NET codebase. " +
               "Review the given unified git diff and flag ONLY issues that match one of the rules below. " +
               "Do not invent rules or give generic style advice. If nothing matches, return an empty findings array. " +
               "Rules:\n" + string.Join("\n", ruleLines);
    }

    private object BuildRequestBody(string systemPrompt, string diff)
    {
        // OpenAI structured outputs: response_format = json_schema, strict = true.
        // This is what makes ParseFindings safe to call without defensive parsing.
        var schema = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["findings"] = new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = new JsonObject
                    {
                        ["type"] = "object",
                        ["properties"] = new JsonObject
                        {
                            ["file"] = new JsonObject { ["type"] = "string" },
                            ["line"] = new JsonObject { ["type"] = new JsonArray("integer", "null") },
                            ["ruleId"] = new JsonObject { ["type"] = "string" },
                            ["issue"] = new JsonObject { ["type"] = "string" },
                            ["severity"] = new JsonObject
                            {
                                ["type"] = "string",
                                ["enum"] = new JsonArray("Low", "Medium", "High", "Critical")
                            }
                        },
                        ["required"] = new JsonArray("file", "line", "ruleId", "issue", "severity"),
                        ["additionalProperties"] = false
                    }
                }
            },
            ["required"] = new JsonArray("findings"),
            ["additionalProperties"] = false
        };

        return new
        {
            model = _options.Model,
            messages = new object[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = $"Review this diff:\n\n{diff}" }
            },
            response_format = new
            {
                type = "json_schema",
                json_schema = new
                {
                    name = "security_review",
                    strict = true,
                    schema
                }
            },
            temperature = 0
        };
    }

    private static IReadOnlyList<Finding> ParseFindings(string jsonContent)
    {
        using var doc = JsonDocument.Parse(jsonContent);
        var findingsArray = doc.RootElement.GetProperty("findings");

        var results = new List<Finding>();
        foreach (var item in findingsArray.EnumerateArray())
        {
            var file = item.GetProperty("file").GetString() ?? "(unknown)";
            var line = item.TryGetProperty("line", out var lineEl) && lineEl.ValueKind == JsonValueKind.Number
                ? lineEl.GetInt32()
                : (int?)null;
            var issue = item.GetProperty("issue").GetString() ?? "(no description)";
            var severityRaw = item.GetProperty("severity").GetString() ?? "Medium";
            var severity = Enum.TryParse<Severity>(severityRaw, ignoreCase: true, out var parsed)
                ? parsed
                : Severity.Medium;

            results.Add(new Finding(file, line, issue, severity, FindingSource.Llm));
        }

        return results;
    }
}
