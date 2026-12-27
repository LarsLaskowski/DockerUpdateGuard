# How to create Unit Tests for DockerUpdateGuard

## Overview

This document describes how unit tests are written in this repository. It is
binding for both human contributors and AI agents: new tests must follow the
conventions below, and existing tests are the reference implementation — when
in doubt, look at a neighboring test file in the same project before inventing
a new pattern.

## Unit tests vs. other test types

1. **Unit tests**

   A unit test exercises an individual component or method in isolation. Unit
   tests should only test code within the developer's control; they do not
   exercise infrastructure concerns such as real databases, file systems, or
   network resources.

2. **Integration tests**

   An integration test exercises two or more components working together and
   often does include infrastructure concerns. The `DockerUpdateGuard.Data.Tests`
   project sits closer to this category: it runs real EF Core migrations and
   queries against a SQLite database rather than mocking the data layer.

3. **Load tests**

   DockerUpdateGuard does not currently have load tests.

## Why unit test?

- **Fast feedback.** Unit tests run in milliseconds and don't require manual
  steps through the UI.
- **Protection against regression.** The full suite can be rerun after every
  change to confirm existing behavior still holds.
- **Executable documentation.** A well-named test tells the reader what a
  method does for a given input without needing to read its implementation.
- **Less coupled code.** Code that is hard to unit test is usually a sign of
  tight coupling; writing the test first tends to produce better-decoupled
  designs.

## Test stack

| Concern | Tooling |
| --- | --- |
| Test framework | MSTest (`[TestClass]`, `[TestMethod]`, `[DataRow]`) |
| Mocking | NSubstitute (`Substitute.For<T>()`, `Arg.Any<T>()`) |
| Blazor component rendering | bUnit, wired up for MudBlazor via `Helper.BlazorTestContextFactory.Create()` |
| EF Core (host/app layer, `DockerUpdateGuard.Tests`) | `Microsoft.EntityFrameworkCore.InMemory` |
| EF Core (data layer, `DockerUpdateGuard.Data.Tests`) | SQLite in-memory via `Data.SqliteTestDatabase` |
| Code coverage | `coverlet.collector`, collected via `dotnet test --collect:"XPlat Code Coverage"` |

Do not introduce xUnit, NUnit, FluentAssertions, or Moq — the project standardizes on
MSTest, NSubstitute, and MSTest's own `Assert`/`CollectionAssert` APIs.

## Test doubles

The hand-written fakes and stubs the tests reuse (no mocking library unless *Test stack* says otherwise), one line
each: the double, where it lives and what it stands in for; how it behaves is read in its code.

MSTest with **NSubstitute** (`Substitute.For<T>()`) for collaborators that cross an infrastructure boundary
(HTTP, process, clock); real objects otherwise. Data tests use EF Core InMemory (host tests) or SQLite
(`DockerUpdateGuard.Data.Tests`). Details and helpers are in the sections below. `Helper/` and
`Data/` are under `src/Tests/DockerUpdateGuard.Tests/`.

