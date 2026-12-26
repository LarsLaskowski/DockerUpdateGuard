using System.ComponentModel;

using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Infrastructure;
using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.Vulnerabilities;

using Microsoft.Extensions.Logging;

using NSubstitute;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="TrivyJavaDbDownloadBackgroundService"/>
/// </summary>
[TestClass]
public class TrivyJavaDbDownloadBackgroundServiceTests
{
    #region Constants

    /// <summary>
    /// Time after which a hanging test is cancelled
    /// </summary>
    private const int TestTimeoutMilliseconds = 30_000;

    /// <summary>
    /// Download ending with a timed out process
    /// </summary>
    private const string TimeoutEnding = "timeout";

    /// <summary>
    /// Download ending with a non-zero exit code
    /// </summary>
    private const string NonZeroExitEnding = "nonZeroExit";

    /// <summary>
    /// Download ending with a process that cannot be started
    /// </summary>
    private const string StartFailureEnding = "startFailure";

    /// <summary>
    /// Download ending with an I/O error of the runner
    /// </summary>
    private const string IoFailureEnding = "ioFailure";

    /// <summary>
    /// Error output with an over-long last line that holds a control character
    /// </summary>
    private const string LongLineOutput = "longLine";

    /// <summary>
    /// Error output that repeats the user info of the server address
    /// </summary>
    private const string UserInfoOutput = "userInfo";

    /// <summary>
    /// No error output
    /// </summary>
    private const string EmptyOutput = "empty";

    #endregion // Constants

    #region Properties

    /// <summary>
    /// Test context providing information about and functionality for the current test run
    /// </summary>
    public TestContext TestContext { get; set; }

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Create the service under test
    /// </summary>
    /// <param name="processRunner">Process runner</param>
    /// <param name="logger">Logger that captures the entries</param>
    /// <param name="executable">Configured Trivy executable</param>
    /// <param name="trivyBaseUrl">Configured Trivy server base URL</param>
    /// <param name="credentials">Configured registry credentials</param>
    /// <returns>Service</returns>
    private static TrivyJavaDbDownloadBackgroundService CreateService(IProcessRunner processRunner,
                                                                      TestLogger<TrivyJavaDbDownloadBackgroundService> logger,
                                                                      string executable = "",
                                                                      string? trivyBaseUrl = "http://trivy.local:4954",
                                                                      params TrivyRegistryCredentialOptions[] credentials)
    {
        var optionsMonitor = new TestOptionsMonitor<DockerUpdateGuardOptions>(new DockerUpdateGuardOptions
                                                                              {
                                                                                  Vulnerabilities = new VulnerabilityOptions
                                                                                                    {
                                                                                                        Enabled = true,
                                                                                                        Provider = VulnerabilityProviderKind.Trivy,
                                                                                                        TrivyBaseUrl = trivyBaseUrl,
                                                                                                        TrivyExecutablePath = executable,
                                                                                                        TrivyRegistryCredentials = credentials,
                                                                                                    },
                                                                              });

        return new TrivyJavaDbDownloadBackgroundService(processRunner, optionsMonitor, logger);
    }

    /// <summary>
    /// Create the result of a process that ended on its own
    /// </summary>
    /// <param name="exitCode">Exit code</param>
    /// <param name="standardError">Error output</param>
    /// <returns>Process execution result</returns>
    private static ProcessExecutionResult CreateResult(int exitCode = 0, string standardError = "")
    {
        return new ProcessExecutionResult
               {
                   ExitCode = exitCode,
                   StandardError = standardError,
               };
    }

    /// <summary>
    /// Answer a download call in the way the given ending describes
    /// </summary>
    /// <param name="ending">Ending of the download</param>
    /// <returns>Process execution result</returns>
    private static Task<ProcessExecutionResult> EndDownloadAsync(string ending)
    {
        return ending switch
               {
                   TimeoutEnding => Task.FromResult(new ProcessExecutionResult
                                                    {
                                                        ExitCode = -1,
                                                        TimedOut = true,
                                                    }),
                   NonZeroExitEnding => Task.FromResult(CreateResult(1, "FATAL Fatal error")),
                   StartFailureEnding => Task.FromException<ProcessExecutionResult>(new Win32Exception(2)),
                   _ => Task.FromException<ProcessExecutionResult>(new IOException("pipe broken")),
               };
    }

