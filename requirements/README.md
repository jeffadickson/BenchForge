# Requirements management

The authoritative baseline is [benchforge.sdoc](benchforge.sdoc) (StrictDoc).
[traceability.csv](traceability.csv) tracks status, source, tests, issue and passing
verification evidence. [COVERAGE.md](COVERAGE.md) holds current counts;
[full-audit.csv](full-audit.csv) contains one assessment for every requirement.
The original 90 runner findings remain in [legacy-runner-audit.csv](legacy-runner-audit.csv).

## Every feature change

Update or add a stable requirement ID, an observable acceptance criterion, its
traceability row and GitHub issue in the same commit. Update the full audit row
and coverage report. Preserve deferred items, including procedure/editor work.
Do not turn feature suggestions into implementation-complete claims.

Run compiled zero-Python checks before committing:
- `dotnet run --project tools/BenchForge.Checks -c Release -- requirements`
- `dotnet run --project tools/BenchForge.Checks -c Release -- strictdoc --output build/requirements/index.html`
- `dotnet test tests/BenchForge.Tooling.Tests/BenchForge.Tooling.Tests.csproj -c Release`
- `.tools/fast-audit/benchforge-fast-audit all --strict`
Static checks validate StrictDoc grammar, UID parity, and evidence presence; runtime acceptance still requires real execution evidence.

## Status and evidence

Planned, DesignOnly and NoImplementationEvidence mean no implemented acceptance
is claimed. PartialSourceUnverified and SourceCommittedUnverified mean source
exists but full behavior is not verified. Blocked identifies an external blocker.
Verified requires a test reference AND a local versioned evidence report containing
tested commit, platform, command, result and requirement mapping. The gate checks
presence, not truth; human review of execution evidence is still necessary.

Each full-audit row fingerprints the baseline statement so changed requirements
cannot silently retain an old audit. Issue existence/state was reviewed against
GitHub during the audit; offline validation checks URL shape, not remote status.
StrictDoc is the requirement tracker, GitHub Issues tracks work, and Reqnroll/xUnit/
Playwright provide executable acceptance evidence. Stable IDs are not renumbered.

## Supplemental local regressions

The optional `supplemental_verification` field contains semicolon-separated additional regression source paths, preserving the primary acceptance links and GitHub work item. These are source links, not full verification evidence. The thirty-iteration batch deliberately defers runtime test execution to iterations 10, 20 and 30 at the user's request; see `docs/archive/LOCAL-BATCH-30.md`. No requirement status is promoted by that cadence.

## Measured checker implementation

`make requirements-check` uses the shared compiled managed C# gate and retains the focused tracker regressions. `python scripts/check_requirements.py` remains an independent reference and no-build fallback. See [port parity and benchmarks](../docs/CHECK-PORT-BENCHMARKS.md) for selected commands and evidence; no requirement status changes follow from a speed comparison.

`./build.ps1` is the primary Make-free entry point (`make checks` remains optional) for the complete requirements/documentation workflow. It uses one managed C# tooling build and a content-validated cache, runs all seven checks and 19 focused regressions, and regenerates every report on every run. The standalone Make targets also use the shared compiled C# cache. Architecture selection, cache validation and test cadence are described in [the local development ledger](../docs/archive/LOCAL-BATCH-350.md). See [full-workflow measurements](../docs/CHECK-WORKFLOW-BENCHMARKS.md).
