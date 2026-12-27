using System.Security.Claims;
using System.Text.RegularExpressions;

using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Portainer;
using DockerUpdateGuard.Tests.Helper;

using Microsoft.Extensions.Options;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="ContainerActionAccess"/>
/// </summary>
[TestClass]
public class ContainerActionAccessTests
{
    #region Static methods

    /// <summary>
    /// Create the access check
    /// </summary>
    /// <param name="isSignInEnabled">Is the sign-in on?</param>
    /// <returns>Access check</returns>
    private static ContainerActionAccess CreateAccess(bool isSignInEnabled)
    {
        return new ContainerActionAccess(Options.Create(new DockerUpdateGuardOptions
                                                        {
                                                            Authentication = new SignInOptions
                                                                             {
                                                                                 Enabled = isSignInEnabled,
                                                                                 ContainerActionRole = "ops",
                                                                             },
                                                        }));
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Verify everyone may run actions as UI while the sign-in is off, whatever user a caller passes
    /// </summary>
    /// <param name="userName">Name of the user, or null without one</param>
    [TestMethod]
    [TestCategory("AC4")]
    [DataRow(null)]
    [DataRow("alice")]
    public void ContainerActionAccessWithoutSignInAllowsEveryoneAsUi(string? userName)
    {
        var access = CreateAccess(false);
        var user = userName is null ? null : SignedInUserFactory.Create(userName);

        var isAllowed = access.IsAllowed(user);
        var requester = access.GetRequester(user);

        Assert.IsTrue(isAllowed, "Without the sign-in there is no role to ask for");
        Assert.AreEqual("UI", requester, "Without the sign-in the requester must stay UI");
    }

    /// <summary>
    /// Verify a user without any identity counts as nobody while the sign-in is on
    /// </summary>
    [TestMethod]
    [TestCategory("AC3")]
    public void ContainerActionAccessUserWithoutIdentityIsNotAllowedAndHasNoRequester()
    {
        var access = CreateAccess(true);
        var user = new ClaimsPrincipal();

        var isAllowed = access.IsAllowed(user);
        var requester = access.GetRequester(user);

        Assert.IsFalse(isAllowed, "A user who cannot be identified must not run actions");
        Assert.IsNull(requester, "A user who cannot be identified must not be recorded under any name");
    }

    /// <summary>
    /// Verify the requester is the shown name with each invisible character replaced first and then cut to 100 characters, never inside a surrogate pair
    /// </summary>
    /// <param name="start">Start of the name, with escapes</param>
    /// <param name="fillLength">Number of letters x after the start</param>
    /// <param name="end">End of the name, with escapes</param>
    /// <param name="expectedStart">Expected start, with escapes</param>
    /// <param name="expectedFillLength">Expected number of letters x</param>
    /// <param name="expectedEnd">Expected end, with escapes</param>
    [TestMethod]
    [TestCategory("AC9")]
    [DataRow("alice", 0, "", "alice", 0, "", DisplayName = "Plain name")]
    [DataRow("J\\u00F6rg \\uD83D\\uDE00", 0, "", "J\\u00F6rg \\uD83D\\uDE00", 0, "", DisplayName = "Letters and symbols outside ASCII")]
    [DataRow("a\\u0000b\\u000Ac\\u009F", 0, "", "a?b?c?", 0, "", DisplayName = "Control characters")]
    [DataRow("a\\u202Eb\\u200B", 0, "", "a?b?", 0, "", DisplayName = "Format characters")]
    [DataRow("a\\u2028b\\u2029", 0, "", "a?b?", 0, "", DisplayName = "Line and paragraph separator")]
    [DataRow("a\\uDB40\\uDC41b", 0, "", "a?b", 0, "", DisplayName = "Format character U+E0041")]
    [DataRow("a\\uD83Db", 0, "", "a\\uFFFDb", 0, "", DisplayName = "Lone surrogate")]
    [DataRow("", 100, "", "", 100, "", DisplayName = "Exactly 100 characters")]
    [DataRow("", 101, "", "", 100, "", DisplayName = "101 characters")]
    [DataRow("", 98, "\\uD83D\\uDE00y", "", 98, "\\uD83D\\uDE00", DisplayName = "Pair that ends at position 100")]
    [DataRow("", 99, "\\uD83D\\uDE00", "", 99, "", DisplayName = "Pair across position 100")]
    [DataRow("a\\uDB40\\uDC41", 120, "", "a?", 98, "", DisplayName = "U+E0041 before the cut")]
    public void ContainerActionAccessCleansAndCutsRequester(string start,
                                                            int fillLength,
                                                            string end,
                                                            string expectedStart,
                                                            int expectedFillLength,
                                                            string expectedEnd)
    {
        var name = $"{Regex.Unescape(start)}{new string('x', fillLength)}{Regex.Unescape(end)}";
        var expected = $"{Regex.Unescape(expectedStart)}{new string('x', expectedFillLength)}{Regex.Unescape(expectedEnd)}";

        var requester = CreateAccess(true).GetRequester(SignedInUserFactory.Create(name));

        Assert.AreEqual(expected, requester, "The recorded name must be readable, savable and at most 100 characters long");
    }

    #endregion // Methods
}