    /// <summary>
    /// Create the error output of the given kind
    /// </summary>
    /// <param name="kind">Kind of error output</param>
    /// <returns>Error output</returns>
    private static string CreateErrorOutput(string kind)
    {
        return kind switch
               {
                   LongLineOutput => $"first line\na{char.ConvertFromUtf32(0x001B)}b{new string('x', 600)}\n",
                   UserInfoOutput => "FATAL Post \"https://user:secret@trivy:4954/twirp\": no such host",
                   _ => string.Empty,
               };
    }

    /// <summary>
    /// Yield until the download no longer counts as running
    /// </summary>
    /// <param name="service">Service</param>
    /// <param name="cancellationToken">Cancellation token that ends the loop for a test that hangs</param>
    /// <returns>Task</returns>
    private static async Task WaitUntilIdleAsync(TrivyJavaDbDownloadBackgroundService service, CancellationToken cancellationToken)
    {
        while (service.IsRunning)
        {
            cancellationToken.ThrowIfCancellationRequested();

            await Task.Yield();
        }
    }

    /// <summary>
    /// Count the process calls
    /// </summary>
    /// <param name="processRunner">Process runner</param>
    /// <returns>Number of calls</returns>
    private static int CountCalls(IProcessRunner processRunner)
    {
        return processRunner.ReceivedCalls().Count();
    }

