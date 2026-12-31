# Stack: .NET

The toolchain and the exact commands of this repository. Every squad member, skill and instruction file
refers to the entries below by their *italic name*. Seeded from the Squad-Spec-Repository-Template `dotnet`
profile and owned by this repository: keep it true when the build changes.

## Toolchain

- .NET SDK of `global.json` (seeded as the newest SDK of the major, `11.0.100`; `rollForward` `latestFeature`: the
  newest installed feature band of that major, never the next major), target framework `net11.0` (set once in
  `Directory.Build.props`), solution `DockerUpdateGuard.slnx`. Several majors may be installed side by side (a machine, CI); the repository is built for
  one: every project's target framework, `global.json` and every .NET image (the defaults of the `BASE_SDK` and
  `BASE_RUNTIME` build arguments of `src/DockerUpdateGuard/Dockerfile`) name the same major, which `dotnet_major.py`
  checks in the *Analyzer gate*, and a new project gets it from the SDK `global.json` selects. Dependabot keeps the
  SDK and the packages current within that major; its `docker-compose` entry also raises the images of the example
  compose files under `docs/`, except `aquasec/trivy` (it moves with `TRIVY_IMAGE`) and PostgreSQL majors (each needs
  a data migration). The Dockerfile names every image through a build argument (`FROM
  ${BASE_SDK}`), which Dependabot does not read, so it has no `docker` entry: the floating `11.0-alpine` tags of the
  two .NET images resolve to the newest image of that major whenever the image is built, and the digest of the
  `TRIVY_IMAGE` default is refreshed by hand; the move to the next one (target frameworks, `global.json`, the Microsoft.Extensions, ASP.NET Core and EF
  Core packages, the image tags) is one change of its own.
- Formatter: `reihitsu-format`, restored from the tool manifest `.config/dotnet-tools.json` (`dotnet tool restore`,
  pinned there next to `dotnet-sonarscanner` so Dependabot raises them with the analyzer), at the same version as the
  **Reihitsu.Analyzer** pinned in `Directory.Packages.props`; otherwise the formatter can revert
  code the analyzer considers correct.
- **Reihitsu stays below 1.8.0** (`Reihitsu.Analyzer` and `reihitsu.cli`): 1.8.0 needs Roslyn 5.13 and fails the
  build with `CS9057` under an SDK with Roslyn 5.12. No change raises either until the SDK of `global.json` ships
  Roslyn 5.13; then remove this line and the two `ignore` entries of `.github/dependabot.yml`.
- Analyzers: **SonarAnalyzer.CSharp** in every project via `Directory.Build.props` (the Sonar C# rules locally,
  so SonarQube issues surface before the push), **Reihitsu.Analyzer** likewise via `Directory.Build.props`, both
  configured by the rule blocks of `.editorconfig` (*Analyzer gate*), with warnings treated as errors; the MSTest
  analyzers come with the MSTest package, which `Directory.Build.props` gives every test project.
- One build structure in every .NET repository of the template: `Directory.Build.props` sets the target framework
  and `Nullable`, `ImplicitUsings`, `GenerateDocumentationFile`, `TreatWarningsAsErrors`, `EnforceCodeStyleInBuild`
  and `AnalysisLevel` `latest-recommended` for every project, and no project file sets one again or gives a package a
  version; every project whose name ends in `.Tests` gets `Microsoft.NET.Test.Sdk`, MSTest and `coverlet.collector`
  there. There is no rule set, no rule in `NoWarn` and no assembly-wide `SuppressMessage`, and C# files are checked
  out with CRLF. `dotnet_config.py` checks all of it in the *Analyzer gate*, also with `--lint-only`; the values of
  the target framework, the SDK and the packages are the project's. The project's own settings stay:
  `Deterministic` `false` for every project in `Directory.Build.props` (the wildcard `AssemblyVersion` of
  `SharedAssemblyInfo.cs`, which every project links with `GenerateAssemblyInfo` `False`).
- The SessionStart hook `.claude/hooks/session-start.sh` restores the formatter, sets `DOTNET_ROOT` and
  restores the solution in remote sessions.

## Layout

