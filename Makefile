# Optional compatibility entrypoints. Primary workflow: ./build.ps1 (compiled C#).
.DEFAULT_GOAL := setup
DOTNET ?= $(if $(wildcard .tools/dotnet/dotnet),$(CURDIR)/.tools/dotnet/dotnet,dotnet)
PWSH ?= $(if $(filter Windows_NT,$(OS)),powershell,pwsh)
CHECKS_ARCH ?= auto
CHECKS_CONFIGURATION ?= Release
CHECKS_RID ?=
CHECK_HOST = $(PWSH) -NoLogo -NoProfile -NonInteractive -File scripts/checks.ps1 -Dotnet "$(DOTNET)" -Architecture "$(CHECKS_ARCH)" -Configuration "$(CHECKS_CONFIGURATION)" $(if $(strip $(CHECKS_RID)),-RuntimeIdentifier "$(CHECKS_RID)",)

# Windows local measurements: docs/CHECK-PORT-BENCHMARKS.md. Build native tools
# only for optional microbenchmarks; normal checks use the validated managed host.
CHECKS_NATIVE_PATH := .tools/checks/native/$(CHECKS_RID)/$(CHECKS_CONFIGURATION)/BenchForge.Checks$(if $(filter Windows_NT,$(OS)),.exe,)
CHECKS_NATIVE := "$(CURDIR)/$(CHECKS_NATIVE_PATH)"
CHECKS_SOURCES := $(wildcard tools/BenchForge.Checks/*.cs) tools/BenchForge.Checks/BenchForge.Checks.csproj tools/BenchForge.Checks/scoreboard.html
ROSLYN_DLL := .tools/roslyn/$(CHECKS_RID)/$(CHECKS_CONFIGURATION)/BenchForge.DocumentationAudit.dll
ROSLYN_JOBS ?= 8

CHECK_RUNTIME = $(PWSH) -NoLogo -NoProfile -NonInteractive -File scripts/check-runtime.ps1 -RuntimeIdentifier "$(CHECKS_RID)" -Architecture "$(CHECKS_ARCH)" -Configuration "$(CHECKS_CONFIGURATION)"
CHECKS_MANAGED_DLL := .tools/checks/managed/$(CHECKS_RID)/$(CHECKS_CONFIGURATION)/BenchForge.Checks.dll

.PHONY: checks-native-plan checks-execution-plan
checks-native-plan:
	$(if $(strip $(CHECKS_RID)),,$(error Set CHECKS_RID explicitly for optional native and standalone tools))
	$(CHECK_RUNTIME)

checks-execution-plan: checks-native-plan
	$(CHECK_RUNTIME) -RequireExecution

$(CHECKS_NATIVE_PATH): $(CHECKS_SOURCES) | checks-native-plan
	$(if $(CHECKS_RID),,@$(error Set CHECKS_RID explicitly, for example win-x64 or linux-arm64))
	"$(DOTNET)" publish tools/BenchForge.Checks -c $(CHECKS_CONFIGURATION) -r $(CHECKS_RID) -p:PublishAot=true -p:IlcOptimizationPreference=Speed -p:ILLinkTreatWarningsAsErrors=true -o .tools/checks/native/$(CHECKS_RID)/$(CHECKS_CONFIGURATION)

$(ROSLYN_DLL): tools/BenchForge.DocumentationAudit/Program.cs tools/BenchForge.DocumentationAudit/RoslynAudit.cs tools/BenchForge.DocumentationAudit/BenchForge.DocumentationAudit.csproj | checks-native-plan
	$(if $(CHECKS_RID),,@$(error Set CHECKS_RID explicitly for the optional standalone Roslyn build))
	"$(DOTNET)" build tools/BenchForge.DocumentationAudit -c $(CHECKS_CONFIGURATION) -r $(CHECKS_RID) -o .tools/roslyn/$(CHECKS_RID)/$(CHECKS_CONFIGURATION) --disable-build-servers -m:1 -nr:false -p:UseSharedCompilation=false

.PHONY: checks-native check-ports checks
# Full check/report workflow: one managed build, content-validated cache, parallel checks.
checks:
	$(CHECK_HOST)

.PHONY: checks-prepare checks-plan checks-only
checks-prepare:
	$(CHECK_HOST) -PrepareOnly

checks-plan:
	$(CHECK_HOST) -PlanOnly

checks-only:
	$(CHECK_HOST) -Command checks-only

.PHONY: checks-native check-ports
checks-native: $(CHECKS_NATIVE_PATH)

check-ports: checks-execution-plan
	$(CHECK_HOST) -Command identity
	$(MAKE) checks-native "$(ROSLYN_DLL)"
	"$(DOTNET)" build tools/BenchForge.Checks -c $(CHECKS_CONFIGURATION) -r $(CHECKS_RID) -o .tools/checks/managed/$(CHECKS_RID)/$(CHECKS_CONFIGURATION) --disable-build-servers -m:1 -nr:false -p:UseSharedCompilation=false
	$(DOTNET) test tests/BenchForge.Tooling.Tests/BenchForge.Tooling.Tests.csproj -c $(CHECKS_CONFIGURATION)



.PHONY: alpha-check demo-alpha import-check setup setup-windows requirements generate build test test-browser verify demo demo-normal demo-thermal demo-experiment demo-automock demo-automock-json demo-typed-meter demo-generated-mock demo-procedure demo-dashboard check-generated definer-check setup-browser scoreboard requirements-check

setup:
	bash scripts/bootstrap.sh

setup-windows:
	pwsh -File scripts/bootstrap.ps1

requirements-check:
	$(CHECK_HOST) -Command requirements
	$(CHECK_HOST) -Command strictdoc
	$(DOTNET) test tests/BenchForge.Tooling.Tests/BenchForge.Tooling.Tests.csproj -c Release

scoreboard:
	$(CHECK_HOST) -Command scoreboard

setup-browser:
	bash scripts/bootstrap.sh --browser

requirements: requirements-check scoreboard
	"$(DOTNET)" run --project tools/BenchForge.Checks/BenchForge.Checks.csproj -c Release -- strictdoc --output build/requirements/index.html

generate:
	$(CHECK_HOST) -Command generate

# Discover projects so new libraries/examples/tools participate automatically.
build:
	$(CHECK_HOST) -Command build

test:
	$(CHECK_HOST) -Command test

test-browser:
	$(DOTNET) build tests/BenchForge.Browser.Tests/BenchForge.Browser.Tests.csproj
	$(DOTNET) run --project tools/BenchForge.BrowserSetup -- install chromium
	$(DOTNET) test tests/BenchForge.Browser.Tests/BenchForge.Browser.Tests.csproj --no-build

verify: requirements build test docs artifact-recovery

check-generated:
	"$(DOTNET)" run --project tools/BenchForge.Checks/BenchForge.Checks.csproj --configuration Release -- catalog
	"$(DOTNET)" run --project tools/BenchForge.DriverGen/BenchForge.DriverGen.csproj -- instrument-definitions src/BenchForge/Generated --check

demo:
	$(DOTNET) run --project examples/BenchForge.DiDemo/BenchForge.DiDemo.csproj

demo-normal:
	$(DOTNET) run --project examples/BenchForge.DiDemo/BenchForge.DiDemo.csproj -- --normal

demo-thermal:
	$(DOTNET) run --project examples/BenchForge.ThermalCycleDemo/BenchForge.ThermalCycleDemo.csproj

demo-experiment:
	$(DOTNET) run --project examples/BenchForge.ExperimentDemo/BenchForge.ExperimentDemo.csproj

demo-dashboard:
	@echo "Open http://127.0.0.1:5278/dashboard/ after the server starts"
	$(DOTNET) run --project src/BenchForge.Host.Server/BenchForge.Host.Server.csproj

demo-automock:
	$(DOTNET) run --project examples/BenchForge.ExperimentDemo/BenchForge.ExperimentDemo.csproj -- --automock

demo-automock-json:
	$(DOTNET) run --project examples/BenchForge.ExperimentDemo/BenchForge.ExperimentDemo.csproj -- --automock-json

demo-typed-meter:
	$(DOTNET) run --project examples/BenchForge.TypedMockDemo/BenchForge.TypedMockDemo.csproj

demo-procedure:
	$(DOTNET) run --project examples/BenchForge.ProcedureDemo/BenchForge.ProcedureDemo.csproj

demo-generated-mock:
	$(DOTNET) run --project examples/BenchForge.GeneratedMockDemo/BenchForge.GeneratedMockDemo.csproj

# Compiled C# InstrumentDefiner metadata checks (zero Python).
definer-check:
	$(DOTNET) test tests/BenchForge.Tooling.Tests/BenchForge.Tooling.Tests.csproj -c Release
	$(DOTNET) run --project tools/BenchForge.InstrumentDefiner/BenchForge.InstrumentDefiner.csproj -c Release -- discover instrument-definitions

.PHONY: docs docs-check
docs-check:
	$(CHECK_HOST) -Command roslyn
	$(CHECK_HOST) -Command docs
	$(DOTNET) test tests/BenchForge.Tooling.Tests/BenchForge.Tooling.Tests.csproj -c Release

docs: check-generated docs-check
	$(DOTNET) tool run docfx docfx.json

.PHONY: demo-capture artifact-check artifact-recovery ownership-probes
demo-capture:
	$(DOTNET) run --project examples/BenchForge.CaptureDemo

artifact-check: artifact-recovery
	$(DOTNET) test tests/BenchForge.Artifacts.Tests

artifact-recovery:
	"$(DOTNET)" build tools/BenchForge.ArtifactCrashProbe
	"$(DOTNET)" run --project tools/BenchForge.Checks/BenchForge.Checks.csproj --configuration Release -- artifact-recovery --dotnet "$(DOTNET)"

ownership-probes:
	"$(DOTNET)" build tools/BenchForge.RecoveryProbe --configuration Release
	"$(DOTNET)" run --project tools/BenchForge.Checks/BenchForge.Checks.csproj --configuration Release -- ownership-restart --dotnet "$(DOTNET)"
	"$(DOTNET)" run --project tools/BenchForge.Checks/BenchForge.Checks.csproj --configuration Release -- ownership-shutdown --dotnet "$(DOTNET)"
	"$(DOTNET)" run --project tools/BenchForge.Checks/BenchForge.Checks.csproj --configuration Release -- owner-heartbeat --dotnet "$(DOTNET)"

# Focused .NET 11 alpha verification, without expanding distributed-host scope.
import-check:
	$(DOTNET) test tests/BenchForge.Tests/BenchForge.Tests.csproj --configuration Release --filter "FullyQualifiedName~ImportedInstrumentDefinitionTests|FullyQualifiedName~InstrumentImportPipelineTests"

demo-alpha:
	$(DOTNET) run --project examples/BenchForge.AlphaDemo/BenchForge.AlphaDemo.csproj --configuration Release

alpha-check: check-generated import-check demo-alpha
	$(DOTNET) test tests/BenchForge.Host.Tests/BenchForge.Host.Tests.csproj --configuration Release

.PHONY: instrument-source-inventory
instrument-source-inventory:
	$(DOTNET) run --project tools/BenchForge.InstrumentDefiner/BenchForge.InstrumentDefiner.csproj -c Release -- discover instrument-definitions

.PHONY: instrument-normalize
instrument-normalize:
	$(DOTNET) run --project tools/BenchForge.InstrumentDefiner/BenchForge.InstrumentDefiner.csproj -c Release -- normalize instrument-definitions

# Schema-v2 simulation-only emitter. Never enables physical I/O from unreviewed data.
.PHONY: generate-v2-preview check-v2-preview
V2_PREVIEW_DIR ?= generated/BenchForge.Instruments/Code
generate-v2-preview:
	$(DOTNET) run --project tools/BenchForge.DriverGen/BenchForge.DriverGen.csproj -- --preview-v2 instrument-definitions/drafts $(V2_PREVIEW_DIR)

check-v2-preview:
	$(DOTNET) run --project tools/BenchForge.DriverGen/BenchForge.DriverGen.csproj -- --preview-v2 instrument-definitions/drafts $(V2_PREVIEW_DIR) --check

# Dedicated disposable schema-v2 generated C# project.
.PHONY: build-generated clean-generated
build-generated: generate-v2-preview
	$(DOTNET) build generated/BenchForge.Instruments/BenchForge.Instruments.csproj --configuration Release

clean-generated:
	"$(DOTNET)" run --project tools/BenchForge.Checks/BenchForge.Checks.csproj --configuration Release -- clean-generated

# High-speed C++20 native helper for repeated local scans.
FAST_AUDIT_BIN := .tools/fast-audit/benchforge-fast-audit$(if $(filter Windows_NT,$(OS)),.exe,)
CXX ?= g++
.PHONY: build-fast-audit fast-audit
$(FAST_AUDIT_BIN): tools/BenchForge.FastAudit/fast_audit.cpp
	mkdir -p .tools/fast-audit
	$(CXX) -O3 -std=c++20 -pthread tools/BenchForge.FastAudit/fast_audit.cpp -o "$(FAST_AUDIT_BIN)"

build-fast-audit: $(FAST_AUDIT_BIN)

fast-audit: $(FAST_AUDIT_BIN)
	"$(FAST_AUDIT_BIN)" all --strict

# Shared-signal stateful mock integration tests (source, meter, oscilloscope).
.PHONY: test-virtual-bench
test-virtual-bench:
	$(DOTNET) test tests/BenchForge.Tests/BenchForge.Tests.csproj --configuration Release --filter "FullyQualifiedName~VirtualSignalBusTests|FullyQualifiedName~VirtualBenchTests"

# Full tracked-file source-neutrality audit and XML API documentation verification.
.PHONY: source-audit source-audit-strict xdoc-check
source-audit:
	$(CHECK_HOST) -Command neutrality

source-audit-strict:
	$(CHECK_HOST) -Command neutrality-strict

xdoc-check: docs-check
	$(DOTNET) build generated/BenchForge.Instruments/BenchForge.Instruments.csproj --configuration Release -p:GenerateDocumentationFile=true

# Run the measured native preflight; Python remains available without a build toolchain.
# Roslyn remains the authoritative CI checker for complete C# syntax coverage.
.PHONY: docs-preflight docs-preflight-tests
docs-preflight:
	$(CHECK_HOST) -Command preflight

docs-preflight-tests:
	$(PYTHON) -m unittest discover -s tests/documentation -p 'test_docs_portable.py' -v

.PHONY: docs-compare
docs-compare:
	$(CHECK_HOST) -Command compare
