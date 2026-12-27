namespace DockerUpdateGuard.Configuration;

/// <summary>
/// Settings for signing in at an OpenID Connect provider
/// </summary>
public class SignInOptions
{
    #region Properties

    /// <summary>
    /// Indicates whether a sign-in is required to use the application
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Address of the OpenID Connect provider
    /// </summary>
    public string Authority { get; set; } = string.Empty;

    /// <summary>
    /// Indicates whether the provider may be reached over plain HTTP
    /// </summary>
    public bool AllowInsecureHttp { get; set; }

    /// <summary>
    /// Client identifier registered at the provider
    /// </summary>
    public string ClientId { get; set; } = string.Empty;

    /// <summary>
    /// Client secret registered at the provider
    /// </summary>
    public string ClientSecret { get; set; } = string.Empty;

    /// <summary>
    /// Scopes requested at sign-in; an empty list means the default scopes
    /// </summary>
    public IList<string> Scopes { get; set; } = [];

    /// <summary>
    /// Time in minutes a session lasts from sign-in
    /// </summary>
    public int SessionLifetimeMinutes { get; set; } = 480;

    /// <summary>
    /// Name of the ID token claim that carries the roles of the user
    /// </summary>
    public string RoleClaimType { get; set; } = "roles";

    /// <summary>
    /// Role required for container actions
    /// </summary>
    public string ContainerActionRole { get; set; } = string.Empty;

    #endregion // Properties
}