- Production code: `src/` — `DockerUpdateGuard` (host, composition root, UI, scan engine),
  `DockerUpdateGuard.Data` (EF Core / PostgreSQL), `DockerUpdateGuard.Telemetry` (OpenTelemetry);
  `src/GlobalSuppressions.cs` holds the centralized member- and type-scoped suppressions (each with a `Target`),
  linked into the host project, the one their targets are in.
- Tests: `src/Tests/DockerUpdateGuard.Tests/` (host/application layer) and
  `src/Tests/DockerUpdateGuard.Data.Tests/` (data layer), one test class per type under test in
  `{TypeUnderTest}Tests.cs` (or `{TypeUnderTest}{Concern}Tests.cs`, such as `…RenderTests` /
  `…PersistentStateTests`, when split, `docs/UNIT_TESTS.md`).
  Every test project has a `MSTestSettings.cs` with `[assembly: DoNotParallelize]` (MSTEST0001), and a new test
  project adds the same file.

## Commands

| Name | Command |
| ---- | ------- |
| *Restore* | `dotnet restore DockerUpdateGuard.slnx && dotnet tool restore` |
| *Format* (in the squad: by the member that changed the files, `.squad/team.md`) | `dotnet tool run reihitsu-format --force ./` |
| *Format check* | `dotnet tool run reihitsu-format --check ./` |
| *Build* | `dotnet build DockerUpdateGuard.slnx -c Release --no-restore` |
| *Test* | `dotnet test DockerUpdateGuard.slnx -c Release --no-build` |
| *Single test* | `dotnet test src/Tests/DockerUpdateGuard.Tests/DockerUpdateGuard.Tests.csproj --filter "FullyQualifiedName~ClassName.MethodName"` |
| *Test (project)* | `dotnet test src/Tests/<Project>.Tests -c Release --no-build` (the test project of the changed code; a `patch` that changes only test code, `.squad/routing.md` *Gates of a patch* — it writes no coverage report, so a `patch` that changes production code runs *Test with coverage* instead) |
| *Test with coverage* | `rm -rf TestResults && dotnet test DockerUpdateGuard.slnx -c Release --no-build --collect:"XPlat Code Coverage" --results-directory ./TestResults` (clears earlier runs: the coverage gate merges every report it finds) |
| *Coverage gate* | `python3 .squad/tools/coverage-check.py` |
| *Analyzer gate* | `python3 .squad/tools/analyzer-check.py` |
| *Sonar gate* | `python3 .squad/tools/sonar-check.py pr <number>` (step 11, on the draft pull request once its CI has finished; see *Sonar gate* below) |
| *Image build check* | `docker build -f src/DockerUpdateGuard/Dockerfile .` where Docker runs; otherwise the restore-order reproduction under *Image build check* below (`.squad/routing.md`, *Criteria verified only in CI*) |

## Analyzer gate

`analyzer-check.py` runs a full, non-incremental Release build with a SARIF error log per project and
reports every non-suppressed Roslyn diagnostic — `RH####`, `S####`, `MSTEST####`, `CA####`, at **any
severity**, including info-level ones that never appear as build warnings but that SonarQube Cloud
imports — located in a file changed since the merge base with `origin/main`, and every diagnostic without a
location (an assembly-level rule such as MSTEST0001) of a project with such a changed file. Its solution comes from
`.squad/tools/squad_settings.py`. In addition the build must show **zero `RH####` warnings and errors**
anywhere. Do not grep console build output instead: an incremental build prints no warnings at all.

Easy to get wrong by hand: `#region` blocks on every type, XML documentation on every member, no
underscores in member names, a region for an interface implementation named after the interface.

