using DockerUpdateGuard.Infrastructure;

using NSubstitute;
using NSubstitute.Core;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Substituted process runner whose answer a test builds per call
/// </summary>
internal static class ProcessRunnerSubstitute
{
    #region Static methods

    /// <summary>
    /// Create a process runner that answers every call with the given behavior
    /// </summary>
    /// <param name="behavior">Behavior that receives the arguments of the call: executable, arguments, environment variables, timeout and cancellation token</param>
    /// <returns>Process runner</returns>
    public static IProcessRunner Create(Func<CallInfo, Task<ProcessExecutionResult>> behavior)
    {
        var processRunner = Substitute.For<IProcessRunner>();

        processRunner.RunAsync(Arg.Any<string>(),
                               Arg.Any<IReadOnlyList<string>>(),
                               Arg.Any<IReadOnlyDictionary<string, string>>(),
                               Arg.Any<TimeSpan>(),
                               Arg.Any<CancellationToken>())
                     .Returns(behavior);

        return processRunner;
    }

    #endregion // Static methods
}