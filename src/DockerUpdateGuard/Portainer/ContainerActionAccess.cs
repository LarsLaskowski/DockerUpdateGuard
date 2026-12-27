using System.Security.Claims;
using System.Text;

using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Infrastructure;
using DockerUpdateGuard.SignIn;

using Microsoft.Extensions.Options;

namespace DockerUpdateGuard.Portainer;

/// <summary>
/// Decides who may run container actions and which name their runs record
/// </summary>
public sealed class ContainerActionAccess
{
    #region Constants

    /// <summary>
    /// Requester of every run while the sign-in is off
    /// </summary>
    private const string UiRequester = "UI";

    /// <summary>
    /// Longest requester a run can record
    /// </summary>
    private const int MaximumRequesterLength = 100;

    /// <summary>
    /// Character that replaces an invisible character of a user name; unlike a space it stays visible
    /// </summary>
    private const char InvisibleCharacterReplacement = '?';

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Options as read at startup
    /// </summary>
    private readonly IOptions<DockerUpdateGuardOptions> _options;

    #endregion // Fields

    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="options">Application options</param>
    public ContainerActionAccess(IOptions<DockerUpdateGuardOptions> options)
    {
        _options = options;
    }

    #endregion // Constructors

    #region Static methods

    /// <summary>
    /// Make a user name savable and readable: replace each invisible character, then cut without splitting a surrogate pair
    /// </summary>
    /// <param name="name">User name</param>
    /// <returns>Cleaned name of at most <see cref="MaximumRequesterLength"/> UTF-16 units</returns>
    private static string CleanName(string name)
    {
        var builder = new StringBuilder(name.Length);

        foreach (var rune in name.EnumerateRunes())
        {
            if (ResponseBodyExcerpt.IsControlCharacter(rune))
            {
                builder.Append(InvisibleCharacterReplacement);
            }
            else
            {
                builder.Append(rune);
            }
        }

        if (builder.Length <= MaximumRequesterLength)
        {
            return builder.ToString();
        }

        var length = char.IsHighSurrogate(builder[MaximumRequesterLength - 1]) ? MaximumRequesterLength - 1 : MaximumRequesterLength;

        return builder.ToString(0, length);
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Check whether a user may run container actions
    /// </summary>
    /// <param name="user">Signed-in user, or null without one</param>
    /// <returns>True if the user may run container actions</returns>
    public bool IsAllowed(ClaimsPrincipal? user)
    {
        var signIn = _options.Value.Authentication;

        return signIn.Enabled == false
               || (user?.Identity?.IsAuthenticated == true && ContainerActionRole.IsProven(user, signIn));
    }

    /// <summary>
    /// Get the name that a run of an action records as requester
    /// </summary>
    /// <param name="user">Signed-in user, or null without one</param>
    /// <returns>Requester, or null without a signed-in user</returns>
    public string? GetRequester(ClaimsPrincipal? user)
    {
        if (_options.Value.Authentication.Enabled == false)
        {
            return UiRequester;
        }

        if (user?.Identity is not { IsAuthenticated: true, Name: { } name })
        {
            return null;
        }

        return CleanName(name);
    }

    #endregion // Methods
}