- `StubHttpMessageHandler` (`Helper/`) — the Docker Hub web API, token service and registry
- `SequenceHttpMessageHandler` (`Helper/`) — an HTTP endpoint answering a fixed sequence (Docker Engine, OCI registries, Portainer, Docker Scout)
- `DelegateHttpMessageHandler` (`Helper/`) — an HTTP endpoint whose answer a test builds per request
- `StaticHttpMessageHandler`, `StaticHttpJsonMessageHandler` (`Helper/`) — the nginx and .NET release feeds
- `RetryProbeHttpMessageHandler` (`Helper/`) — an endpoint replaying transient failures for the retry handler
- `TimeoutHttpMessageHandler` (`Helper/`) — an endpoint that never answers
- `ConcurrencyTrackingHttpMessageHandler` (`Helper/`) — an endpoint that records concurrent requests
- `ConcurrencyTrackingVulnerabilityProvider` (`Helper/`) — a vulnerability provider that records concurrent scans
- `ProcessRunnerSubstitute` (`Helper/`) — a substituted process runner whose answer a test builds per call
- `TrivyCacheDirectoryScope` (`Helper/`) — Trivy's cache directory: a temporary directory named by `TRIVY_CACHE_DIR` for the scope
- `TemporaryDirectoryScope` (`Helper/`) — the temporary directory: one of its own named by `TMPDIR` for the scope
- `CountingHttpContent`, `ByteCountingHttpContent`, `CountingReadStream` (`Helper/`) — request and response bodies
- `TestImageCatalogRepository` (`Helper/`) — the image catalog repository, without persistence
- `TestScheduledBackgroundService`, `TestScanCleanupBackgroundService`, `TestOwnImageBaseRefreshBackgroundService` (`Helper/`) — the background job base, the cleanup job and the observed-image refresh
- `ClientCertificateTestData` (`Helper/`) — client certificate files, generated per test
- `TestLogger<T>` with `TestLogEntry` and `NullScope` (`Data/`) — the logger
- `TestOptionsMonitor<T>` with `ListenerRegistration` (`Data/`) — the options monitor of a reloadable configuration; `Reload` replaces `CurrentValue` and calls the `OnChange` listeners
- `TestDevelopmentConfiguration` (`Data/`) — the development configuration files
- `SaveChangesFailingDbContext` (`Data/`) — a database whose save fails
- `SetRecordingDbContext` (`Data/`) — a database that records which entity sets the code asks for
- `GatedSaveChangesDbContext` (`Data/`, created by `SqliteTestDatabase.CreateGatedSaveChangesDbContext`) — a database whose first save of an added vulnerability finding signals `SaveEntered` and waits for `ReleaseSave` before touching the database; `HoldCompletionSave` additionally holds the next save that completes a scan run (`CompletionSaveEntered`, `ReleaseCompletionSave`), so a test keeps the shared connection to one flow at a time
- `InMemoryServer` (`Helper/`, started by `RequestPipelineHarness`) — the web server, without a socket: a test sends a request with a chosen sender address through the complete pipeline
- `FocusRecordingJSRuntime` (`Helper/`) — the JS runtime of a bUnit context: forwards every call and records the framework's focus requests with the element reference id and the markup at that moment
- `ScanLockObserver` (`Helper/`) — a scan lock registry observer: `WaitUntilWaitingAsync` yields until a second reference of a key exists or the run's task has completed
- `SortableTimestampDbContext` (`Data/`, created by `SqliteTestDatabase.CreateSortableTimestampDbContext`) — SQLite that can order by timestamps, as PostgreSQL does
- `SqliteTestDatabase` (`Data/` of both test projects) — the PostgreSQL database, as SQLite; all its contexts share one open connection, which two flows may not use at once
- `ThrowingExecutionStrategy` (`Helper/`) — the EF Core execution strategy, which fails every operation after the first ones with a given exception
- `CommandTimeoutRecordingInterceptor` (`Helper/`) — the EF Core command pipeline, which records each executed command's timeout and fails every command with its own exception
- `ContainerActionRunWriteFailingInterceptor` (`Helper/`) — the database's save of a container action run, which fails for the given statuses in every context and scope
- `LocalTimeZoneScope` (`Helper/`) — the host's local time zone, switched for the scope through `TZ` (Linux only: tests using it carry `[OSCondition(OperatingSystems.Linux)]`); it throws where the switch does not take
- `TagSelectionCommandInterceptor` (`Helper/`) — the database commands on tag pins: counts the reads and, once armed, deletes the row just before its update
- `TagSelectionWriteFailingInterceptor` (`Helper/`) — the database save of a tag pin, which fails once when armed
- `SignInHarness`, `SignInBrowser` (`Helper/`) — the complete application with sign-in; its browser
- `OpenIdProviderStub` (`Helper/`) — the OpenID Connect provider
- `AdvanceableTimeProvider` (`Helper/`) — the clock; `Advance` fires due timers
- `SignInSessionFailingInterceptor` (`Helper/`) — database commands on sessions, failing or hanging
- `OpenPageHarness`, `OpenPage` (`Helper/`) — the circuits of open pages
- `EndingPageHarness` (`Helper/`) — a page ending during its scan
- `InMemoryComponentStateStore`, `StubAntiforgeryStateProvider` (`Helper/`) — persisted component state; anti-forgery token
- `RecordingLoggerProvider`, `SpanRecorder` (`Helper/`) — log and trace exporters
- `InMemoryXmlRepository` (`Helper/`) — the data protection key store
- `RecordingResponseFeature` (`Helper/`) — the response start

## Where tests live

- Tests live under `src\Tests`, never in a top-level `tests` folder.
- `src\Tests\DockerUpdateGuard.Tests` tests the main host/application layer
  (services, background jobs, Blazor components, EF Core InMemory).
- `src\Tests\DockerUpdateGuard.Data.Tests` tests the data layer (repositories,
  query services, migrations) against SQLite.
- Shared test doubles and fakes live in a project-local `Helper` folder (for
  example `DockerUpdateGuard.Tests\Helper`), reusable EF Core test fixtures in
  a `Data` folder (for example `Data.SqliteTestDatabase`).
