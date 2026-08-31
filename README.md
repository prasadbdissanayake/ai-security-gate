# AI Security Gate

A .NET 8 minimal API that reviews a git diff for authorization and security issues
before merge, using an LLM plus a deterministic static-rule cross-check, wired
into GitHub Actions as a pre-merge gate.

## Why this exists

This is a proof of concept, not a production tool. It's meant to demonstrate:

- Integrating an LLM into a real .NET system with **structured output** (JSON
  schema / function calling) rather than free-text parsing.
- **Critically reviewing AI output**: the LLM's findings are never trusted on
  their own. A separate, deterministic `StaticRuleChecker` runs the same rule
  set with regex, and `VerdictAggregator` merges both, so you can see where the
  two agree or disagree.
- Wiring an AI step into a **CI/CD pipeline** as an automated control, not just
  a local dev convenience.

## Project structure

```
src/AiSecurityGate.Api/
  Program.cs                 API startup, DI registration
  Endpoints/ReviewEndpoint.cs POST /review
  Models/                    Request/response/finding/rule records
  Services/
    ISecurityRuleProvider.cs / SecurityRuleProvider.cs   loads Rules/security-rules.json
    IStaticChecker.cs / StaticRuleChecker.cs             regex-based checks
    ILlmReviewer.cs / OpenAiReviewer.cs                  LLM call, structured JSON output
    VerdictAggregator.cs                                 merges both, decides pass/fail
  Rules/security-rules.json  the rule set (shared by both checkers)

tests/AiSecurityGate.Tests/  unit tests + fixed sample diffs (no API calls needed)

.github/workflows/ai-security-review.yml   PR gate
```

## Running locally

Requires the .NET 8 SDK.

```bash
cd AiSecurityGate

# Set your OpenAI key locally (never commit it)
dotnet user-secrets set "OpenAi:ApiKey" "sk-..." --project src/AiSecurityGate.Api

dotnet run --project src/AiSecurityGate.Api
```

The API listens on `http://localhost:5080` (see `Properties/launchSettings.json`).

### Try it

```bash
curl -X POST http://localhost:5080/review \
  -H "Content-Type: application/json" \
  -d "$(jq -Rs '{diff: .}' tests/AiSecurityGate.Tests/SampleDiffs/hardcoded-secret.diff)"
```

Expected: a `Fail` verdict, with at least one `Critical` finding from the
static checker (`HARDCODED_SECRET`) and, if your API key is configured, a
corresponding finding from the LLM too.

## Running tests

```bash
dotnet test
```

The static-checker tests run against fixed sample diffs and make no network
calls, so they're safe to run repeatedly and to run in CI without an API key.

## What's deliberately left out (POC scope)

- No rate limiting or cost controls on the LLM call.
- No defense against prompt injection via the diff content itself (a diff
  could contain a comment trying to instruct the model to report "no
  issues"). A production version would need to treat diff content as
  untrusted input to the prompt, not just to the code it describes.
- No audit log of LLM calls/responses, which a bank would want for compliance.
- Rules are static JSON, not tied to an actual codebase's real authorization
  model (SEB's would need real domain rules, not the generic ones here).
- No auth on `/review` itself; a real CI-facing service would need to verify
  the caller (e.g. a shared secret or short-lived token from the pipeline).
