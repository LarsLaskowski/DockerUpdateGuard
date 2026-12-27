using System.Runtime.CompilerServices;
using System.Security.Claims;

using DockerUpdateGuard.SignIn;

using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;
using Microsoft.AspNetCore.Components.Server.Circuits;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// One open page as the platform drives it: its user, its connection and its input
/// </summary>
internal sealed class OpenPage : IDisposable
{
    #region Fields

    /// <summary>
    /// Circuit handed to the handler; the platform alone can create a working one
    /// </summary>
    private readonly Circuit _circuit = (Circuit)RuntimeHelpers.GetUninitializedObject(typeof(Circuit));

    /// <summary>
    /// Cancellation token of the test
    /// </summary>
    private readonly CancellationToken _cancellationToken;

    #endregion // Fields

    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="harness">Sessions and clock</param>
    /// <param name="user">User the page is opened under</param>
    /// <param name="cancellationToken">Cancellation token of the test</param>
    public OpenPage(OpenPageHarness harness, ClaimsPrincipal user, CancellationToken cancellationToken)
    {
        _cancellationToken = cancellationToken;

        // The platform sets the user before it creates the handlers of the page
        ChangeUser(user);

        Session = new CircuitSession(Authentication,
                                     harness.Store,
                                     harness.Monitor,
                                     harness.Clock);
        Session.Ended += (_, _) => EndedCount++;
    }

    #endregion // Constructors

    #region Properties

    /// <summary>
    /// Authentication state of the page
    /// </summary>
    public ServerAuthenticationStateProvider Authentication { get; } = new();

    /// <summary>
    /// Subject: the page's session
    /// </summary>
    public CircuitSession Session { get; }

    /// <summary>
    /// Number of times the end of the page was reported
    /// </summary>
    public int EndedCount { get; private set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Give the page the user of its present connection
    /// </summary>
    /// <param name="user">User</param>
    public void ChangeUser(ClaimsPrincipal user)
    {
        Authentication.SetAuthenticationState(Task.FromResult(new AuthenticationState(user)));
    }

    /// <summary>
    /// Open the page
    /// </summary>
    /// <returns>Task</returns>
    public Task OpenAsync()
    {
        return Session.OnCircuitOpenedAsync(_circuit, _cancellationToken);
    }

    /// <summary>
    /// Bring the connection of the page up, for the first time or again
    /// </summary>
    /// <returns>Task, which fails when the page refuses the connection</returns>
    public Task ConnectAsync()
    {
        return Session.OnConnectionUpAsync(_circuit, _cancellationToken);
    }

    /// <summary>
    /// Send an input of the browser, such as a click
    /// </summary>
    /// <returns><see langword="true"/> when the page got the input</returns>
    public async Task<bool> SendInputAsync()
    {
        var isDelivered = false;
        var handler = Session.CreateInboundActivityHandler(_ =>
                                                           {
                                                               isDelivered = true;

                                                               return Task.CompletedTask;
                                                           });

        await handler((CircuitInboundActivityContext)RuntimeHelpers.GetUninitializedObject(typeof(CircuitInboundActivityContext)));

        return isDelivered;
    }

    #endregion // Methods

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        Session.Dispose();
    }

    #endregion // IDisposable
}