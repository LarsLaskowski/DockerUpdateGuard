using System.Globalization;

using DockerUpdateGuard.Infrastructure;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="ProcessRunner"/>
/// </summary>
[TestClass]
public class ProcessRunnerTests
{
    #region Properties

    /// <summary>
    /// Test context providing information about and functionality for the current test run
    /// </summary>
    public TestContext TestContext { get; set; }

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Determine whether the process holds at least the given resident memory
    /// </summary>
    /// <param name="processId">Process id</param>
    /// <param name="kilobytes">Resident memory in kB</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>True when the resident memory is reached</returns>
    private static async Task<bool> HoldsResidentMemoryAsync(string processId, long kilobytes, CancellationToken cancellationToken)
    {
        var lines = await File.ReadAllLinesAsync($"/proc/{processId}/status", cancellationToken)
                              .ConfigureAwait(false);

        return lines.Where(line => line.StartsWith("VmRSS:", StringComparison.Ordinal))
                    .Any(line => long.Parse(line.Split(' ', StringSplitOptions.RemoveEmptyEntries)[^2], CultureInfo.InvariantCulture) >= kilobytes);
    }

    /// <summary>
    /// Wait until the child process has written its complete process id line and filled its memory, or the run has ended
    /// </summary>
    /// <param name="processIdFile">File the child writes its process id to</param>
    /// <param name="run">Run of the child process</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Process id, or null when the run ended without one</returns>
    private static async Task<string?> WaitForProcessIdAsync(string processIdFile, Task run, CancellationToken cancellationToken)
    {
        while (run.IsCompleted == false)
        {
            if (File.Exists(processIdFile))
            {
                var content = await File.ReadAllTextAsync(processIdFile, cancellationToken)
                                        .ConfigureAwait(false);

                if (content.EndsWith('\n')
                    && await HoldsResidentMemoryAsync(content.Trim(), 250_000, cancellationToken).ConfigureAwait(false))
                {
                    return content.Trim();
                }
            }

            await Task.Delay(TimeSpan.FromMilliseconds(5), cancellationToken)
                      .ConfigureAwait(false);
        }

        return null;
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Verify the given environment variables are added to the inherited environment
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [OSCondition(OperatingSystems.Linux)]
    public async Task ProcessRunnerRunAsyncAddsEnvironmentVariablesToInheritedEnvironmentAsync()
    {
        var runner = new ProcessRunner();
        var environmentVariables = new Dictionary<string, string>
                                   {
                                       ["DUG_PROCESS_RUNNER_TEST"] = "value-from-runner",
                                   };

        var result = await runner.RunAsync("env",
                                           [],
                                           environmentVariables,
                                           TimeSpan.FromSeconds(30),
                                           TestContext.CancellationToken)
                                 .ConfigureAwait(false);

        var lines = result.StandardOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                                         .Select(line => line.TrimEnd('\r'))
                                         .ToList();

        Assert.AreEqual(0, result.ExitCode, "The env process must exit successfully");
        Assert.Contains("DUG_PROCESS_RUNNER_TEST=value-from-runner",
                        lines,
                        "The child must see the given variable with its value");
        Assert.Contains(line => line.StartsWith("PATH=", StringComparison.Ordinal),
                        lines,
                        "The child must still see inherited variables such as PATH");
    }

    /// <summary>
    /// Verify a given environment variable replaces the inherited variable of the same name
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [OSCondition(OperatingSystems.Linux)]
    public async Task ProcessRunnerRunAsyncReplacesInheritedEnvironmentVariableAsync()
    {
        Assert.IsFalse(string.IsNullOrEmpty(Environment.GetEnvironmentVariable("HOME")),
                       "The test process must have a non-empty HOME that the child would inherit");

        var runner = new ProcessRunner();
        var environmentVariables = new Dictionary<string, string>
                                   {
                                       ["HOME"] = "/dug-overridden",
                                   };

        var result = await runner.RunAsync("env",
                                           [],
                                           environmentVariables,
                                           TimeSpan.FromSeconds(30),
                                           TestContext.CancellationToken)
                                 .ConfigureAwait(false);

        var homeLines = result.StandardOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                                             .Select(line => line.TrimEnd('\r'))
                                             .Where(line => line.StartsWith("HOME=", StringComparison.Ordinal))
                                             .ToList();

        Assert.AreEqual(0, result.ExitCode, "The env process must exit successfully");
        Assert.HasCount(1, homeLines, "The child must see exactly one HOME variable");
        Assert.AreEqual("HOME=/dug-overridden", homeLines[0], "The given value must replace the inherited HOME");
    }

    /// <summary>
    /// Verify a null environment dictionary is rejected before a process starts
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task ProcessRunnerRunAsyncThrowsForNullEnvironmentVariablesAsync()
    {
        var runner = new ProcessRunner();

        var exception = await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => runner.RunAsync("env",
                                                                                                     [],
                                                                                                     null!,
                                                                                                     TimeSpan.FromSeconds(30),
                                                                                                     TestContext.CancellationToken))
                                    .ConfigureAwait(false);

        Assert.AreEqual("environmentVariables",
                        exception.ParamName,
                        "The exception must name the null parameter");
    }

