namespace DockerUpdateGuard.Images;

/// <summary>
/// Timeout of one step of a registry operation, naming the step
/// </summary>
public sealed class RegistryStepTimeoutException : TimeoutException
{
    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="stepDescription">Description of the step that timed out</param>
    /// <param name="innerException">Inner exception</param>
    public RegistryStepTimeoutException(string stepDescription, Exception innerException)
        : base($"The registry request timed out while {stepDescription}", innerException)
    {
        StepDescription = stepDescription;
    }

    #endregion // Constructors

    #region Properties

    /// <summary>
    /// Description of the step that timed out
    /// </summary>
    public string StepDescription { get; }

    #endregion // Properties
}