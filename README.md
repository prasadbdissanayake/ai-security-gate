# AI Security Gate

A .NET 8 minimal API that reviews a git diff for authorization and security issues
before merge, using an LLM plus a deterministic static-rule cross-check. Designed
to be wired into a CI/CD pipeline (GitHub Actions) as a pre-merge gate.

## Why this exists

This is a proof of concept, not a production tool. It demonstrates:

- Integrating an LLM into a real .NET system with **structured output** (JSON
  schema) instead of parsing free-text prose.
- **Critically reviewing AI output**: the LLM's findings are never trusted
  alone. A separate, deterministic `StaticRuleChecker` runs the same rule set
  with regex, and `VerdictAggregator` merges both, so you can see exactly
  where the two agree or disagree.
- Wiring an AI step into a **CI/CD pipeline** as an automated control, not
  just a local dev convenience.

## How it works

1. You send the API a unified git diff (the output of `git diff`).
2. `StaticRuleChecker` scans the added lines with regex, deterministic,
   no network call, same result every time.
3. `OpenAiReviewer` sends the diff to an LLM with a strict JSON schema,
   forcing structured findings back instead of free text.
4. `VerdictAggregator` merges both sets of findings into one response and
   decides `Pass`/`Fail` based on severity.

## LLM provider

This project calls **Groq** (`https://api.groq.com/openai/v1`), not OpenAI.
Groq exposes an OpenAI-compatible API and offers a free tier with no credit
card, which is why `OpenAiReviewer.cs` (the class name is a holdover from the
original OpenAI-first design) points at Groq's endpoint. Swapping providers
only requires changing the `BaseAddress` in `Program.cs` and the `Model`
value in `appsettings.json`, since `ILlmReviewer` is an interface.

Current working model: `openai/gpt-oss-120b`. Groq periodically deprecates
model IDs, if you get a `model_not_found` error, run this to see your
account's current list and update `appsettings.json` accordingly:

```powershell
$groqKey = "gsk_your-key-here"
$models = Invoke-RestMethod -Uri "https://api.groq.com/openai/v1/models" -Headers @{ Authorization = "Bearer $groqKey" }
$models.data | Select-Object id | Format-Table -AutoSize
```

## Project structure

```
src/AiSecurityGate.Api/
  Program.cs                  API startup, DI registration
  AiSecurityGate.Api.http     Ready-to-run test requests (see "Testing" below)
  Endpoints/ReviewEndpoint.cs POST /review
  Models/                     Request/response/finding/rule records
  Services/
    ISecurityRuleProvider.cs / SecurityRuleProvider.cs   loads Rules/security-rules.json
    IStaticChecker.cs / StaticRuleChecker.cs             regex-based checks
    ILlmReviewer.cs / OpenAiReviewer.cs                  LLM call (Groq), structured JSON output
    VerdictAggregator.cs                                 merges both, decides pass/fail
  Rules/security-rules.json   the rule set (shared by both checkers)

tests/AiSecurityGate.Tests/   unit tests + fixed sample diffs (no API calls needed)

.github/workflows/ai-security-review.yml   PR gate
```

## Setup

Requires the .NET 8 SDK and a free Groq API key (console.groq.com -> API Keys,
no credit card required).

**1. Set your API key as a user secret** (never commit it to
`appsettings.json`):

Visual Studio: right-click the **AiSecurityGate.Api** project -> **Manage User
Secrets**, then paste:

```json
{
  "OpenAi": {
    "ApiKey": "gsk_your-real-key-here"
  }
}
```

Or via the CLI, from the solution root:

```bash
dotnet user-secrets set "OpenAi:ApiKey" "gsk_your-real-key-here" --project src/AiSecurityGate.Api
```

**2. Restore and build**

```bash
dotnet restore
dotnet build
```

**3. Run**

```bash
dotnet run --project src/AiSecurityGate.Api
```

Listens on `http://localhost:5080` (see `Properties/launchSettings.json`).

## Testing

**Easiest: the `.http` file.** Open
`src/AiSecurityGate.Api/AiSecurityGate.Api.http` in Visual Studio with the
app running, and click the green "Run" arrow above any request. It includes
a health check and all three sample scenarios below, no typing required.

**Unit tests** (no API key or network call needed, only exercises the
deterministic static checker):

```bash
dotnet test
```

**Manual testing via Postman** is also an option if you prefer a GUI: create
a `POST http://localhost:5080/review` request with a raw JSON body like
`{"diff": "..."}`.

### Sample scenarios

| Sample diff | Expected verdict | What it catches |
|---|---|---|
| `hardcoded-secret.diff` | Fail | A hardcoded API key in `PaymentService.cs` |
| `permissive-cors.diff` | Fail | `AllowAnyOrigin()` combined with credentials in `Startup.cs` |
| `clean.diff` | Pass | No issues, just adds input validation |

On the CORS sample, both the static checker (`source: 0`) and the LLM
(`source: 1`) independently flag the same file and line, that agreement is
the core point of the project: the AI's judgment is checked against a
deterministic rule, not trusted blind.

## GitHub Actions integration

`.github/workflows/ai-security-review.yml` runs this API against every pull
request's diff and fails the build if the verdict is `Fail`. To use it:

1. Push this repo to GitHub.
2. Add a repo secret named to match the workflow's env var (rename either
   the secret or the workflow reference so they agree, e.g. `GROQ_API_KEY`
   since the project now runs on Groq).
3. Open a PR with a planted issue to see the check fail.

## What's deliberately left out (POC scope)

- No rate limiting or cost controls on the LLM call.
- No defense against prompt injection via the diff content itself, a diff
  could contain a comment trying to instruct the model to report "no
  issues." A production version would need to treat diff content as
  untrusted input to the prompt.
- No audit log of LLM calls/responses, which a bank would want for
  compliance.
- Rules are static JSON, generic examples, not tied to a real codebase's
  actual authorization model.
- No auth on `/review` itself; a real CI-facing service would need to verify
  the caller (e.g. a shared secret or short-lived token from the pipeline).