- One test file per type under test. Name the file `{TypeUnderTest}Tests.cs`.
  When a single type has distinct concerns worth separating (for example
  rendering vs. persisted state of a Blazor page, or the failure handling of
  a scan), split into `{TypeUnderTest}{Concern}Tests.cs` (for example
  `{TypeUnderTest}RenderTests.cs` and `{TypeUnderTest}PersistentStateTests.cs`)
  rather than growing one file indefinitely. Each split class declares the
  helpers its tests use, and its own `TestContext` property when its tests read
  one.

## Naming your tests

Test method names are a single PascalCase identifier with no underscores,
built from three parts, concatenated directly:

- The name of the **type or method** being tested.
- The **scenario** under which it's being tested.
- The **expected behavior** when the scenario is invoked.

Async test methods keep the `Async` suffix as the final word.

**Why?** The name alone must explain the test's intent when it shows up in a
failing test list, without opening the file.

**Examples from this codebase:**

```csharp
public void ImageReferenceParserParseWrappedMicrosoftRegistryReferenceNormalizesRegistry()
public void UpdateDetectionServiceDigestChangeReturnsCurrentTagUpdate()
public async Task MyImagesRenderPanelTitleIsUserNameOrFallback()
public async Task VulnerabilityEnrichmentServiceRefreshAsyncProviderExceptionMarksRunFailedAsync()
```

Test class names follow `{TypeUnderTest}Tests` (or `{TypeUnderTest}{Concern}Tests`
when split, for example `{TypeUnderTest}RenderTests` or
`{TypeUnderTest}PersistentStateTests`, as described under the test project
layout above).

## Criterion ids

