# Requirements coverage — 2026-10-16 discovery setup revision

**228 requirements; 0 Verified.** Complete row inventory: [full-audit.csv](full-audit.csv). Canonical tracker: [traceability.csv](traceability.csv).

IVI architecture review (2026-10-16): [configuration/driver integration assessment](../docs/IVI-CONFIGURATION-REVIEW.md) maps TR-037 (#46) and BD-CFG-008..012 (#69) to the official configuration model and existing bridges. It records proposed read-only import, driver binding, controlled activation and hardware acceptance work. Documentation only; no runtime implementation, new verification claim or status/count change.

| Status | Count |
|---|---:|
| DesignOnly | 7 |
| NoImplementationEvidence | 38 |
| PartialSourceUnverified | 76 |
| Planned | 29 |
| SourceCommittedUnverified | 78 |

The original 90 TR findings are retained in [legacy-runner-audit.csv](legacy-runner-audit.csv). New lifecycle, heartbeat, command, resilience, identification, ownership and change-control requirements have explicit acceptance conditions.

Local evidence: 12 Instrument Definer tests and two draft validations passed in the prior increment; this is partial Python evidence, not complete requirement verification. The SDK is now downloaded and host projects compile locally; the standard VSTest runner crashes before test execution. An in-process test-method smoke harness executes 19 host/configuration cases successfully, but is not a standard test-runner result. No hardware validation is claimed. The current audit tests only tracker consistency and failure detection.

Local-first routing increment: BD-CFG-001..007 and issues #59/#60. Host projects and new configuration tests compiled locally using MSBuild; the standard VSTest runner crashed before executing tests. Final client/tests were also compiled with Roslyn and 19 host/configuration test-method cases passed in-process (not VSTest). StrictDoc 0.30.2 installed and exported successfully. No Verified promotion.

API documentation/artifact increment: BD-DOC-003..005 and BD-ART-001..005 (#61/#62). Documentation pipeline and generated comments implemented with an explicit legacy backlog. That increment specified the binary storage design; see the local backend update below. No Verified promotion. See docs/API-DOCUMENTATION-AUDIT-2026-10-15.md for local execution scope.

Local capture backend: BD-ART-001..004 now PartialSourceUnverified (125 source-linked requirements total). Twelve in-process xUnit Fact methods and an independent process-exit recovery probe passed. Standard VSTest remains blocked; remote storage, backup/retention, power-loss and performance acceptance remain open. See docs/ARTIFACT-STORAGE-VALIDATION-2026-10-15.md. No Verified promotion; total remains 220.

Instrument Definer increment BD-DEF-009..011: review gate, conservative inherited/dynamic member coverage, and manifest-driven batch extraction with tests. Source and test files are committed but these **new tests have not been executed**. Existing local Python and .NET evidence from earlier increments remains separate; none of these additions is marked Verified. See [Instrument Definer instructions](../tools/InstrumentDefiner/README.md).

Captured-read validation increment (2026-10-16): BD-SIM-001 now explicitly covers incomplete acquisition records, correlation IDs, waveform/meter start-time agreement and fault preservation. Counts remain 223 requirements, 70 SourceCommittedUnverified and 0 Verified. Regression source is in StatefulMockEngineTests; execution results are recorded separately below.

Local validation for this increment: .NET SDK 10.0.402 compiled the core test project and standard VSTest passed all 175 core tests (the focused stateful/virtual selection passed 26). Invoked the SDK CLI assembly explicitly because global.json permits only the 10.0.1xx feature band: `/tmp/testharbor-dotnet/dotnet /tmp/testharbor-dotnet/sdk/10.0.402/dotnet.dll test tests/BenchForge.Tests/BenchForge.Tests.csproj -c Release -m:1 -p:UseSharedCompilation=false -nr:false --no-restore`. Requirements gate and all 9 tracker tests passed. `make docs-check` with the same explicit SDK command passed: 0 new gaps, 0 generated gaps; 1,134 legacy gaps remain. All 10 documentation tests passed. This is local Linux core-suite evidence, not full-repository, cross-platform or hardware acceptance; no Verified promotion.

Simulation startup cleanup increment (2026-10-16), BD-EXP-005 / issue #35: added eager async role resolution with cleanup on failure/cancellation and preservation of startup plus disposal errors. Status is PartialSourceUnverified because durable provenance and physical recovery are incomplete. Current totals: 223 requirements, 59 PartialSourceUnverified, 69 SourceCommittedUnverified, 0 Verified. Standard VSTest with local .NET SDK 10.0.402 passed all 22 experiment tests, including five new startup regressions. Command: `/tmp/testharbor-dotnet/dotnet /tmp/testharbor-dotnet/sdk/10.0.402/dotnet.dll test tests/BenchForge.Experiments.Tests/BenchForge.Experiments.Tests.csproj -c Release -m:1 -p:UseSharedCompilation=false -nr:false`.

Startup increment gates: requirement consistency and all 9 tracker tests passed; `make docs-check` passed with 0 new documentation gaps and 0 generated gaps, and all 10 documentation tests passed. Existing documentation debt remains 1,130 gaps; this increment does not claim repository-wide documentation completion.

Concurrent cleanup increment (2026-10-16), BD-EXP-005 / issue #35: session disposal now publishes a shared completion before invoking resource callbacks. Concurrent and later callers observe the same result or failure, and new clock/instrument access is rejected after disposal starts. Deterministic gated tests exercise 32 callers for both success and failure. All 24 experiment tests passed using `/tmp/testharbor-dotnet/dotnet /tmp/testharbor-dotnet/sdk/10.0.402/dotnet.dll test tests/BenchForge.Experiments.Tests/BenchForge.Experiments.Tests.csproj -c Release -m:1 -p:UseSharedCompilation=false -nr:false --no-restore`. Requirement gate and all 9 tracker tests passed; `make docs-check` and all 10 documentation tests passed (0 new / 0 generated gaps, 1,129 legacy gaps). Counts remain 223 requirements, 59 PartialSourceUnverified, 69 SourceCommittedUnverified and 0 Verified. Startup regression coverage remains in ExperimentStartupTests.cs alongside the new ExperimentDisposalTests.cs. Physical recovery and durable provenance remain incomplete.

Discovery-assisted setup requirements (2026-10-16): BD-CFG-008..012 and issue #69 record optional serials, discovery, human-assisted controller binding, explicit alternate-route associations and guided save/repair. BD-CFG-004 acceptance now explicitly includes cross-interface contention. Five DesignOnly additions bring totals to 228 requirements, 12 DesignOnly and 0 Verified; other status counts are unchanged. No discovery UI, provider implementation or physical acceptance is claimed.

Validation of the setup requirements increment: `python3 scripts/check_requirements.py` passed for all 228 requirements; all 9 requirements tracker tests passed. No runtime behavior changed or hardware tests were performed.

Discovery setup implementation (2026-10-16): BD-CFG-008..012 move from DesignOnly to PartialSourceUnverified. Current totals: 228 requirements, 7 DesignOnly, 64 PartialSourceUnverified, 69 SourceCommittedUnverified, 49 Planned, 39 NoImplementationEvidence and 0 Verified. Implemented guided `/setup/` page, strict host configuration, optional identities, two-bus addressing, explicit alternate routes, stable-ID resolution/operator reconfirmation, atomic revision-checked save, offline drafts and role reservation through the existing registry. Optional installed-VISA enumeration uses an explicit transport/one-host scope; no physical driver activation is claimed.

Validation: local .NET 10 Release host suite and DOM/HTTP integration executed. `scripts/check_bench_setup_dom.cjs` passed against the real host API, covering discover/configure/validate/save/reload and conflict/error paths. The Playwright script is committed but Chromium launch was blocked by the environment's local socket restriction, so screenshots/rendering were not verified. Native VISA translation is tested with injected catalogs; no vendor runtime or attached hardware was available. See `docs/BENCH-SETUP-USER-GUIDE.md` for the boundary and repeatable commands. No requirements were promoted to Verified.

Final setup increment checks: 55 host tests passed under .NET SDK 10.0.402 using `dotnet test tests/BenchForge.Host.Tests/BenchForge.Host.Tests.csproj -c Release -m:1 -p:UseSharedCompilation=false -nr:false --no-restore` (SDK assembly invoked explicitly in this environment). Requirements gate and all 9 tracker tests passed. `make docs-check` passed with 0 new and 0 generated documentation gaps, with all 10 documentation tests passing. The 1,129 legacy gaps remain unchanged. DOM checks used happy-dom 21.0.3; Chromium 141 / Playwright 1.56.0 rendering remains unexecuted because browser startup could not create its required local socket.

IVI catalog increment (2026-10-16), TR-037 / #46: optional official metadata reader plus read-only setup preview implemented in `IviConfigurationCatalog.cs` with `IviConfigurationCatalogTests.cs`. ConfigServer 2.1.0 requires Windows registry support; Linux reports provider unavailability explicitly. Standard VSTest passed 11 official integration tests, with 1 actual Windows loader test explicitly skipped, and all 55 host tests passed. DOM/HTTP checks passed for upload bounds, malformed XML, provider diagnostics, unchanged saved setup and supplied-catalog rendering; the successful catalog UI used a stub response, not the Windows loader. Existing primary bridge traceability remains; catalog tests supplement it. No physical hardware, vendor-driver activation or Windows file-loader acceptance is claimed. Counts/statuses unchanged (228 requirements; 0 Verified).

Reviewed IVI binding/logging increment (2026-10-16): BD-CFG-012 / #69 and TR-076 / #49 now cover schema-two offline driver binding provenance and structured setup events. `IviSetupCatalogService` creates detached reviewed drafts; binding imports never activate hardware. `IviSetupBindingTests` supplements the canonical primary test links. All 59 host tests passed locally, including injected-catalog import, two buses, explicit alternate routes, stale/conflicting mappings, persistence, unchanged active leases and log payload exclusion. DOM/HTTP checks passed; successful catalog/import responses were stubbed in the UI test, while persistence and refusal of activation used the real host. All 9 requirements tests and 10 documentation tests passed; documentation audit reports 0 new and 0 generated gaps (1,129 legacy gaps). Windows catalog loading and physical activation remain unverified. Counts/statuses remain unchanged: 228 requirements, 0 Verified.

Controlled IVI DMM activation increment (2026-10-16), TR-037 / #46 and BD-LIFE-001/005 / #55: host-code registered official DMM bridges now open, configure, measure, close and recover under the existing canonical lease authority. Exact reviewed bindings and current GPIB controller confirmation are required. Initialization, operation and cleanup failures retain ownership for explicit provider recovery; synchronous calls retain ownership until completion despite caller cancellation. Structured events 7450–7456 exclude settings, measurements and vendor exception messages. BD-LIFE-001/005 are PartialSourceUnverified; totals are 228 requirements, 66 PartialSourceUnverified, 47 Planned, 7 DesignOnly, 39 NoImplementationEvidence, 69 SourceCommittedUnverified and 0 Verified (136 source-linked).

Validation: all 66 host tests passed with the explicit .NET SDK 10.0.402 CLI assembly, Release configuration, `-m:1 -p:UseSharedCompilation=false -nr:false`. The DOM/HTTP setup script passed, including stubbed activation/recovery UI responses; service tests exercise real canonical ownership using official-interface test doubles. Requirements consistency and all 9 tracker tests passed. `make docs-check` and all 10 documentation tests passed with no new or generated documentation gaps. No vendor factory is bundled, no physical instrument was tested, and Windows catalog loading remains unverified. In-memory quarantine, browser token retention, synchronous I/O deadlines and provider-specific physical recovery remain limited as documented in the setup guide. No Verified promotion.

Ten local IVI hardening iterations (2026-10-16): TR-037 / #46, TR-076 / #49, BD-LIFE-001/005 / #55 and BD-CFG-012 / #69 retain their canonical trace links and partial status. Added atomic validated registration, explicit measurement configuration, correlated operation diagnostics, preflight reasons, optional expected identity checks, cached status, tab session continuity, serialized UI commands and cancellable queued dispatch. All 80 host tests passed locally using SDK 10.0.402 Release; the DOM/HTTP workflow passed, including stubbed successful lifecycle responses and a real stale-lease status rejection. All 9 tracker tests and 10 documentation tests passed; documentation audit reports 0 new and 0 generated gaps (1,129 legacy gaps). No vendor hardware, Windows loader or rendered-browser acceptance was run. StrictDoc export was not run because its executable is unavailable in this environment. Counts remain 228 requirements, 136 source-linked unverified, 66 PartialSourceUnverified, 47 Planned, 7 DesignOnly, 39 NoImplementationEvidence, 69 SourceCommittedUnverified and 0 Verified. See `docs/archive/BENCH-SETUP-ITERATIONS-2026-10-16.md` for the ten iterations and remaining limits.

Second ten-iteration local batch (2026-10-16): TR-037 / #46, TR-076 / #49, BD-LIFE-005 / #55 and BD-CFG-012 / #69 now include shared descriptor ownership, declared provider functions, strict IVI runtime requests, atomic reading provenance, isolated diagnostic sink failures, cached failure phase, queued-recovery cancellation and explicit private lease resumption. All 93 host tests passed locally under .NET SDK 10.0.402 Release. DOM/HTTP checks passed for function selection, units/provenance, manual resumption without activation, stale capabilities and missing-function HTTP rejection; successful driver responses remain stubbed in the DOM harness. All 9 tracker tests and 10 documentation tests passed. Documentation audit: 0 new and 0 generated gaps, 1,129 legacy gaps. No hardware, Windows loader or rendered-browser qualification; no Verified promotion. Counts remain 228 total, 136 source-linked unverified, 66 PartialSourceUnverified, 47 Planned, 7 DesignOnly, 39 NoImplementationEvidence, 69 SourceCommittedUnverified and 0 Verified. See `docs/archive/BENCH-SETUP-ITERATIONS-2026-10-16-B.md`.

Third twenty-iteration batch (completed 2026-10-17 UTC): BD-LIFE-006 / #55 moves from Planned to PartialSourceUnverified for the local ownership journal and explicit startup quarantine/reconciliation. Existing TR-076 / #49, BD-LIFE-001/005 / #55 and BD-CFG-012 / #69 acceptance and audit fingerprints are updated. Totals: 228 requirements, 137 source-linked unverified, 67 PartialSourceUnverified, 46 Planned, 7 DesignOnly, 39 NoImplementationEvidence, 69 SourceCommittedUnverified and 0 Verified. All 110 host tests, the forced-process-exit probe, DOM/HTTP workflow, 9 tracker tests and 10 documentation tests passed locally. Documentation audit: 1,421 declarations/modules, 1,128 legacy gaps, zero new/generated gaps; no baseline exceptions added. Successful UI driver/reconciliation responses are stubbed; the process probe uses a managed reservation without vendor I/O. No hardware, Windows, power-loss or rendered-browser qualification. See `docs/archive/BENCH-SETUP-ITERATIONS-2026-10-16-C.md` for the twenty iterations, commands and limits. StrictDoc export remains unavailable. No Verified promotion.

Shutdown and heartbeat batches (2026-10-16 local / 2026-10-17 UTC): 25 shutdown iterations followed by 20 heartbeat iterations, published together. BD-LIFE-004 / #55 and BD-HB-001..006 / #56 move from Planned to PartialSourceUnverified; TR-076 / #49, BD-LIFE-005 / #55 and BD-CFG-012 / #69 acceptance and fingerprints are updated. Totals: 228 requirements, 144 source-linked unverified, 74 PartialSourceUnverified, 39 Planned, 69 SourceCommittedUnverified, 39 NoImplementationEvidence, 7 DesignOnly, 0 Verified. Shutdown checkpoint: 133 host tests passed. Combined final: 150 host tests passed; real-time heartbeat, SIGTERM and forced-exit probes passed without vendor I/O; DOM/HTTP workflow passed with successful physical-driver responses stubbed. See iteration reports D/E for exact scope, commands, final documentation/tracker gates and remaining acceptance.

Local iteration 01 (2026-10-17), BD-CFG-006: Enable local .NET tests and release failed ledger locks. Counts and statuses unchanged; execution details in docs/archive/LOCAL-ITERATIONS-2026-10-17.md.

Local iteration 02 (2026-10-17), BD-HB-002: Validate scope heartbeat routes and periods. Counts and statuses unchanged; execution details in docs/archive/LOCAL-ITERATIONS-2026-10-17.md.

Local iteration 03 (2026-10-17), BD-HB-002: Make scope heartbeat start and stop race safe. Counts and statuses unchanged; execution details in docs/archive/LOCAL-ITERATIONS-2026-10-17.md.

Local iteration 04 (2026-10-17), BD-HB-003: Stop scope renewal on terminal host rejections. Counts and statuses unchanged; execution details in docs/archive/LOCAL-ITERATIONS-2026-10-17.md.

Local iteration 05 (2026-10-17), BD-HB-002: Isolate every scope heartbeat observer. Counts and statuses unchanged; execution details in docs/archive/LOCAL-ITERATIONS-2026-10-17.md.

Local iteration 06 (2026-10-17), BD-HB-002: Bound each scope heartbeat HTTP renewal. Counts and statuses unchanged; execution details in docs/archive/LOCAL-ITERATIONS-2026-10-17.md.

Local iteration 07 (2026-10-17), TR-076: Isolate SCPI logging sink failures. Counts and statuses unchanged; execution details in docs/archive/LOCAL-ITERATIONS-2026-10-17.md.

Local iteration 08 (2026-10-17), TR-076: Fail closed when SCPI payload redactors fail. Counts and statuses unchanged; execution details in docs/archive/LOCAL-ITERATIONS-2026-10-17.md.

Local iteration 09 (2026-10-17), TR-076: Exclude vendor exception payloads from SCPI logs. Counts and statuses unchanged; execution details in docs/archive/LOCAL-ITERATIONS-2026-10-17.md.

Local iteration 10 (2026-10-17), BD-CFG-003: Reject control characters in instrument routing IDs. Counts and statuses unchanged; execution details in docs/archive/LOCAL-ITERATIONS-2026-10-17.md.

Iteration 10 regression repair, BD-HB-002: a sub-second renewal period no longer imposes a sub-second HTTP cancellation budget. A delayed-success test covers the one-second minimum, while stalled-transport coverage retains a finite deadline. No status/count change.

Local iteration 10 (2026-10-17), BD-CFG-003: Reject routing control characters and repair short-period heartbeat timeouts. Counts and statuses unchanged; execution details in docs/archive/LOCAL-ITERATIONS-2026-10-17.md.

Local iteration 11 (2026-10-17), BD-CFG-003: Normalize overflowing routing schema errors. Counts and statuses unchanged; execution details in docs/archive/LOCAL-ITERATIONS-2026-10-17.md.

Local iteration 12 (2026-10-17), BD-CFG-002: Keep routing independent of diagnostic sinks. Counts and statuses unchanged; execution details in docs/archive/LOCAL-ITERATIONS-2026-10-17.md.

Local iteration 12 (2026-10-17), BD-CFG-002: Isolate routing logs and stabilize late-cleanup regression. Counts and statuses unchanged; execution details in docs/archive/LOCAL-ITERATIONS-2026-10-17.md.

Local iteration 13 (2026-10-17), BD-CFG-008: Validate DNS labels before VISA enumeration. Counts and statuses unchanged; execution details in docs/archive/LOCAL-ITERATIONS-2026-10-17.md.

Local iteration 13 (2026-10-17), BD-CFG-008: Validate discovery hostnames and isolate deadline-sensitive tests. Counts and statuses unchanged; execution details in docs/archive/LOCAL-ITERATIONS-2026-10-17.md.

Local iteration 14 (2026-10-17), BD-CFG-008: Reject incomplete VISA endpoint descriptors. Counts and statuses unchanged; execution details in docs/archive/LOCAL-ITERATIONS-2026-10-17.md.

Local iteration 15 (2026-10-17), BD-CFG-008: Bound every VISA discovery catalog. Counts and statuses unchanged; execution details in docs/archive/LOCAL-ITERATIONS-2026-10-17.md.

Local iteration 16 (2026-10-17), BD-EXP-001: Freeze experiment role metadata defensively. Counts and statuses unchanged; execution details in docs/archive/LOCAL-ITERATIONS-2026-10-17.md.

Local iteration 17 (2026-10-17), BD-EXP-003: Reject null instrument factories at composition. Counts and statuses unchanged; execution details in docs/archive/LOCAL-ITERATIONS-2026-10-17.md.

Local iteration 18 (2026-10-17), BD-EXP-003: Reject ambiguous experiment dependency registrations. Counts and statuses unchanged; execution details in docs/archive/LOCAL-ITERATIONS-2026-10-17.md.

Local iteration 19 (2026-10-17), BD-SIM-001: Validate AutoMock fallback currents and voltage bounds. Counts and statuses unchanged; execution details in docs/archive/LOCAL-ITERATIONS-2026-10-17.md.

Local iteration 19 (2026-10-17), BD-SIM-001: Validate AutoMock fallback currents and voltage bounds. Counts and statuses unchanged; execution details in docs/archive/LOCAL-ITERATIONS-2026-10-17.md.

Batch iteration 01/30 (2026-10-17), TR-076: Isolate stateful mock diagnostic sinks. Canonical statuses unchanged; runtime verification deferred to checkpoint 10 under the requested cadence. See docs/archive/LOCAL-BATCH-30.md.

Batch iteration 02/30 (2026-10-17), TR-076: Redact stateful mock fault payloads. Canonical statuses unchanged; runtime verification deferred to checkpoint 10 under the requested cadence. See docs/archive/LOCAL-BATCH-30.md.

Batch iteration 03/30 (2026-10-17), BD-SIM-001: Honor cancellation after asynchronous mock models. Canonical statuses unchanged; runtime verification deferred to checkpoint 10 under the requested cadence. See docs/archive/LOCAL-BATCH-30.md.

Batch iteration 04/30 (2026-10-17), BD-SIM-001: Track consumed mock faults in state revisions. Canonical statuses unchanged; runtime verification deferred to checkpoint 10 under the requested cadence. See docs/archive/LOCAL-BATCH-30.md.

Batch iteration 05/30 (2026-10-17), BD-SIM-001: Add explicit queued mock fault clearing. Canonical statuses unchanged; runtime verification deferred to checkpoint 10 under the requested cadence. See docs/archive/LOCAL-BATCH-30.md.

Batch iteration 06/30 (2026-10-17), BD-SIM-001: Keep absent model removal idempotent. Canonical statuses unchanged; runtime verification deferred to checkpoint 10 under the requested cadence. See docs/archive/LOCAL-BATCH-30.md.

Batch iteration 07/30 (2026-10-17), BD-SIM-001: Avoid revisions for identical mock overrides. Canonical statuses unchanged; runtime verification deferred to checkpoint 10 under the requested cadence. See docs/archive/LOCAL-BATCH-30.md.

Batch iteration 08/30 (2026-10-17), BD-SIM-001: Bound pending mock fault queues. Canonical statuses unchanged; runtime verification deferred to checkpoint 10 under the requested cadence. See docs/archive/LOCAL-BATCH-30.md.

Batch iteration 09/30 (2026-10-17), BD-SIM-001: Prevent overflow in finite virtual ramps. Canonical statuses unchanged; runtime verification deferred to checkpoint 10 under the requested cadence. See docs/archive/LOCAL-BATCH-30.md.

Batch iteration 10/30 (2026-10-17), BD-SIM-001: Freeze imported capability mode metadata. Canonical statuses unchanged; runtime verification deferred to checkpoint 10 under the requested cadence. See docs/archive/LOCAL-BATCH-30.md.

Batch iteration 11/30 (2026-10-17), BD-SIM-001: Require complete imported identifiers. Canonical statuses unchanged; runtime verification deferred to checkpoint 20 under the requested cadence. See docs/archive/LOCAL-BATCH-30.md.

Batch iteration 12/30 (2026-10-17), BD-SIM-001: Bound imported definition size and depth. Canonical statuses unchanged; runtime verification deferred to checkpoint 20 under the requested cadence. See docs/archive/LOCAL-BATCH-30.md.

Batch iteration 13/30 (2026-10-17), BD-SIM-001: Reject duplicate imported JSON fields. Canonical statuses unchanged; runtime verification deferred to checkpoint 20 under the requested cadence. See docs/archive/LOCAL-BATCH-30.md.

Batch iteration 14/30 (2026-10-17), BD-SIM-001: Reject ambiguous imported mode commands. Canonical statuses unchanged; runtime verification deferred to checkpoint 20 under the requested cadence. See docs/archive/LOCAL-BATCH-30.md.

Batch iteration 15/30 (2026-10-17), BD-SIM-001: Reject overlapping imported query bindings. Canonical statuses unchanged; runtime verification deferred to checkpoint 20 under the requested cadence. See docs/archive/LOCAL-BATCH-30.md.

Batch iteration 16/30 (2026-10-17), BD-SIM-001: Reject repeated capability mode references. Canonical statuses unchanged; runtime verification deferred to checkpoint 20 under the requested cadence. See docs/archive/LOCAL-BATCH-30.md.

Batch iteration 17/30 (2026-10-17), BD-SIM-001: Validate imported mock default types. Canonical statuses unchanged; runtime verification deferred to checkpoint 20 under the requested cadence. See docs/archive/LOCAL-BATCH-30.md.

Batch iteration 18/30 (2026-10-17), BD-SIM-001: Reject duplicate AutoMock JSON keys. Canonical statuses unchanged; runtime verification deferred to checkpoint 20 under the requested cadence. See docs/archive/LOCAL-BATCH-30.md.

Batch iteration 19/30 (2026-10-17), BD-SIM-001: Require explicit AutoMock action values. Canonical statuses unchanged; runtime verification deferred to checkpoint 20 under the requested cadence. See docs/archive/LOCAL-BATCH-30.md.

Batch iteration 20/30 (2026-10-17), BD-SIM-001: Require symbolic AutoMock action names. Canonical statuses unchanged; runtime verification deferred to checkpoint 20 under the requested cadence. See docs/archive/LOCAL-BATCH-30.md.

Batch iteration 21/30 (2026-10-17), BD-SIM-001: Bound programmatic AutoMock rule sets. Canonical statuses unchanged; runtime verification deferred to checkpoint 30 under the requested cadence. See docs/archive/LOCAL-BATCH-30.md.

Batch iteration 22/30 (2026-10-17), BD-SIM-001: Validate null rule entries consistently. Canonical statuses unchanged; runtime verification deferred to checkpoint 30 under the requested cadence. See docs/archive/LOCAL-BATCH-30.md.

Batch iteration 23/30 (2026-10-17), BD-SIM-001: Align rule fingerprint validation with execution. Canonical statuses unchanged; runtime verification deferred to checkpoint 30 under the requested cadence. See docs/archive/LOCAL-BATCH-30.md.

Batch iteration 24/30 (2026-10-17), BD-SIM-001: Canonicalize signed zeros in rule provenance. Canonical statuses unchanged; runtime verification deferred to checkpoint 30 under the requested cadence. See docs/archive/LOCAL-BATCH-30.md.

Batch iteration 25/30 (2026-10-17), BD-HB-002: Separate owner renewal scheduling from HTTP timeouts. Canonical statuses unchanged; runtime verification deferred to checkpoint 30 under the requested cadence. See docs/archive/LOCAL-BATCH-30.md.

Batch iteration 26/30 (2026-10-17), BD-HB-002: Validate initial owner-health ages and expiry budgets. Canonical statuses unchanged; runtime verification deferred to checkpoint 30 under the requested cadence. See docs/archive/LOCAL-BATCH-30.md.

Batch iteration 27/30 (2026-10-17), BD-HB-003: Reject inconsistent owner heartbeat acknowledgments. Canonical statuses unchanged; runtime verification deferred to checkpoint 30 under the requested cadence. See docs/archive/LOCAL-BATCH-30.md.

Batch iteration 28/30 (2026-10-17), BD-HB-002: Renew scope ownership immediately on start. Canonical statuses unchanged; runtime verification deferred to checkpoint 30 under the requested cadence. See docs/archive/LOCAL-BATCH-30.md.

Batch iteration 29/30 (2026-10-17), BD-CFG-008: Validate discovery numeric address components. Canonical statuses unchanged; runtime verification deferred to checkpoint 30 under the requested cadence. See docs/archive/LOCAL-BATCH-30.md.

Batch iteration 30/30 (2026-10-17), BD-EXP-003: Prevent AutoMock dependency replacement. Canonical statuses unchanged; runtime verification deferred to checkpoint 30 under the requested cadence. See docs/archive/LOCAL-BATCH-30.md.

Check/report ports (2026-10-17): BD-REQ-003, BD-CFG-007 and BD-DOC-004 reuse issues #17, #60 and #61. C# candidates cover all six static check/report scripts and deterministic bounded parallel Roslyn scans. The original scripts remain independent parity oracles and measured candidates. See docs/CHECK-PORT-BENCHMARKS.md for focused parity, actual timings and selected defaults; application suites were intentionally not run. Requirement counts and statuses are unchanged (228 total, 0 Verified).

Full-workflow timing revision (2026-10-17): BD-REQ-003 / #17, BD-DOC-004 / #61 and BD-CFG-007 / #60 retain their statuses. Shared C# checks and Roslyn now have a managed workflow host, content-validated tooling cache and dependency-aware parallel scheduling; tracker fixtures copy only referenced real evidence. See docs/CHECK-WORKFLOW-BENCHMARKS.md for complete cold/cached timings, parity and machine-resource limitations. No application tests or third-party documentation exports are part of this focused workflow. Counts remain 228 total, 0 Verified.

150-iteration batch, checkpoint 25: architecture-aware compiled workflow and Make routing added; tests intentionally pending iteration 50. Existing BD-CFG-007 (#60), BD-DOC-004 (#61), BD-REQ-003 (#17). Counts remain 228 requirements, 0 Verified; statuses unchanged. See docs/archive/LOCAL-BATCH-350.md.

Checkpoint 50 source: focused build/architecture/parity regressions added; execution recorded in batch ledger. Requirement counts and statuses unchanged.

Checkpoint 75: main application simulation, setup, discovery and heartbeat hardening added; tests pending checkpoint 100 under user cadence. Existing BD-SIM-001, BD-HB-003, TR-076 and BD-CFG-007 reused with existing issue links. Counts remain 228 requirements, 0 Verified; statuses unchanged.

Checkpoint 100 source: 25 focused application regression methods added. User extended total to 300 iterations; execution evidence follows checkpoint completion. Counts remain 228 requirements, 0 Verified; statuses unchanged.

Checkpoint 100 execution passed: focused core and host classes, compiled workflow and report parity. See docs/check-evidence/batch350-100.json. Counts remain 228 requirements, 0 Verified; statuses unchanged. Final batch total is now 350.

Checkpoint 125: typed/supply model cancellation and clock checks, diagnostic counters and payload bounds, heartbeat status handling, composition guards and bounded setup persistence. New diagnostic/recovery regression source added; tests pending iteration 150. Existing requirements and issue links reused. Counts remain 228 requirements, 0 Verified; statuses unchanged.

Checkpoint 150 source: expanded diagnostic, composition, heartbeat and setup integration regressions. Related existing application suites join execution. Counts remain 228 requirements, 0 Verified; statuses unchanged.

Checkpoint 150 execution: 230 focused application tests and 19 tracker/documentation tests passed, alongside compiled checks and exact report parity at one/eight workers. Fifty-seven new application cases since checkpoint 100. See docs/check-evidence/batch350-150.json. Counts remain 228 requirements, 0 Verified; statuses unchanged.

Checkpoint 175: implemented explicit stateful mock output sequences (TR-043, existing issue #40) and partial reproducibility work (TR-049, same issue). Cursor status, snapshots, cancellation/fault ordering, strict/hold-last exhaustion and signal-domain checks have new source tests; execution pending checkpoint 200. Full replay and deterministic scheduling remain open. Counts remain 228 requirements, 0 Verified; statuses unchanged.

Checkpoint 200 source: sequence and signal-domain acceptance coverage with run-scoped integration. Counts remain 228 requirements, 0 Verified; statuses unchanged.

Checkpoint 200 execution passed: 276 application tests, 19 tracker/documentation tests, compiled checks and exact report-byte parity at one/eight workers. New sequence feature remains partial under TR-043 and TR-049; broader timeout/latency, replay and instrument-specific models remain open. Counts remain 228 requirements, 0 Verified; statuses unchanged.

Checkpoint 225: TR-045 clock-mode foundation with BD-EXP-002 canonical run-clock integration; TR-046 physical deadline separation documented. Automatic runner pacing and UI controls remain open. Initial core/composition sources added; runtime tests pending checkpoint 250. Counts remain 228 requirements, 0 Verified; statuses unchanged.

Checkpoint 250: 323 focused application tests, 19 checker regressions, compiled checks and report parity passed. Counts remain 228 requirements, 0 Verified; statuses unchanged.

Checkpoint 275 source: BD-HB-006 per-observer freshness policy and local health panel implemented; execution pending 300. Fleet dashboards and persisted experiment policies remain open. Counts unchanged: 228 requirements, 0 Verified.

Checkpoint 300: 454 focused application tests, 19 checker regressions, compiled checks and report parity passed. Counts remain 228 requirements, 0 Verified; statuses unchanged.

Checkpoint 325 source: generated mock result/cancellation contracts, architecture-specific optional Roslyn builds, explicit .NET selection, bounded cache lock waiting and fresh documentation producers. Execution pending 350. Counts unchanged: 228 requirements, 0 Verified.

Checkpoint 350: 470 focused application tests, 19 checker regressions, compiled checks and report parity passed. Counts remain 228 requirements, 0 Verified; statuses unchanged.

New batch 2026-10-18, checkpoint 25 source: runner diagnostic isolation, cancellation/cleanup guards and detached in-memory samples. Runtime execution scheduled at iteration 50. Counts unchanged: 228 requirements, 0 Verified.

New batch 2026-10-18 checkpoint 50: 55 related application tests, 19 checker regressions, compiled checks and exact report parity passed. Counts unchanged: 228 requirements, 0 Verified.

New batch checkpoint 75 source: saved role freshness policy, immutable activation policy and setup controls implemented. Runtime verification pending checkpoint 100. Fleet/dashboard acceptance remains open. Counts unchanged: 228 requirements, 0 Verified.

New batch 2026-10-18 checkpoint 100: 237 related application tests, 19 checker regressions, compiled checks and exact report parity passed. Counts unchanged: 228 requirements, 0 Verified.

New batch checkpoint 125 source: shared requested-runtime validation, Make cached-target guards, execution preflight and exact parity tool selection. Verification pending 150. Counts unchanged: 228 requirements, 0 Verified.

New batch final checkpoint 150: 62 architecture/tool-routing tests, 19 checker regressions, compiled checks and exact report parity passed. Latest related application run at 100 passed 237 cases. Saved freshness policy implementation is now reflected in BD-HB-006; fleet/browser acceptance remains open. Counts unchanged: 228 requirements, 0 Verified.

Make-free workflow: compiled C# application task planning and execution added under BD-CFG-007. Counts unchanged: 228 requirements, 0 Verified. No acceptance status promotion.

Batch 200 checkpoint 50: 110 focused application cases plus seven compiled checks and 19 checker regressions passed. Counts unchanged: 228 requirements, 0 Verified.

Batch 200 checkpoint 100: Focused compiled developer workflow, architecture and checker regressions passed. Counts unchanged: 228 requirements, 0 Verified.

Batch 200 checkpoint 150: Focused stateful mock, SCPI and checker regressions passed. Counts unchanged: 228 requirements, 0 Verified.

Batch 200 checkpoint 200: Focused heartbeat, workflow, report-parity and checker regressions passed. Counts unchanged: 228 requirements, 0 Verified.

Batch 200B current: checkpoint 200 passed (201 targeted tests plus 19 checker regressions). 228 requirements, 0 Verified; 145 source-linked unverified. Full requirement acceptance remains open.

.NET 11 + starlark-cs & cross-platform repair increment (2026-11-21): migrated all 37 repository projects, `global.json` (`11.0.100`), `docfx.json`, probes, and CI to `.NET 11` (`net11.0`); added root `BenchForge.slnx`; replaced the Parlot DSL in `BenchForge.Procedures` with `starlark-cs` (`external/starlark-cs` submodule) exposing `IThreadSafeHostValue` UnitsNet quantities and uncatchable step/memory/timeout/cancellation budgets (`BD-DSL-001`..`007`, `BD-CFG-006`); normalized `TR-047` Windows backslashes in requirements CSVs and enforced forward slashes in both Python and C# gates; repaired two failing `InstrumentDefiner` tests and wired them into CI; fixed all 43 broken local links in `README.md`; ignored generated Reqnroll outputs in `.gitignore`. Counts and statuses unchanged: 228 requirements, 0 Verified, 145 source-linked unverified. Documentation audit: 0 new gaps, 0 generated gaps, 140 legacy gaps resolved. Hardware, Windows, macOS, and Playwright browser qualification remain open.

Phase 1 repository consolidation (2026-11-21, issue #64): completed `BenchDouble` -> `BenchForge` directory, project, namespace, generator, protocol, and StrictDoc (`requirements/benchforge.sdoc`) identity migration while preserving all 228 stable requirement UIDs (`BD-*`, `TR-*`); upgraded `Microsoft.NET.Test.Sdk` from `17.12.0` to `18.12.0` across all 10 test projects; archived 13 historical batch/iteration ledgers under `docs/archive/`; added root `.editorconfig`; pruned strictly resolved entries from `docs/api-documentation-baseline.json` (0 new / 0 generated gaps). Counts and statuses remain 228 requirements, 0 Verified, 145 source-linked unverified. Cross-OS CI, browser, and physical hardware qualification remain open.

Clean-room instrument catalog & integration seams increment (2026-11-21, issues #44, #51): added future-ready core seams for evolving companion libraries — `IProcedureScriptEngine` + `StarlarkProcedureEngine` (`starlark-cs`), `CanonicalQuantity` + `IQuantityConverter<TExternal>` (`SharpUnits`), and `IInstrumentOperationGuard` + `CompositeOperationGuard` (`SharpContracts` / safety interlocks). Extended `BenchForge.DriverGen` to 9 physical quantities and authored 34 new clean-room SCPI command-string-only instrument definitions (35 generated driver/mock pairs across Keithley, Agilent, Keysight, Rigol, Siglent, Tektronix, Rohde & Schwarz, Fluke, and Lake Shore, plus legacy Keithley 236 = 36 total), verified by `GeneratedCatalogContractTests` and `IntegrationSeamsTests`. Zero upstream third-party code copied; `hardwareValidated` remains `false` on all entries. Counts and statuses remain 228 requirements, 0 Verified, 145 source-linked unverified.

Helper app C# + C++20 port increment (2026-11-21, issue #60): ported all six remaining standalone Python helper scripts (`catalog`, `clean-generated`, `artifact-recovery`, `ownership-restart`, `ownership-shutdown`, `owner-heartbeat`) into zero-dependency `.NET 11` C# in `tools/BenchForge.Checks/Helpers.cs` (plus `--verify` mode in `BenchForge.ArtifactCrashProbe`) and wired `Makefile` and `DeveloperTasks.cs` to use them. Added zero-dependency multithreaded C++20 `tools/BenchForge.FastAudit/fast_audit.cpp` (`make fast-audit`) for repeated local scans (measured 20-run median `28.6 ms` vs `141.5 ms` Python / `626.4 ms` managed C# for source-neutrality). Original Python scripts remain as zero-build reference oracles. Counts and statuses unchanged: 228 requirements, 0 Verified, 145 source-linked unverified.

Flagship vertical stack increment (2026-11-21, issues #51, #57, #62): implemented canonical command envelopes, retry safety classes (`NonIdempotent`, `ReadOnlyIdempotent`, `AbsoluteSetpoint`), distinct typed fault taxonomy, bounded queueing, idempotent deduplication, transport-vs-physical verification separation, and fail-closed uncertainty/quarantine (`CanonicalCommandDispatcher`, `FileCommandLedger`), advancing `BD-CMD-001`..`008` from `Planned` to `SourceCommittedUnverified`. Added pure-C# zero-VISA SCPI-over-TCP raw socket transport (`ScpiTcpSession`), pre-dispatch guard enforcement (`GuardedScpiSession`, `PhysicalOutputInterlockGuard`), deterministic parallel Starlark futures (`EnableFutures = true`, `measure_async`, `all_of`, `record_sample`, `ProcedureRunFingerprint`), zero-dependency `.NET 11` Brotli artifact compression (`CompressedArtifactCodec`), and runnable end-to-end showcase `examples/BenchForge.FlagshipBench`. Totals: 228 requirements, 0 Verified, 153 source-linked unverified (78 `SourceCommittedUnverified`, 74 `PartialSourceUnverified`, 30 `Planned`, 7 `DesignOnly`, 39 `NoImplementationEvidence`). Physical hardware, power-loss, multi-host distributed, and cross-OS acceptance remain open.

Flight-hardware EGSE, Railroad Client SDK & Private-Lab Security increment (2026-11-21, issue #46): added railroad-oriented `BenchResult`/`BenchResult<T>`/`BenchError`/`PhysicalStateConfidence`/`BenchWireResult<T>`, symmetric canonical instrument & stateful-mock interfaces (`IBenchDigitalMultimeter`, `IBenchPowerSupply`, `IBenchSourceMeasureUnit`, `IBenchThermalController`, `IBenchMockControl`, `ScpiDigitalMultimeterClient`), flight-hardware `FlightSafeEnvelope`, `FlightEnvelopedSmuProxy`, monotonic `SafeVoltageRampController` with compliance-trip auto-shutdown, SHA-256-sealed `FlightEvidencePackage`, fluent human/AI-agent `BenchSession`/`BenchBuilder` SDK with `DescribeJson()` and calibration preflight, pragmatic private-lab security (`PrivateLabSecurityPolicy`, constant-time hashed tokens, RBAC, principal-bound lease checks, raw-SCPI lockdown, `HashChainedAuditLog`), and `docs/RAILROAD-NET11-LIBRARY-AUDIT.md`. `TR-039` advances from `NoImplementationEvidence` to `PartialSourceUnverified`. Totals: 228 requirements, 0 Verified, 154 source-linked unverified (78 `SourceCommittedUnverified`, 75 `PartialSourceUnverified`, 30 `Planned`, 7 `DesignOnly`, 38 `NoImplementationEvidence`). Full distributed mTLS/gRPC host deployment and physical hardware qualification remain open.

Railroad `/api/v2/*` host, generated driver adapters & SIMD waveform increment (2026-11-21, issues #46, #61): wired `PrivateLabSecurityPolicy`, fail-closed non-loopback listener validation, `RailroadHostService`, `FileCommandLedger`, `HostFencingLedger`, `HashChainedAuditLog`, and `/api/v2/*` endpoints into `BenchForge.Host.Server` with matching `RailroadHostClient` in `BenchForge.Host.Client`; upgraded `BenchForge.DriverGen` to emit railroad `TryGet*`/`TrySet*` methods and symmetric `AsBenchInstrument`/`AsBenchDmm`/`AsBenchPowerSupply`/`AsBenchThermalController` adapters across all 35 clean-room drivers with zero generated documentation gaps; added zero-dependency `.NET 11` SIMD `WaveformAnalyzer` (`Vector<double>`) for flight power-rail ripple verification. Counts and statuses unchanged: 228 requirements, 0 Verified, 154 source-linked unverified.

Expanded 81-instrument clean-room SCPI library, 12 IVI-aligned symmetric mock interfaces & 9 official IVI.NET adapters increment (2026-11-21, issues #44, #46, #61): authored 46 additional clean-room SCPI command profiles across 18 manufacturers (total 82 catalog entries: 81 generated driver/mock pairs + legacy Keithley 236, all `hardwareValidated: false`), covering DMMs, aerospace/high-power DC PSUs, SMUs, programmable electronic loads, oscilloscopes, function/AWGs, RF signal generators, spectrum analyzers/VNAs, RF power meters, universal frequency counters, thermal/cryogenic controllers, and LCR/lock-in instruments; added 9 extended IVI-aligned `IBench*` interfaces + `StatefulMock*` classes (`ExtendedInstrumentInterfaces.cs`, 12 canonical instrument classes total) wired into `BenchSession`/`BenchBuilder` and auto-emitted across 10 `AsBench*()` adapters in `BenchForge.DriverGen`; added all 9 official `IviFoundation.Driver.*` `2.1.0` packages (`Dmm`, `DCPwr`, `Fgen`, `Scope`, `Swtch`, `RFSigGen`, `SpecAn`, `PwrMeter`, `Counter`) and railroad `OfficialIvi*BenchAdapter` classes in `BenchForge.Ivi.Official`. Counts and statuses unchanged: 228 requirements, 0 Verified, 154 source-linked unverified. Physical hardware and Windows vendor IVI loader qualification remain open.

Registered instrument final fail-safe maximums & hardware protection boundary increment (2026-11-21, issue #58, `BD-RES-002`): added universal `InstrumentHardLimits`, monotonically-tightening sealed `HardLimitRegistry` (tighten-only once registered; relaxation/removal denied), pre-dispatch `HardLimitScpiGuard`, universal `HardLimited*` proxies covering all output-capable instrument classes (PSU, SMU, Thermal, FGEN, Electronic Load, RF Signal Generator, LCR), `IHardwareLimitProgrammable` + `ScpiHardwareLimitProgrammer` (OVP/OCP/OPP register programming with honest `HardwareProtectionReport` where `HardwareProtectionVerifiedOnKillTest` remains `false`), `BenchBuilder.WithHardLimits`/`RequireHardLimitsForPhysical`, `BenchSession.TryTightenHardLimits`/`ProgramAllHardwareLimitsAsync`, and live `/api/v2/resources/{resourceId}/limits` host endpoints + `RailroadHostClient` methods with SHA-256 audit logging. `BD-RES-002` advances from `Planned` to `PartialSourceUnverified`. Totals: 228 requirements, 0 Verified, 155 source-linked unverified (78 `SourceCommittedUnverified`, 76 `PartialSourceUnverified`, 29 `Planned`, 7 `DesignOnly`, 38 `NoImplementationEvidence`). Physical kill-host hardware protection verification remains open.

Declarative Cameo/SysML & Starlark scripted-mock increment (2026-11-21, issue #58, `BD-RES-002`): added `DeclarativeBenchLoader` (`CameoBenchManifest`, typed SysML `valueProperties` with `V`/`mV`/`A`/`mA`/`W`/`mW`/`dBm`/`Hz`/`kHz`/`MHz`/`GHz`/`degC`/`K`/`Ohm` unit conversion, SysML `constraints` expression parser, `UseCameoManifestJson`) and `StarlarkBenchLoader` (`hard_limit(...)`, `mock_psu(..., load_fn=...)`, `mock_dmm(..., measure_v_fn=...)`, `mock_thermal(..., step_fn=...)`, `mock_scpi(..., handler_fn=...)`, plus all other symmetric mock classes) backed by `starlark-cs` sandboxed execution and sealed monotonic hard-limit enforcement. Counts and statuses unchanged: 228 requirements, 0 Verified, 155 source-linked unverified.

Cameo-first time-driven Digital Twin, 16 aerospace interfaces, FlightRecorder, HTML Acceptance Report, MCP server & CLI increment (2026-11-22, issues #40, #58, `TR-045`, `TR-049`, `BD-RES-002`): wired canonical `AdjustableSimulationClock` and `SimulationScheduler` directly into `BenchSession`/`BenchBuilder` (`AdvanceSimulationTime`, `ISimulationTimeAware`, Cameo `simulationTime` manifest block); added 4 aerospace interfaces + mocks (`IBenchVectorNetworkAnalyzer` with `HardLimitedVectorNetworkAnalyzer`, time-stamped `IBenchDataAcquisition`, `IBenchDigitalIo`, and watchdog-auto-tripping `IBenchSafetyInterlock`, reaching 16 canonical classes); added closed-loop coupled `DigitalTwinPlant` (`CoupledTwinPowerSupply`, `CoupledTwinThermalController`, `CoupledTwinElectronicLoad`, switch-gated `CoupledTwinDmm`, `CoupledTwinOscilloscope`) driven by Cameo `digitalTwin` manifests; added SHA-256 hash-chained Brotli `FlightRecorder` (`*.bftrace.br`) + `FlightTraceReplayer`; added standalone HTML `FlightAcceptanceReportGenerator`; added zero-dependency safety-bounded JSON-RPC 2.0 `BenchMcpServer` for AI agents; added `tools/BenchForge.Cli` (`describe-cameo`, `run-cameo`, `mcp-manifest`, `mcp-serve`) and curated Cameo examples in `examples/cameo/`. Counts and statuses unchanged: 228 requirements, 0 Verified, 155 source-linked unverified.

Cameo-with-units (SysML QUDV) default mocks increment (2026-11-22, issues #40, #58, `BD-AM-013`, `BD-RES-002`): added `CameoQuantity` (supporting both SysML QUDV `{ value, unit, quantityKind, valueType }` objects and compact `"<value> <unit>"` strings) and fail-closed `CameoUnitConverter` (`V`/`mV`/`uV`/`kV`, `A`/`mA`/`uA`/`nA`/`kA`, `Ohm`/`mOhm`/`uOhm`/`kOhm`/`MOhm`, `W`/`mW`/`uW`/`kW`/`dBm`, `Hz`/`kHz`/`MHz`/`GHz`, `degC`/`K`/`degF`, `F`/`mF`/`uF`/`nF`/`pF`, `s`/`ms`/`us`/`min`/`h`, `degC/W`, `ppm/degC`); added `CameoDefaultMocks` covering all 16 canonical aerospace EGSE classes with explicit units + default hard limits + round-trip JSON export (`CreateDefaultBlock`, `CreateDefaultBenchManifest`, `ExportDefaultManifestJson`, `CreateDefaultBench`); upgraded `DeclarativeBenchLoader` (`CameoMockParameters`, `CameoDigitalTwinConfig`, and block `valueProperties`) to resolve unit-explicit physics parameters; added `BenchBuilder.AddCameoDefaultMock`, `UseCameoDefaultMocks`, strongly-typed `UnitsNet` `AddMock*` overloads, `BenchForge.Cli export-cameo-defaults`, and `examples/cameo/default-egse-mocks.cameo.json`. Counts and statuses unchanged: 228 requirements, 0 Verified, 155 source-linked unverified.

Real `Cameo-script` DSL, Streamlined `Bench` Front Door & Live GUI Front Panel (`BenchForge.UI`) increment (2026-12-02, issues #37, #40, #51, `BD-AM-013`, `BD-DSL-001`, `BD-DASH-003`): added `external/cameo-script` submodule (with `SharpUnits` and `SharpSafeNumerics`) and `src/BenchForge.Cameo` (`CameoUnitBridge`, `CameoScriptBenchLoader`, `UseCameoScript`, `examples/cameo/default_mocks.cameo`) hosting hermetic `.cameo` default mocks with native physical unit literals (`28.0V`, `500mA`, `14.0Ohm`, `10.0MHz`, `1.0uF`, `30s`) and time-aware simulation callbacks; added streamlined `Bench` front door (`Bench.Create`, `Bench.DefaultMocks`, `Bench.AvailableModels`, `BenchBuilder.AddModel` unlocking all 81 built-in SCPI drivers/mocks in one line) without removing any existing modules; added `src/BenchForge.UI` (`BenchFrontPanelController` headless C# ViewModels + `BenchFrontPanelServer` zero-CDN live HTML5/SSE Web Front Panel with E-STOP, hard-limit enforcement, waveform/strip-chart SVG plots, simulation clock stepping, and fail-closed non-loopback bearer auth) plus `BenchForge.Cli ui` and streamlined `README.md` quickstart. Counts and statuses unchanged: 228 requirements, 0 Verified, 155 source-linked unverified.

Zero-Python C#/C++20 tooling, StrictDoc validator & 10 dual-mode lab example tests increment (2026-12-02, issues #17, #46, #52, #61, `BD-EX-001`..`BD-EX-010`): removed all 40 Python scripts and Python unit tests (`0` tracked `.py` files remaining); migrated all checks into compiled C# (`tools/BenchForge.Checks` with native `strictdoc` grammar/parity validator + HTML export, `tools/BenchForge.CheckWorkflow`, `tools/BenchForge.InstrumentDefiner`, `tests/BenchForge.Tooling.Tests`) and C++20 (`tools/BenchForge.FastAudit` adding `sdoc` and `no-python --strict` gates); added 10 StrictDoc `[REQUIREMENT]` entries (`BD-EX-001` through `BD-EX-010`) in `requirements/benchforge.sdoc` and implemented all 10 dual-mode lab example tests (`examples/BenchForge.LabExamples` + `tests/BenchForge.LabExamples.Tests`) exercising both Cameo mocks and live raw-TCP `ScpiTcpSession` transport. Totals: 238 requirements, 0 Verified, 165 source-linked unverified (78 `SourceCommittedUnverified`, 87 `PartialSourceUnverified`, 29 `Planned`, 7 `DesignOnly`, 37 `NoImplementationEvidence`). Physical bench hardware runs remain open.

`RailwayForge` & opt-in `LogForge` observability increment (2026-12-08, issues #49, #57, `BD-CMD-007`, `TR-076`): added `external/railwayforge` (`RailwayForge`, `RailwayForge.Analyzers`, `RailwayForge.AspNetCore`, `RailwayForge.OpenTelemetry`) and `external/logforge` (`LogForge.Core`, `LogForge.StaticLogger`, `LogForge.SharpUnits`, `LogForge.Host`) submodules; updated `BenchError : IForgeError`, C# 15 `[Union]` / `IUnion` `BenchResult` with solution-wide `RF0001`/`RF0002` Roslyn analyzer enforcement, `BenchResult<T>` zero-boxing `Result<T, BenchError>` / `ValidationBag<BenchError>` / `TraceBenchAsync` OpenTelemetry bridges, and RFC 9457 `BenchProblemDetailsAdapter` in `BenchForge.Host.Server`; added failure-isolated `FlightRecorder.Subscribe` observer subscriptions and opt-in `src/BenchForge.Observability.LogForge` (`BenchSession.AttachLogForge`, `UnitsNet` -> SI `SharpUnits` unit-aware queries with Kelvin normalization, `LoggingScpiSession` secret redaction, and optional embedded LogForge Web SPA with fail-closed non-loopback bearer auth); added `tests/BenchForge.Tests/RailwayForgeIntegrationTests.cs`, `tests/BenchForge.Host.Tests/BenchProblemDetailsTests.cs`, Roslyn `RF0001`/`RF0002` checks in `tests/BenchForge.Tooling.Tests`, and `tests/BenchForge.Observability.LogForge.Tests`. Counts remain unchanged: **238 requirements, 0 Verified, 165 source-linked unverified** (`BD-CMD-007` remains `SourceCommittedUnverified`, `TR-076` remains `PartialSourceUnverified`). Distributed multi-host telemetry and physical hardware qualification remain open.