The C# rules and their severities are the template's, the same in every .NET repository: `python3
.squad/tools/dotnet-rules.py` writes its baseline (`.squad/dotnet-rules.editorconfig`, the stricter setting of the
repositories winning) into the `squad:dotnet-rules` blocks of `.editorconfig` (`--check` reports them out of date).
No section of every C# file sets a rule or a code-style option outside the blocks; the project's own sections of paths
(here `[**/Migrations/*.cs]`, which marks the EF Core migrations as generated code and switches S1192 off for them)
come after them. A rule the code does not meet yet goes into `DOTNET_RULES_PENDING` in `squad_settings.py` with the
issue that brings the code up to it: it is written as `suggestion`, which the *Analyzer gate* still reports in a
changed file, and the entry goes once the issue is done; that holds for a rule the baseline does not set too (one on
only through `AnalysisLevel`, CA1848). The blocks do not reach the code the Razor compiler generates from a `.razor`
file's markup, nor a diagnostic without a location (MSTEST0001): the template-managed global analyzer config
`.squad/dotnet-rules.globalconfig` switches the baseline's off rules (S1125) off there too and sets the severity of the
rules reported without a location. A pending entry for one of those is written by `dotnet-rules.py` into
`.squad/dotnet-rules-pending.globalconfig`, whose higher `global_level` wins over the managed file;
`Directory.Build.props` names both in `GlobalAnalyzerConfigFiles`.

SonarAnalyzer.CSharp runs only the rules of *Sonar way core* by default. The rules the project's SonarQube Cloud C#
profile adds (*Sonar way comprehensive*: S3776, S1192, S107, …), and the core rules it switches off, are set in the
`squad:sonar-rules` block of `.editorconfig`, which `python3 .squad/tools/sonar-rules.py` writes from the two
profiles at `error` (`--check` reports a block out of date; a pending rule at `suggestion`), except the rules the
dotnet-rules baseline already sets, which keep the baseline's severity: the
*Analyzer gate* reports them in a changed file, so no rule of the profile is "one no local analyzer reports". A Sonar
rule the projects keep off is switched off in the baseline, since the built-in profile cannot be changed (S1125). SonarQube Cloud's non-Roslyn checks (hotspots,
taint analysis, duplication) have no local equivalent: the *Sonar gate* below reports their issues and hotspots and
the quality gate, duplication included, on the draft pull request.

One rule of the block that bit (`csharpsquid:S2589`, "condition always evaluates to True"): a nullable local that is assigned a
value already checked as non-null and then tested `is not null` in a loop condition (`while (requestUri is not null)`).
Declare the local non-nullable after the null check and, when the loop is left through `break` or `return`, loop with
`while (true)`.

Own browser scripts (`wwwroot/js/*.js`, no Node build) have no local analyzer; the repository has none today.
SonarQube Cloud's JavaScript rules would report on one first in the *Sonar gate* below, so a new one is written to those
rules from the start. The one that bit (`javascript:S2486`): a `catch` block that ignores the exception holds
exactly one whole-line comment and nothing else — a comment before a `return` inside the block is still flagged.

Own stylesheets (`wwwroot/*.css`) have no local analyzer either. SonarQube Cloud's `css:S4666` (duplicate selector: a selector already declared in the same file gets a second block) is first reported by the *Sonar gate* below; avoid it by merging the declarations into the first block of that selector and keeping the later value where two blocks set the same property, after checking that no rule of equal specificity between the two blocks sets the moved property on the same elements (moving it earlier would let that rule win).

Changed shell scripts (`*.sh`), GitHub workflows (`.github/workflows/*.yml`) and Dockerfiles are checked with
`shellcheck`, `actionlint` and `hadolint`; the SessionStart hook installs the three as pinned, checksum-verified
binaries (`.claude/hooks/install-linters.sh`), and the gate reports NOT RUN for one that is missing (a refused
download, for example). The gate itself checks two SonarQube Cloud shell rules shellcheck does not report:
`shelldre:S7679` (a positional parameter `$1`…`$9` used as a word of its own inside a function — assign it to a
local variable first) and `shelldre:S7688` (`[ … ]` instead of `[[ … ]]`). Other `shelldre:*` findings are first
reported by the *Sonar gate* below.

A changed Dockerfile is linted as a whole, not only on its changed lines. `src/DockerUpdateGuard/Dockerfile` carries
the one deliberate exception: `RUN apk add --no-cache ca-certificates` is unpinned on purpose (an Alpine package
version follows the base image's repository and a pin breaks the build when it moves on), so it has a
`# hadolint ignore=DL3018` line above it, with the reason. Keep that line when the Dockerfile changes; any other
hadolint finding is fixed, not ignored.

*Sonar gate* reads the CI code analysis of the draft pull request (squad step 11, *Draft until green* in
`.squad/orchestration.md`): `sonar-check.py pr <number>` checks that the analysis belongs to the pushed head and
fails on a failed quality gate, on every open issue and on every security hotspot to review. The work branch is
not scanned before the pull request: SonarQube Cloud does not let every organization read the data of non-main
branches through its API. A private project needs a SonarQube credential: a network secret of the cloud
environment for `sonarcloud.io` and `*.sonarcloud.io` (the agent proxy attaches the token to those requests, so no
session or member sees it), or else `SONAR_TOKEN` in the environment, which every process of the session can
read. A finding of a rule no local analyzer reports is noted in this section, in the same change, instead of a
squad lesson.

## Image build check

Behind a session proxy each network step needs its CA (`.squad/orchestration.md`, *An artifact the Product Manager
cannot build*): `RUN --mount=type=secret,id=ca,required=true SSL_CERT_FILE=/run/secrets/ca dotnet restore …`, and the same
prefix on `RUN dotnet publish …`, which restores again.

`src/DockerUpdateGuard/Dockerfile` copies `Directory.Packages.props`, `Directory.Build.props` and the three
production project files first, restores `src/DockerUpdateGuard/DockerUpdateGuard.csproj`, then copies the
sources (filtered by `.dockerignore`) and publishes. The .NET SDK decides at restore time what the publish output
holds (content items, static web assets, the `_framework/` scripts of a Blazor app), so a publish from the full
working tree can contain files the image never gets (Vandox#24: `_framework/blazor.web.js` was in the local
publish and missing from the image). The publish here restores again, which narrows that gap, but a change to the
copy or restore lines can widen it. Where Docker runs, build the image. Where it does not (the sandbox),
reproduce the Dockerfile's order in a scratch directory; every change to a `.csproj`, `Directory.*.props`, a
`.razor` or other content item, a static web asset or the Dockerfile runs it before the review. The image build
needs both global configs of `.squad/` that `Directory.Build.props` names (`.squad/dotnet-rules.globalconfig` and
`.squad/dotnet-rules-pending.globalconfig`): the Dockerfile's `COPY . .` brings them into the build stage (a
Dockerfile that copies files by name copies them by name), and `.dockerignore` does not leave out `.squad/` (or lets
both in with `!.squad/dotnet-rules.globalconfig` and `!.squad/dotnet-rules-pending.globalconfig`);
`dotnet_config.py` checks both:

```bash
scratch="$(mktemp -d)"
cp --parents Directory.Packages.props Directory.Build.props \
  src/DockerUpdateGuard/DockerUpdateGuard.csproj \
  src/DockerUpdateGuard.Data/DockerUpdateGuard.Data.csproj \
  src/DockerUpdateGuard.Telemetry/DockerUpdateGuard.Telemetry.csproj "$scratch"
(cd "$scratch" && dotnet restore src/DockerUpdateGuard/DockerUpdateGuard.csproj)
git ls-files -z | xargs -0 -I{} cp --parents {} "$scratch"
(cd "$scratch" && dotnet publish src/DockerUpdateGuard/DockerUpdateGuard.csproj -c Release -o ./publish)
ls "$scratch"/publish/wwwroot/_framework/blazor.web.js
```

In a repository checked out with CRLF line endings, a copy of the block taken from this file runs only with the
carriage returns removed (`sed 's/\r$//'`); without them bash reports `$'\r': command not found`. Keep the first copy
equal to the `COPY` lines before `RUN dotnet restore` in the Dockerfile, and the publish
equal to its `RUN dotnet publish` (add `--no-restore` here if the Dockerfile gets it). A publish that fails, or
an output that is missing, is the defect the CI release build would report after the PR is open.

## Coverage exclusions

Two places compute coverage and must agree (`.squad/routing.md`, *Code a unit test cannot cover*): the
*Coverage gate* reads `COVERAGE_PATHSPECS` and `COVERAGE_EXCLUDES` in `.squad/tools/squad_settings.py`
(`src/*.cs` and `src/*.razor`, minus the tests and the generated EF Core migrations), and SonarQube Cloud reads
`sonar.coverage.exclusions`, passed as `/d:sonar.coverage.exclusions=…` in the *Begin SonarQube analysis*
step of `.github/workflows/ci.yml` (today `.squad/**`, `.claude/**` and
`src/DockerUpdateGuard.Data/Migrations/**`). A file no unit test can cover (`wwwroot/js/**`, a generated file) is
added to both with a decision record — never to `sonar.exclusions`, which would drop it from the analysis too.
`sonar.exclusions` holds only `docs/**` (concept mockups, screenshot scripts and the deployment examples
`docker-compose.*.yml` and `.env.example`, no product code), set in the same step of `ci.yml`.

## Writing code

- File-scoped namespaces; one top-level type per file; `using` outside the namespace (System first).
- Wrap every type's members in `#region` blocks **as you write the code**, grouped by member kind
  (`Constants`, `Fields`, `Constructors`, `Properties`, `Events`, `Methods`, …); a region that groups an
  interface implementation is named after the interface (e.g. `#region IParser`) and its description
  does not end with the word "implementation".
- XML documentation on all members (English, no `<remarks>`).
- Nullable reference types, `var`, language keywords over BCL types, LINQ method syntax only,
  `== false` instead of `!`, `is null` / `is not null`, no primary constructors, constructor injection
  with `_camelCase` readonly fields, `.ConfigureAwait(false)` in library/service code.
- Guards an analyzer asks for (e.g. `if (_logger.IsEnabled(...))` for CA1873) are written by the Dev,
  not added later by the Code Officer.
- Names and signatures the analyzers refuse, checked by the Lead before they go into the plan's *Signatures*: an
  enum whose name ends in `Flags` or `Enum` (S2344), a nested type of any
  visibility (RH2101 class, RH2104 struct, RH2105 interface, RH2106 record, RH2107 enum, RH2108 delegate), more than
  seven parameters on a method or constructor outside the tests, a `[LoggerMessage]` method included (S107), and a parameter or
  member named after a keyword of another .NET language on a public or interface member (`from`, `to`, `step`:
  CA1716).

## Logger arguments

CodeQL's *Clear text storage of sensitive information* (`cs/cleartext-storage-of-sensitive-information`) judges
a value by its **name**: a variable, field, constant, property or parameter whose lower-case name contains
`password`, `passwd`, `trusted`, `account…id`, `accnt…id`, `account…key`, `accnt…key`, `license…key`,
`licence…key` or `voucher…code` counts as sensitive (`csharp/ql/lib/semmle/code/csharp/security/SensitiveActions.qll`
in `github/codeql`). For names there is no exemption: `PasswordHash` and a constant `EnvWebPasswordHash` that
holds only the name of an environment variable count too (the `hashed`/`encrypted`/`crypt` exemption applies
to string values, not to names). Such a name passed to a log call fails the PR in CI (`.github/workflows/codeql.yml`),
and no local gate reports it. The remedy is a neutral name for the value (a constant `WebLoginHashVariable` for
the variable name, for example) whose text a test pins, never a suppression.

## Writing tests

**Scripts only CI can run.** A script that needs systemd, root or a service the session lacks (an
end-to-end install check, for example) has a local smoke substitute, which the Tester runs before handing back:
`bash -n` and `shellcheck` on the script, and a mode of the script (or a test) that runs the documented lines
against a scratch directory with stub commands, without systemd. The plan lists the rows that can only run in
CI (`.squad/routing.md`, *Operator environments and documented procedures*).

See `docs/UNIT_TESTS.md` — MSTest with **NSubstitute** for collaborators that cross an infrastructure boundary,
EF Core InMemory / SQLite for data tests. The rules the MSTest and Sonar analyzers enforce and the Code Officer cannot fix
without handing back: pass `TestContext.CancellationToken` to every call that accepts a token
(MSTEST0049 / S8949), and use the specific `Assert` member instead of `Assert.IsTrue(...)` or
`StringAssert` (MSTEST0037 / MSTEST0046).

**Dialog tests.** A bUnit test of a component that asks through a dialog constrains neither how the click handler awaits
its action nor when the component renders:

- Start the click without awaiting it (`var click = ObservedImageActionAssert.ClickAsync(…);`), answer the dialog, then
  await `click` with a time bound. bUnit's `ClickAsync` ends only when the handler is done, so a click awaited before the
  answer hangs as soon as the handler awaits the dialog; one never awaited hides the handler's exception.
- Wait for the outcome on a signal the component's callbacks complete (a `TaskCompletionSource`, as in
  `ObservedImageStateControlTests`), not with `WaitForAssertionAsync` on the component: that checks again only when the
  component renders, so it can force a `StateHasChanged` only the test needs. Wait on the markup only where the markup is
  the asserted behavior. A cancelled dialog raises no callback: wait until the dialog provider shows no dialog.

Existing tests that await the click first move to this form when they are changed.

## Skeleton

New members with their full signature, XML docs and `#region` blocks, bodies
`throw new InvalidOperationException("Skeleton: not implemented");` (never `NotImplementedException`, which
RH2003 rejects as an error in Release), so the solution builds and the tests compile and fail.
Constructors store their arguments and never throw: a test harness builds these types, so only member bodies
fail.
The `Skeleton` body above is the default. A zero-value stub is allowed only where it would break a test that
exists and passes today: the new tests must still fail on the stub, and the Dev reports it as a deviation.
A skeleton raises diagnostics by construction, which the zero-diagnostic rule does not count against it: S1144
(unused private member), S1172 (unused parameter), S4487 (a private field assigned but not read yet), S2325 (a member
that does not use instance data yet), CA1822 (a member that could be static yet, such as a zero-value stub property),
CS0067 and S3264 (an event never raised yet), CS0649 (a field never assigned yet), S3453 (a class with a private
constructor whose factory is still a skeleton, reported on the class declaration line) and RH2003 (`NotImplementedException`,
which the body above avoids). Wrap exactly the members that raise one in
`#pragma warning disable <the ids the build reports>` / `#pragma warning restore <the same ids>` with the comment
`// Skeleton: removed with the implementation` — no other id; the Dev lists each pragma in its report and removes it in
mode `implement`, and the Reviewer blocks one that is still there.
A member that must not throw (`Dispose`, a finalizer: CA1065 rejects the throw) has an empty body as its skeleton; the Dev
reports it as a deviation and the new tests for it must still fail on the empty body. A UI event handler of code-behind
(WPF, Windows Forms) is left out of the skeleton, and so is the markup attribute that names it (a XAML `Click="…"`
without its handler fails the build with CS1061); both are added in mode `implement`: an empty handler raises a
diagnostic of its own and a throwing one crashes the application on the first click.

## Dependencies

NuGet packages through **Central Package Management**: the version goes into `Directory.Packages.props`,
never into a `.csproj`. SonarAnalyzer.CSharp is referenced for every project in `Directory.Build.props`.

## Concurrency

Builds and test runs share `bin/` and `obj/`; two at once break each other. `analyzer-check.py` serializes
itself with a lock (`obj/analyzer-check.lock`), plain builds do not.

## Known pitfalls

- `reihitsu-format` fails with ".NET location: Not found" when `DOTNET_ROOT` is unset — the SessionStart
  hook sets it; otherwise prefix the command with
  `DOTNET_ROOT="$(dirname "$(readlink -f "$(command -v dotnet)")")"`.
- `reihitsu-format` asks for confirmation for more than 25 files; `--force` skips the prompt, which a
  non-interactive session cannot answer.
- `reihitsu-format` rewrites a `\u` escape in a C# string literal into the character it names, so a literal
  U+2028 then breaks the compilation and a test about an escape tests the wrong input — also each half of a
  surrogate pair (`\uD83D\uDE00` becomes the emoji). After *Format*, check
  the escapes of the changed files on disk (`grep -n '\\u' <file>`, *Escapes in files* in `.squad/team.md`);
  where the formatter keeps rewriting one, build the character at run time (`char.ConvertFromUtf32(0x2028)`)
  instead of writing it as an escape in a literal; a test that needs the escape text itself (a JSON input, say)
  keeps it in a raw string literal (`"""…"""`), whose `\u` the compiler and the formatter leave alone.