A test written for an acceptance criterion of a squad plan or spec carries the criterion's id as a test category,
`[TestCategory("AC3")]` on the test method, so that `.squad/tools/plan-check.py --matrix` finds it by id after a
rename or a split; a test that asserts several criteria carries each id. The method name follows
[Naming your tests](#naming-your-tests) unchanged.

## Arranging your tests

Follow Arrange, Act, Assert without labeling the sections with comments — a
blank line before the act and before the assert block is enough to separate
them, consistent with the blank-line rules in
`.github/instructions/csharp.instructions.md`.

```csharp
[TestMethod]
public void ImageReferenceParserParseWrappedMicrosoftRegistryReferenceNormalizesRegistry()
{
    var parser = new ImageReferenceParser();

    var imageReference = parser.Parse("docker.io/mcr.microsoft.com/mssql/server:2019-CU32-GDR7-ubuntu-20.04");

    Assert.AreEqual("mcr.microsoft.com",
                    imageReference.Registry,
                    "Wrapped Microsoft registry references must be normalized back to mcr.microsoft.com");
}
```

## Always include an assertion message

Every `Assert.*` call must include a message explaining what the assertion
guarantees — not what it checks mechanically, but why it matters. This is a
binding project rule (see `AGENTS.md`), not a suggestion:

```csharp
Assert.AreEqual(UpdateEvaluationStatus.UpdateAvailable,
                evaluation.Status,
                "A changed digest on the current tag must be treated as an available update");
```

Prefer MSTest's own `Assert` and `CollectionAssert` members
(`Assert.AreEqual`, `Assert.HasCount`, `Assert.AreSequenceEqual`,
`Assert.Contains`, `Assert.IsTrue`, ...) directly instead of FluentAssertions.

## Write minimally passing tests

Use the simplest input that exercises the behavior under test. Minimal tests
stay resilient to unrelated changes elsewhere in the type and keep the focus
on behavior rather than implementation details.

## Avoid logic in tests

Do not add `if`, `for`, `while`, or `switch` statements inside a test body.
When multiple inputs must be checked against the same behavior, use MSTest's
`[DataRow]` on a single parameterized `[TestMethod]` instead of writing
conditional logic:

```csharp
[TestMethod]
[DataRow(nameof(ScanRunStatus.Succeeded), StatusTone.Success)]
[DataRow(nameof(ScanRunStatus.Failed), StatusTone.Danger)]
[DataRow(nameof(ScanRunStatus.Running), StatusTone.Info)]
public void StatusToneFormatterGetStatusToneKnownStatusReturnsExpectedTone(string status, StatusTone expectedTone)
{
    var tone = StatusToneFormatter.GetStatusTone(status);

    Assert.AreEqual(expectedTone,
                    tone,
                    $"Scan status '{status}' must map to {expectedTone}");
}
```

## Prefer helper methods over constructor setup

MSTest constructs a fresh test class instance per test, so shared state is
already isolated. Even so, do not build shared fixtures in the constructor.
Use a private (or private static) helper method instead, following the
`#region Static methods` / `#region Methods` ordering from
`.github/instructions/csharp.instructions.md`:

```csharp
#region Static methods

/// <summary>
/// Create an update detection service with the default scanning options
/// </summary>
/// <returns>Update detection service</returns>
private static UpdateDetectionService CreateService()
{
    return CreateService(new ScanningOptions());
}

#endregion // Static methods
```

**Why?** All setup relevant to a test stays visible from the call site, and
there is no risk of over-setting-up state that later tests then depend on.

## Avoid multiple acts

Include a single logical action per test. When a scenario needs multiple
related outcomes checked, that's still one act followed by multiple
assertions — not multiple acts. Add a separate `[TestMethod]`, or a
`[DataRow]`-parameterized test, for each distinct scenario instead of
branching within one test.

## Mocking with NSubstitute

Use `Substitute.For<TInterface>()` for collaborators and `Arg.Any<T>()` /
`Arg.Is<T>()` to configure return values:

```csharp
var vulnerabilityProvider = Substitute.For<IVulnerabilityProvider>();

vulnerabilityProvider.GetVulnerabilitiesAsync(Arg.Any<ImageReference>(), Arg.Any<CancellationToken>())
                     .Returns(Task.FromException<ExternalOperationResult<IReadOnlyList<VulnerabilityAdvisoryData>>>(new InvalidOperationException("provider boom")));
```

Only mock the collaborators you don't own or that touch infrastructure
(HTTP clients, external providers). Prefer exercising real, in-process
collaborators (parsers, calculators, EF Core against InMemory/SQLite) over
mocking them, so the test also verifies the wiring between them.

## Testing EF Core-backed code

- In `DockerUpdateGuard.Tests`, use `Microsoft.EntityFrameworkCore.InMemory`
  for tests that need a `DbContext` but are not verifying SQL-specific or
  migration behavior.
- In `DockerUpdateGuard.Data.Tests`, use the `Data.SqliteTestDatabase` helper,
  which opens a `:memory:` SQLite connection and calls
  `Database.EnsureCreated()`, so repository and query-service tests run
  against real EF Core query translation:

```csharp
using (var database = new SqliteTestDatabase())
{
    var dbContext = database.CreateDbContext();

    await using (dbContext.ConfigureAwait(false))
    {
        var repository = new ImageCatalogRepository(dbContext);

        // Act + Assert against the repository
    }
}
```

- Migration tests (`Update{N}MigrationTests.cs`) follow the migration naming
  rules from `AGENTS.md` (`InitialCreate`, `Update1`, `Update2`, ...).

## Testing Blazor components

Blazor page and component tests use bUnit, configured for MudBlazor through
`Helper.BlazorTestContextFactory.Create()`. Register only the services the
component under test needs, render it, and assert against the rendered
markup:

```csharp
var testContext = BlazorTestContextFactory.Create();

await using (testContext)
{
    var viewService = Substitute.For<IApplicationViewService>();

    viewService.GetDashboardAsync(Arg.Any<CancellationToken>())
               .Returns(Task.FromResult(new DashboardViewData { /* ... */ }));

    testContext.Services.AddSingleton(viewService);

    var component = testContext.Render<DashboardPage>();
    var markup = component.Markup;

    Assert.Contains("Observed Images", markup, "The Observed Images inventory cell must render");
}
```

A component is tested through its rendered markup: the test sets its parameters, drives the rendered controls
(an input, a switch, a button) and asserts what the markup shows. It never reaches private members of a component
by reflection (`GetField`, `GetMethod`, `Invoke`): a behavior only such a call can observe is observed through the
markup it produces, and a private helper that no markup shows needs no test of its own.

## Time in tests

Tests never depend on the real clock. New or changed time-dependent logic in services takes an injected
`TimeProvider`; its tests substitute it with NSubstitute (`GetUtcNow` is virtual) or, where timers must fire,
use `AdvanceableTimeProvider` (*Test doubles*), and never wait with `Thread.Sleep` or `Task.Delay` for time to pass.
Existing services still read `DateTimeOffset.UtcNow` directly and move to `TimeProvider` when they are changed;
entity timestamp defaults (`CreatedAtUtc = DateTimeOffset.UtcNow`) stay as they are. A `Task.Delay` inside a
test double that simulates latency is fine; an assertion on elapsed wall-clock time is not.

**Time bounds as a ratio.** A time bound that cannot be tested as a count (allocations, iterations) — a
quadratic check that must stay linear, say — is an exception to the real clock: measure two durations
in the same test (the base input and a multiple of it) and assert their **ratio**, never an absolute
duration; set the limit to at least three times the highest ratio measured, with the coverage
instrumentation of *Test with coverage* included.

## XML documentation on tests

Per `.github/instructions/csharp.instructions.md`, XML documentation is
required on all members, including test classes and test methods. Document
what the test verifies, not what MSTest attribute it carries:

```csharp
/// <summary>
/// Verify digest changes on the current tag produce an update
/// </summary>
[TestMethod]
public void UpdateDetectionServiceDigestChangeReturnsCurrentTagUpdate()
{
    // ...
}
```

## Tests that read repository documents

`.gitattributes` may check files out with CRLF (`*.md text eol=crlf`), so on a CI runner a document carries
`\r\n` where the repository blob has `\n`. A test or script that reads a repository document (`*.md`, and the
other files `.gitattributes` checks out with CRLF) normalizes `\r\n` to `\n` before it compares lines or feeds
them to a shell. The first such test also tests the normalizer with CRLF input.

## Code coverage

Code coverage is collected with `coverlet.collector`, already referenced by
both test projects — no separate installation is needed to collect coverage
during `dotnet test`.

**Threshold: at least 80 % coverage on new or changed production code, and at least 80 % line coverage overall** —
the same measure as SonarQube's "coverage on new code": covered lines and branch conditions together, so an
untested arm of a `switch` or an `if` counts on a changed line. Both values are set in `.squad/tools/squad_settings.py`
(`COVERAGE_THRESHOLD`, `COVERAGE_OVERALL_THRESHOLD`); the overall one may start lower in a repository adopted
with a coverage debt and is only ever raised. Check it locally before a push with *Test with coverage* and the
*Coverage gate* from [`.squad/stack.md`](../.squad/stack.md):

```shell
rm -rf TestResults
dotnet test DockerUpdateGuard.slnx -c Release --no-build --collect:"XPlat Code Coverage" --results-directory ./TestResults
python3 .squad/tools/coverage-check.py
```

The gate lists every changed production file with its covered/coverable changed lines, the covered branch
conditions on them (`+ m/n conditions`), the uncovered line numbers and the lines with an uncovered condition
(`conditions not covered`). Lines that genuinely cannot be covered by a unit test (for example host startup glue) need an
explicit, recorded decision — they are not silently accepted.

This produces a `coverage.cobertura.xml` file per test project under `TestResults`. To turn those into a browsable HTML report locally,
install [ReportGenerator](https://reportgenerator.io) once:

```shell
dotnet tool install --global dotnet-reportgenerator-globaltool
```

and merge the reports:

```shell
reportgenerator "-reports:TestResults/**/coverage.cobertura.xml" "-targetdir:coverage-report" -reporttypes:Html
```

## Checklist for new tests

- [ ] New production code has accompanying unit tests — mandatory, not optional.
- [ ] The *Analyzer gate* (`python3 .squad/tools/analyzer-check.py`) reports no diagnostic in a changed test
      file (MSTest analyzer rules are info-level and only visible there or in SonarQube Cloud).
- [ ] At least 80 % coverage (lines and branch conditions) on new/changed production code and 80 % line coverage
      overall (*Coverage gate*).
- [ ] Test class named `{TypeUnderTest}Tests` (or `{TypeUnderTest}{Concern}Tests`,
      for example `...RenderTests` / `...PersistentStateTests`, when split), in
      the matching test project.
- [ ] Test method named `{TypeUnderTest}{Scenario}{ExpectedResult}` (PascalCase,
      no underscores, `Async` suffix for async tests).
- [ ] A test for a squad acceptance criterion carries its id as `[TestCategory("AC3")]`.
- [ ] `[TestClass]` / `[TestMethod]` (MSTest), `[DataRow]` instead of in-test
      branching for multiple inputs.
- [ ] Arrange / Act / Assert, separated by blank lines, one act per test.
- [ ] Every `Assert.*` call includes an explanatory message.
- [ ] Collaborators mocked with NSubstitute only where they cross an
      infrastructure boundary; real objects and real EF Core otherwise.
- [ ] Shared setup factored into a private/static helper method, not a
      constructor.
- [ ] `#region` layout and XML docs follow
      `.github/instructions/csharp.instructions.md`.
- [ ] `reihitsu-format ./` run before committing.
