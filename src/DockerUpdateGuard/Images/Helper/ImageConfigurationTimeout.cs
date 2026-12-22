using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Images.Data;

namespace DockerUpdateGuard.Images.Helper;

/// <summary>
/// Fixed texts of a timed out image configuration lookup
/// </summary>
internal static class ImageConfigurationTimeout
{
    #region Const fields

    /// <summary>
    /// Step requesting the registry token
    /// </summary>
    public const string TokenStep = "requesting the registry token";

    /// <summary>
    /// Step fetching the manifest
    /// </summary>
    public const string ManifestStep = "fetching the manifest";

    /// <summary>
    /// Step fetching the configuration blob
    /// </summary>
    public const string ConfigurationBlobStep = "fetching the configuration blob";

    /// <summary>
    /// Guidance shown for a timed out image configuration lookup
    /// </summary>
    public const string Guidance = $"Increase {SettingName} (applies after a restart) or check the connection to the registry and its token service.";

    /// <summary>
    /// Configuration name of the request timeout
    /// </summary>
    private const string SettingName = $"{DockerUpdateGuardOptions.SectionName}:{nameof(DockerUpdateGuardOptions.DockerHub)}:{nameof(DockerHubOptions.RequestTimeoutSeconds)}";

    /// <summary>
    /// Start of the message of a timed out lookup
    /// </summary>
    private const string MessageStart = "Reading the image configuration of '";

    /// <summary>
    /// End of the message of a timed out lookup
    /// </summary>
    private const string MessageEnd = $" ({SettingName})";

    #endregion // Const fields

    #region Methods

    /// <summary>
    /// Runs one step of the lookup and marks a timeout with the step
    /// </summary>
    /// <typeparam name="T">Result type of the step</typeparam>
    /// <param name="stepDescription">Description of the step</param>
    /// <param name="operation">Operation of the step</param>
    /// <param name="cancellationToken">Cancellation token of the caller</param>
    /// <returns>Result of the step</returns>
    public static async Task<T> RunStepAsync<T>(string stepDescription, Func<Task<T>> operation, CancellationToken cancellationToken)
    {
        try
        {
            return await operation().ConfigureAwait(false);
        }
        catch (OperationCanceledException exception) when (cancellationToken.IsCancellationRequested == false)
        {
            throw new RegistryStepTimeoutException(stepDescription, exception);
        }
    }

    /// <summary>
    /// Describes a failed registry operation
    /// </summary>
    /// <param name="failureMessage">Failure message of the operation</param>
    /// <param name="reason">Fixed failure reason</param>
    /// <param name="exception">Exception that failed the operation</param>
    /// <param name="configurationReference">Image reference of an image configuration lookup, otherwise null</param>
    /// <returns>Failure message to report</returns>
    public static string DescribeFailure(string failureMessage,
                                         string reason,
                                         Exception exception,
                                         ImageReference? configurationReference)
    {
        if (configurationReference is null || exception is not RegistryStepTimeoutException stepTimeout)
        {
            return $"{failureMessage}: {reason}";
        }

        var name = $"{configurationReference.Registry}/{configurationReference.Repository}:{configurationReference.Tag}";

        return $"{MessageStart}{name}' {reason} while {stepTimeout.StepDescription}{MessageEnd}";
    }

    /// <summary>
    /// Whether a line of the scan message reports a timed out image configuration lookup
    /// </summary>
    /// <param name="scanMessage">Scan message</param>
    /// <returns><see langword="true"/> if such a timeout is reported</returns>
    public static bool IsReportedIn(string? scanMessage)
    {
        if (scanMessage is null)
        {
            return false;
        }

        return scanMessage.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                          .Any(line => line.StartsWith(MessageStart, StringComparison.Ordinal)
                                       && line.EndsWith(MessageEnd, StringComparison.Ordinal));
    }

    #endregion // Methods
}