namespace DockerUpdateGuard.Images.Data;

/// <summary>
/// Candidate update suggestion
/// </summary>
public class UpdateCandidateData
{
    #region Properties

    /// <summary>
    /// Candidate tag
    /// </summary>
    public string Tag { get; set; } = string.Empty;

    /// <summary>
    /// Optional digest
    /// </summary>
    public string? Digest { get; set; }

    /// <summary>
    /// Optional publication timestamp
    /// </summary>
    public DateTimeOffset? PublishedAtUtc { get; set; }

    /// <summary>
    /// Optional reason why the candidate is listed, when it differs from the summary of the evaluation
    /// </summary>
    public string? Reason { get; set; }

    #endregion // Properties
}