    /// <summary>
    /// Verify a cancellation by the caller is only thrown once the killed process has exited
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC5")]
    [OSCondition(OperatingSystems.Linux)]
    public async Task ProcessRunnerRunAsyncWhenCancelledThrowsAfterProcessExitedAsync()
    {
        var runner = new ProcessRunner();
        var directory = Directory.CreateTempSubdirectory("dug-test-");

        try
        {
            using var cancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(TestContext.CancellationToken);

            var processIdFile = Path.Combine(directory.FullName, "pid");
            var run = runner.RunAsync("sh",
                                      ["-c", "echo $$ > \"$1\"; exec dd if=/dev/zero of=/dev/null bs=256M status=none", "sh", processIdFile],
                                      new Dictionary<string, string>(),
                                      TimeSpan.FromSeconds(30),
                                      cancellationTokenSource.Token);
            var processId = await WaitForProcessIdAsync(processIdFile, run, TestContext.CancellationToken).ConfigureAwait(false);

            Assert.IsNotNull(processId, "The child process must be running before the cancellation");

            // Looked at on the thread that completes the run, because a killed process is gone a moment later anyway
            var processLeftWhenThrown = run.ContinueWith(_ => Directory.Exists($"/proc/{processId}"),
                                                         CancellationToken.None,
                                                         TaskContinuationOptions.ExecuteSynchronously,
                                                         TaskScheduler.Default);

            await cancellationTokenSource.CancelAsync().ConfigureAwait(false);
            await Assert.ThrowsAsync<OperationCanceledException>(() => run, "The cancellation of the caller must be propagated")
                        .ConfigureAwait(false);

            Assert.IsFalse(await processLeftWhenThrown.ConfigureAwait(false), "The killed process must have exited when the cancellation is thrown");
        }
        finally
        {
            directory.Delete(true);
        }
    }

    /// <summary>
    /// Verify a run that exceeds its timeout is killed and reported as timed out
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [OSCondition(OperatingSystems.Linux)]
    public async Task ProcessRunnerRunAsyncWhenTimeoutPassesReportsTimedOutAsync()
    {
        var runner = new ProcessRunner();

        var result = await runner.RunAsync("sleep",
                                           ["30"],
                                           new Dictionary<string, string>(),
                                           TimeSpan.Zero,
                                           TestContext.CancellationToken)
                                 .ConfigureAwait(false);

        Assert.IsTrue(result.TimedOut, "A run that exceeds its timeout must be reported as timed out");
        Assert.AreNotEqual(0, result.ExitCode, "The process must have been killed");
    }

    #endregion // Methods
}