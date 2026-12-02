# Repository development rules

Every accepted feature or behavior change must update the requirements in the
same commit: stable StrictDoc UID, observable acceptance, canonical traceability,
GitHub work item, full-audit assessment and coverage counts. Reuse an existing
requirement when its scope already covers the change; do not create duplicate
requirements merely to increase counts. Keep deferred work explicitly tracked.

Read requirements/README.md before changing behavior. Run
`dotnet run --project tools/BenchForge.Checks -c Release -- requirements`,
`dotnet run --project tools/BenchForge.Checks -c Release -- strictdoc`, and the
applicable focused tests (no Python scripts). For tracker or tooling changes also
run `dotnet test tests/BenchForge.Tooling.Tests/BenchForge.Tooling.Tests.csproj -c Release`
and `.tools/fast-audit/benchforge-fast-audit all --strict`.
Record commands and limitations honestly. Source or a test name is not proof of
passing acceptance. Verified needs a versioned JSON execution evidence report
with tested_commit (full SHA), platform, command, result=passed and requirements
(list of IDs), plus review of the actual run. Do not fabricate evidence.

Keep canonical lifecycle, ownership and command contracts shared across direct,
generated and remote drivers. Do not implement competing lease authorities.
Default to exclusive ownership; do not infer safe retries or safe physical state
from transport success, cancellation, lease expiration or missing heartbeats.

Routine incremental pushes use [skip ci]; reserve paid hosted runs for explicitly
requested verification or agreed substantial milestones. Prefer local tests.
Procedure/editor expansion remains deferred while lifecycle/recovery foundations
are built, unless the user changes that priority.

API changes must include XML comments (C#) or docstrings (Python), with units,
parameters, return meaning, relevant errors, cancellation and ownership semantics.
All generators must emit the same documentation and join `make docs`. Run
`make docs-check`; never auto-refresh the legacy baseline to hide a new gap.
Generated output cannot use legacy documentation exceptions.