    /// <summary>
    /// Get the warnings among the log entries
    /// </summary>
    /// <param name="entries">Log entries</param>
    /// <returns>Warnings</returns>
    private static List<TestLogEntry> GetWarnings(IEnumerable<TestLogEntry> entries)
    {
        return [.. entries.Where(entry => entry.LogLevel >= LogLevel.Warning)];
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Verify a request starts Trivy once with the download arguments, the two hour limit and the staging directory
    /// </summary>
    /// <param name="configuredExecutable">Configured executable</param>
    /// <param name="expectedExecutable">Executable that must be started</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    [Timeout(TestTimeoutMilliseconds, CooperativeCancellation = true)]
    [DataRow("/opt/tools/trivy", "/opt/tools/trivy")]
    [DataRow("", "trivy")]
    public async Task TrivyJavaDbDownloadBackgroundServiceRequestStartsTrivyWithStagingDirectoryAsync(string configuredExecutable, string expectedExecutable)
    {
        using var cache = new TrivyCacheDirectoryScope();

        string? executable = null;
        List<string> arguments = [];
        Dictionary<string, string> environment = [];
        var timeout = TimeSpan.Zero;
        var directoriesExisted = false;
        var processRunner = ProcessRunnerSubstitute.Create(call =>
                                                           {
                                                               executable = call.ArgAt<string>(0);
                                                               arguments = [.. call.ArgAt<IReadOnlyList<string>>(1)];
                                                               environment = call.ArgAt<IReadOnlyDictionary<string, string>>(2).ToDictionary(pair => pair.Key, pair => pair.Value);
                                                               timeout = call.ArgAt<TimeSpan>(3);
                                                               directoriesExisted = Directory.Exists(cache.StagingDirectory)
                                                                                    && Directory.Exists(Path.Combine(cache.StagingDirectory, "tmp"));

                                                               return Task.FromResult(CreateResult());
                                                           });
        using var service = CreateService(processRunner, new TestLogger<TrivyJavaDbDownloadBackgroundService>(), configuredExecutable);

        await service.StartAsync(TestContext.CancellationToken).ConfigureAwait(false);

        service.Request();

        await WaitUntilIdleAsync(service, TestContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(1, CountCalls(processRunner), "A request must start exactly one Trivy process");
        Assert.AreEqual(expectedExecutable, executable, "The configured executable, or trivy when empty, must be started");
        Assert.AreSequenceEqual(new List<string>
                                {
                                    "image",
                                    "--download-java-db-only",
                                    "--quiet"
                                },
                                arguments,
                                "Trivy must be asked to download the Java DB only");
        Assert.AreEqual(TimeSpan.FromHours(2), timeout, "The download must get its own limit of two hours");
        Assert.HasCount(2, environment, "Exactly the cache directory and the temporary directory must be set");
        Assert.AreEqual(cache.StagingDirectory,
                        environment.GetValueOrDefault(TrivyCacheDirectoryScope.Variable),
                        "Trivy must use the staging directory as its cache directory");
        Assert.AreEqual(Path.Combine(cache.StagingDirectory, "tmp"),
                        environment.GetValueOrDefault("TMPDIR"),
                        "The temporary files must lie inside the staging directory");
        Assert.IsTrue(directoriesExisted, "Both directories must exist when Trivy starts");
    }

    /// <summary>
    /// Verify a download counts as running until it has ended, further requests start nothing meanwhile and a later one does
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    [Timeout(TestTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task TrivyJavaDbDownloadBackgroundServiceRequestWhileRunningStartsNoSecondProcessAsync()
    {
        using var cache = new TrivyCacheDirectoryScope();

        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<ProcessExecutionResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var processRunner = ProcessRunnerSubstitute.Create(_ => started.TrySetResult() ? release.Task : Task.FromResult(CreateResult()));
        using var service = CreateService(processRunner, new TestLogger<TrivyJavaDbDownloadBackgroundService>());

        await service.StartAsync(TestContext.CancellationToken).ConfigureAwait(false);

        service.Request();

        var runningAfterRequest = service.IsRunning;

        await started.Task.WaitAsync(TestContext.CancellationToken).ConfigureAwait(false);

        service.Request();

        var runningDuringProcess = service.IsRunning;

        release.SetResult(CreateResult());

        await WaitUntilIdleAsync(service, TestContext.CancellationToken).ConfigureAwait(false);

        var callsAfterFirstDownload = CountCalls(processRunner);
        var stagingLeft = Directory.Exists(cache.StagingDirectory);

        service.Request();

        await WaitUntilIdleAsync(service, TestContext.CancellationToken).ConfigureAwait(false);

        Assert.IsTrue(runningAfterRequest, "The download must count as running from the request on");
        Assert.IsTrue(runningDuringProcess, "The download must count as running while the process runs");
        Assert.AreEqual(1, callsAfterFirstDownload, "A request during a download must start no second process");
        Assert.IsFalse(stagingLeft, "The staging directory must be gone when the download no longer counts as running");
        Assert.AreEqual(2, CountCalls(processRunner), "A request after the download must start a new one");
    }

    /// <summary>
    /// Verify a completed download replaces the Java DB only after the process has ended
    /// </summary>
    /// <param name="hasOldJavaDb">Is there a Java DB before the download?</param>
    /// <param name="expectedBefore">Java DB while the process runs</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    [Timeout(TestTimeoutMilliseconds, CooperativeCancellation = true)]
    [DataRow(true, "old db|old metadata")]
    [DataRow(false, "<none>|<none>")]
    public async Task TrivyJavaDbDownloadBackgroundServiceCompletedDownloadReplacesJavaDbAsync(bool hasOldJavaDb, string expectedBefore)
    {
        using var cache = new TrivyCacheDirectoryScope();

        if (hasOldJavaDb)
        {
            TrivyCacheDirectoryScope.Write(cache.JavaDbDirectory, TrivyCacheDirectoryScope.DatabaseFile, "old db");
            TrivyCacheDirectoryScope.Write(cache.JavaDbDirectory, TrivyCacheDirectoryScope.MetadataFile, "old metadata");
        }

        string? duringProcess = null;
        var processRunner = ProcessRunnerSubstitute.Create(_ =>
                                                           {
                                                               TrivyCacheDirectoryScope.Write(cache.StagedJavaDbDirectory, TrivyCacheDirectoryScope.DatabaseFile, "new db");
                                                               TrivyCacheDirectoryScope.Write(cache.StagedJavaDbDirectory, TrivyCacheDirectoryScope.MetadataFile, "new metadata");
                                                               duringProcess = cache.DescribeJavaDb();

                                                               return Task.FromResult(CreateResult());
                                                           });
        var logger = new TestLogger<TrivyJavaDbDownloadBackgroundService>();
        using var service = CreateService(processRunner, logger);

        await service.StartAsync(TestContext.CancellationToken).ConfigureAwait(false);

        service.Request();

        await WaitUntilIdleAsync(service, TestContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(expectedBefore, duringProcess, "The Java DB that scans read must stay unchanged while the process runs");
        Assert.AreEqual("new db|new metadata", cache.DescribeJavaDb(), "The downloaded Java DB and its metadata must be installed");
        Assert.IsFalse(Directory.Exists(cache.StagingDirectory), "The staging directory must be removed");
        Assert.ContainsSingle(entry => entry.EventId.Id == 3431, logger.Entries, "The completed download must be logged once");
        Assert.IsEmpty(GetWarnings(logger.Entries), "A completed download must log no warning");
    }

    /// <summary>
    /// Verify Trivy gets a copy of the current metadata and an up to date Java DB stays as it is
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    [Timeout(TestTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task TrivyJavaDbDownloadBackgroundServiceCurrentJavaDbKeepsFilesAsync()
    {
        using var cache = new TrivyCacheDirectoryScope();

        TrivyCacheDirectoryScope.Write(cache.JavaDbDirectory, TrivyCacheDirectoryScope.DatabaseFile, "current db");
        TrivyCacheDirectoryScope.Write(cache.JavaDbDirectory, TrivyCacheDirectoryScope.MetadataFile, "current metadata");

        string? stagedMetadata = null;
        var processRunner = ProcessRunnerSubstitute.Create(_ =>
                                                           {
                                                               var path = Path.Combine(cache.StagedJavaDbDirectory, TrivyCacheDirectoryScope.MetadataFile);

                                                               stagedMetadata = File.Exists(path) ? File.ReadAllText(path) : null;

                                                               return Task.FromResult(CreateResult());
                                                           });
        var logger = new TestLogger<TrivyJavaDbDownloadBackgroundService>();
        using var service = CreateService(processRunner, logger);

        await service.StartAsync(TestContext.CancellationToken).ConfigureAwait(false);

        service.Request();

        await WaitUntilIdleAsync(service, TestContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual("current metadata", stagedMetadata, "Trivy must find a copy of the current metadata to decide whether a download is due");
        Assert.AreEqual("current db|current metadata", cache.DescribeJavaDb(), "Without a new Java DB nothing may change");
        Assert.ContainsSingle(entry => entry.EventId.Id == 3432, logger.Entries, "The up to date Java DB must be logged once");
        Assert.IsEmpty(GetWarnings(logger.Entries), "An up to date Java DB is no warning");
        Assert.IsFalse(Directory.Exists(cache.StagingDirectory), "The staging directory must be removed");
    }

    /// <summary>
    /// Verify no metadata is handed to Trivy when the current Java DB is incomplete
    /// </summary>
    /// <param name="existingFile">Only file of the current Java DB</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    [Timeout(TestTimeoutMilliseconds, CooperativeCancellation = true)]
    [DataRow(TrivyCacheDirectoryScope.MetadataFile)]
    [DataRow(TrivyCacheDirectoryScope.DatabaseFile)]
    public async Task TrivyJavaDbDownloadBackgroundServiceIncompleteJavaDbCopiesNoMetadataAsync(string existingFile)
    {
        using var cache = new TrivyCacheDirectoryScope();

        TrivyCacheDirectoryScope.Write(cache.JavaDbDirectory, existingFile, "current");

        var stagedMetadataExisted = true;
        var processRunner = ProcessRunnerSubstitute.Create(_ =>
                                                           {
                                                               stagedMetadataExisted = File.Exists(Path.Combine(cache.StagedJavaDbDirectory, TrivyCacheDirectoryScope.MetadataFile));

                                                               return Task.FromResult(CreateResult());
                                                           });
        using var service = CreateService(processRunner, new TestLogger<TrivyJavaDbDownloadBackgroundService>());

        await service.StartAsync(TestContext.CancellationToken).ConfigureAwait(false);

        service.Request();

        await WaitUntilIdleAsync(service, TestContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(1, CountCalls(processRunner), "The download must run");
        Assert.IsFalse(stagedMetadataExisted, "Metadata of an incomplete Java DB would keep Trivy from downloading");
    }

    /// <summary>
    /// Verify a failed download keeps the Java DB, removes the staging directory, warns once and can be requested again
    /// </summary>
    /// <param name="ending">Ending of the download</param>
    /// <param name="expectedEventId">Event id of the warning</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    [Timeout(TestTimeoutMilliseconds, CooperativeCancellation = true)]
    [DataRow(TimeoutEnding, 3433)]
    [DataRow(NonZeroExitEnding, 3434)]
    [DataRow(StartFailureEnding, 3435)]
    [DataRow(IoFailureEnding, 3435)]
    public async Task TrivyJavaDbDownloadBackgroundServiceFailedDownloadKeepsJavaDbAndAcceptsNextRequestAsync(string ending, int expectedEventId)
    {
        using var cache = new TrivyCacheDirectoryScope();

        TrivyCacheDirectoryScope.Write(cache.JavaDbDirectory, TrivyCacheDirectoryScope.DatabaseFile, "old db");
        TrivyCacheDirectoryScope.Write(cache.JavaDbDirectory, TrivyCacheDirectoryScope.MetadataFile, "old metadata");

        var calls = 0;
        var processRunner = ProcessRunnerSubstitute.Create(_ =>
                                                           {
                                                               if (++calls > 1)
                                                               {
                                                                   return Task.FromResult(CreateResult());
                                                               }

                                                               TrivyCacheDirectoryScope.Write(cache.StagedJavaDbDirectory, TrivyCacheDirectoryScope.DatabaseFile, "partial db");

                                                               return EndDownloadAsync(ending);
                                                           });
        var logger = new TestLogger<TrivyJavaDbDownloadBackgroundService>();
        using var service = CreateService(processRunner, logger);

        await service.StartAsync(TestContext.CancellationToken).ConfigureAwait(false);

        service.Request();

        await WaitUntilIdleAsync(service, TestContext.CancellationToken).ConfigureAwait(false);

        var javaDb = cache.DescribeJavaDb();
        var stagingLeft = Directory.Exists(cache.StagingDirectory);
        var warnings = GetWarnings(logger.Entries);

        service.Request();

        await WaitUntilIdleAsync(service, TestContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual("old db|old metadata", javaDb, "A failed download must leave the Java DB unchanged");
        Assert.IsFalse(stagingLeft, "A failed download must remove the staging directory");
        Assert.HasCount(1, warnings, "A failed download must log one warning");
        Assert.AreEqual(expectedEventId, warnings[0].EventId.Id, "The warning must name the way the download failed");
        Assert.AreEqual(2, CountCalls(processRunner), "A later request must start a new download");
    }

    /// <summary>
    /// Verify the database is moved before the metadata, so a failed metadata move leaves the new database without new metadata
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC6")]
    [Timeout(TestTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task TrivyJavaDbDownloadBackgroundServiceFailedMetadataMoveKeepsNewJavaDbAsync()
    {
        using var cache = new TrivyCacheDirectoryScope();

        var metadataDirectory = Path.Combine(cache.JavaDbDirectory, TrivyCacheDirectoryScope.MetadataFile);

        TrivyCacheDirectoryScope.Write(cache.JavaDbDirectory, TrivyCacheDirectoryScope.DatabaseFile, "old db");
        Directory.CreateDirectory(metadataDirectory);

        var processRunner = ProcessRunnerSubstitute.Create(_ =>
                                                           {
                                                               TrivyCacheDirectoryScope.Write(cache.StagedJavaDbDirectory, TrivyCacheDirectoryScope.DatabaseFile, "new db");
                                                               TrivyCacheDirectoryScope.Write(cache.StagedJavaDbDirectory, TrivyCacheDirectoryScope.MetadataFile, "new metadata");

                                                               return Task.FromResult(CreateResult());
                                                           });
        var logger = new TestLogger<TrivyJavaDbDownloadBackgroundService>();
        using var service = CreateService(processRunner, logger);

        await service.StartAsync(TestContext.CancellationToken).ConfigureAwait(false);

        service.Request();

        await WaitUntilIdleAsync(service, TestContext.CancellationToken).ConfigureAwait(false);

        var javaDb = cache.DescribeJavaDb();
        var stagingLeft = Directory.Exists(cache.StagingDirectory);
        var warnings = GetWarnings(logger.Entries);

        service.Request();

        await WaitUntilIdleAsync(service, TestContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual("new db|<none>", javaDb, "The new database must stay without its new metadata");
        Assert.IsTrue(Directory.Exists(metadataDirectory), "The obstacle must not be removed");
        Assert.IsFalse(stagingLeft, "A failed install must remove the staging directory");
        Assert.HasCount(1, warnings, "A failed install must log one warning");
        Assert.AreEqual(3435, warnings[0].EventId.Id, "The failed move must be logged as a failed download");
        Assert.AreEqual(2, CountCalls(processRunner), "A later request must start a new download");
    }

    /// <summary>
    /// Verify stopping the host cancels the download and completes only after the runner returned and the staging directory is gone
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC7")]
    [Timeout(TestTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task TrivyJavaDbDownloadBackgroundServiceStopCancelsDownloadAndRemovesStagingAsync()
    {
        using var cache = new TrivyCacheDirectoryScope();

        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var processRunner = ProcessRunnerSubstitute.Create(async call =>
                                                           {
                                                               var token = call.ArgAt<CancellationToken>(4);

                                                               token.Register(() => cancelled.TrySetResult());
                                                               started.TrySetResult();

                                                               await release.Task.ConfigureAwait(false);

                                                               token.ThrowIfCancellationRequested();

                                                               return CreateResult();
                                                           });
        var logger = new TestLogger<TrivyJavaDbDownloadBackgroundService>();
        using var service = CreateService(processRunner, logger);

        await service.StartAsync(TestContext.CancellationToken).ConfigureAwait(false);

        service.Request();

        await started.Task.WaitAsync(TestContext.CancellationToken).ConfigureAwait(false);

        var stop = service.StopAsync(TestContext.CancellationToken);

        await cancelled.Task.WaitAsync(TestContext.CancellationToken).ConfigureAwait(false);

        var stoppedBeforeRunnerReturned = stop.IsCompleted;

        release.SetResult();

        await stop.ConfigureAwait(false);

        Assert.IsFalse(stoppedBeforeRunnerReturned, "The stop must wait for the runner to return");
        Assert.IsFalse(Directory.Exists(cache.StagingDirectory), "The staging directory must be gone when the stop completes");
        Assert.IsEmpty(GetWarnings(logger.Entries), "A cancellation by the host is no warning");
    }

    /// <summary>
    /// Verify a staging directory left behind by a killed application is gone when the start returns
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    [Timeout(TestTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task TrivyJavaDbDownloadBackgroundServiceStartRemovesLeftoverStagingAsync()
    {
        using var cache = new TrivyCacheDirectoryScope();

        TrivyCacheDirectoryScope.Write(cache.StagedJavaDbDirectory, TrivyCacheDirectoryScope.DatabaseFile, "partial db");

        using var service = CreateService(Substitute.For<IProcessRunner>(), new TestLogger<TrivyJavaDbDownloadBackgroundService>());

        await service.StartAsync(TestContext.CancellationToken).ConfigureAwait(false);

        Assert.IsFalse(Directory.Exists(cache.StagingDirectory), "The leftover must be removed before the start completes");
    }

    /// <summary>
    /// Verify a leftover staging directory is removed before a download starts
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    [Timeout(TestTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task TrivyJavaDbDownloadBackgroundServiceRequestReplacesLeftoverStagingAsync()
    {
        using var cache = new TrivyCacheDirectoryScope();

        var leftoverExisted = true;
        var processRunner = ProcessRunnerSubstitute.Create(_ =>
                                                           {
                                                               leftoverExisted = File.Exists(Path.Combine(cache.StagedJavaDbDirectory, TrivyCacheDirectoryScope.DatabaseFile));

                                                               return Task.FromResult(CreateResult());
                                                           });
        using var service = CreateService(processRunner, new TestLogger<TrivyJavaDbDownloadBackgroundService>());

        await service.StartAsync(TestContext.CancellationToken).ConfigureAwait(false);

        TrivyCacheDirectoryScope.Write(cache.StagedJavaDbDirectory, TrivyCacheDirectoryScope.DatabaseFile, "partial db");

        service.Request();

        await WaitUntilIdleAsync(service, TestContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(1, CountCalls(processRunner), "The download must run");
        Assert.IsFalse(leftoverExisted, "The leftover must be gone when the download starts");
        Assert.AreEqual("<none>|<none>", cache.DescribeJavaDb(), "A leftover database must never be installed");
    }

    /// <summary>
    /// Verify no process starts when the staging directory cannot be prepared, and the download fails like any other
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC8")]
    [Timeout(TestTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task TrivyJavaDbDownloadBackgroundServiceUnusableStagingStartsNoProcessAsync()
    {
        using var cache = new TrivyCacheDirectoryScope();

        await File.WriteAllTextAsync(cache.StagingDirectory, "not a directory", TestContext.CancellationToken).ConfigureAwait(false);

        var processRunner = ProcessRunnerSubstitute.Create(_ => Task.FromResult(CreateResult()));
        var logger = new TestLogger<TrivyJavaDbDownloadBackgroundService>();
        using var service = CreateService(processRunner, logger);

        await service.StartAsync(TestContext.CancellationToken).ConfigureAwait(false);

        var entriesAfterStart = logger.Entries.Count;

        service.Request();

        await WaitUntilIdleAsync(service, TestContext.CancellationToken).ConfigureAwait(false);

        var callsWithObstacle = CountCalls(processRunner);
        var warnings = GetWarnings(logger.Entries.Skip(entriesAfterStart));

        File.Delete(cache.StagingDirectory);

        service.Request();

        await WaitUntilIdleAsync(service, TestContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(0, callsWithObstacle, "No process may start without a staging directory");
        Assert.HasCount(1, warnings, "The failed download must log one warning");
        Assert.AreEqual(3435, warnings[0].EventId.Id, "The warning must be that of a failed download");
        Assert.AreEqual(1, CountCalls(processRunner), "A later request must start a new download");
    }

    /// <summary>
    /// Verify without a cache directory nothing is started and the warning names the variable
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC9")]
    [Timeout(TestTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task TrivyJavaDbDownloadBackgroundServiceRequestWithoutCacheDirectoryStartsNothingAsync()
    {
        using var cache = new TrivyCacheDirectoryScope(false);

        var processRunner = Substitute.For<IProcessRunner>();
        var logger = new TestLogger<TrivyJavaDbDownloadBackgroundService>();
        using var service = CreateService(processRunner, logger);

        await service.StartAsync(TestContext.CancellationToken).ConfigureAwait(false);

        service.Request();

        var running = service.IsRunning;

        await service.StopAsync(TestContext.CancellationToken).ConfigureAwait(false);

        Assert.IsFalse(running, "A request that cannot be served must not count as running");
        Assert.AreEqual(0, CountCalls(processRunner), "No process may start without a cache directory");

        var warnings = GetWarnings(logger.Entries);

        Assert.HasCount(1, warnings, "The request must log one warning");
        Assert.AreEqual(3437, warnings[0].EventId.Id, "The warning must be that of the missing cache directory");
        Assert.Contains(TrivyCacheDirectoryScope.Variable, warnings[0].Message, "The warning must name the variable to set");
    }

    /// <summary>
    /// Verify a non-zero exit is logged with the exit code and the same error excerpt as a scan's
    /// </summary>
    /// <param name="outputKind">Kind of error output</param>
    /// <param name="trivyBaseUrl">Configured Trivy server base URL</param>
    /// <param name="expectedExcerpt">Excerpt that must be logged, a run of x standing for the placeholder</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC12")]
    [Timeout(TestTimeoutMilliseconds, CooperativeCancellation = true)]
    [DataRow(LongLineOutput, "http://trivy.local:4954", "a b{x}…")]
    [DataRow(LongLineOutput, null, "a b{x}…")]
    [DataRow(UserInfoOutput, "https://user:secret@trivy:4954", "error output withheld because TrivyBaseUrl may carry credentials")]
    [DataRow(EmptyOutput, "http://trivy.local:4954", "no error output")]
    public async Task TrivyJavaDbDownloadBackgroundServiceNonZeroExitLogsErrorExcerptAsync(string outputKind, string? trivyBaseUrl, string expectedExcerpt)
    {
        using var cache = new TrivyCacheDirectoryScope();

        // The excerpt keeps 500 characters of the line: "a", the replaced escape, "b" and 497 x
        var excerpt = expectedExcerpt.Replace("{x}", new string('x', 497), StringComparison.Ordinal);
        var processRunner = ProcessRunnerSubstitute.Create(_ => Task.FromResult(CreateResult(7, CreateErrorOutput(outputKind))));
        var logger = new TestLogger<TrivyJavaDbDownloadBackgroundService>();
        using var service = CreateService(processRunner, logger, trivyBaseUrl: trivyBaseUrl);

        await service.StartAsync(TestContext.CancellationToken).ConfigureAwait(false);

        service.Request();

        await WaitUntilIdleAsync(service, TestContext.CancellationToken).ConfigureAwait(false);

        var warnings = GetWarnings(logger.Entries);

        Assert.HasCount(1, warnings, "A non-zero exit must log one warning");
        Assert.AreEqual(3434, warnings[0].EventId.Id, "The warning must be that of a non-zero exit");
        Assert.Contains("exit code 7", warnings[0].Message, "The warning must carry the exit code");
        Assert.EndsWith(excerpt, warnings[0].Message, "The warning must end with the error excerpt of a scan");
        Assert.DoesNotContain("secret", warnings[0].Message, "Credentials of the server address must not be logged");
    }

    /// <summary>
    /// Verify the download, which talks to the hosts of the Java DB only, gets none of the configured registry credentials
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    [Timeout(TestTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task TrivyJavaDbDownloadBackgroundServiceDownloadPassesNoRegistryCredentialsAsync()
    {
        using var cache = new TrivyCacheDirectoryScope();

        string[] variables = [];
        string[] stagedFiles = ["not read"];
        var processRunner = ProcessRunnerSubstitute.Create(call =>
                                                           {
                                                               variables = [.. call.ArgAt<IReadOnlyDictionary<string, string>>(2).Keys];
                                                               stagedFiles = Directory.GetFiles(cache.StagingDirectory, "*", SearchOption.AllDirectories);

                                                               return Task.FromResult(CreateResult());
                                                           });
        using var service = CreateService(processRunner,
                                          new TestLogger<TrivyJavaDbDownloadBackgroundService>(),
                                          credentials: new TrivyRegistryCredentialOptions
                                                       {
                                                           Registry = "ghcr.io",
                                                           Username = "svc-scan",
                                                           Password = "pull-only-token",
                                                       });

        await service.StartAsync(TestContext.CancellationToken).ConfigureAwait(false);

        service.Request();

        await WaitUntilIdleAsync(service, TestContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEquivalent(new[] { TrivyCacheDirectoryScope.Variable, "TMPDIR" }, variables, "The download must get no variable that carries or names registry credentials");
        Assert.IsEmpty(stagedFiles, "The download must find no file with registry credentials");
    }

    #endregion // Methods
}