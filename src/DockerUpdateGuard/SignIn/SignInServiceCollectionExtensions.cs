using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Data;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace DockerUpdateGuard.SignIn;

/// <summary>
/// Service registration of the sign-in
/// </summary>
public static class SignInServiceCollectionExtensions
{
    #region Const fields

    /// <summary>
    /// Longest ID token sent along at the sign-out, so that the response headers stay under 4 KB
    /// </summary>
    private const int MaximumIdTokenHintLength = 2000;

    #endregion // Const fields

    #region Methods

    /// <summary>
    /// Register the sign-in at an OpenID Connect provider
    /// </summary>
    /// <param name="services">Service collection</param>
    /// <returns>Returns the service collection</returns>
    public static IServiceCollection AddDockerUpdateGuardSignIn(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddDataProtection()
                .SetApplicationName("DockerUpdateGuard")
                .PersistKeysToDbContext<DockerUpdateGuardDbContext>();
        services.AddSingleton<SignInSessionMonitor>();
        services.AddSingleton<SignInSessionStore>();
        services.AddScoped<CircuitSession>();
        services.AddScoped<CircuitHandler>(serviceProvider => serviceProvider.GetRequiredService<CircuitSession>());

        var authentication = services.AddAuthentication(options =>
                                                        {
                                                            options.DefaultScheme = SignInDefaults.SessionScheme;
                                                            options.DefaultChallengeScheme = SignInDefaults.ProviderScheme;
                                                        });

        authentication.AddCookie(SignInDefaults.SessionScheme);
        authentication.AddRemoteScheme<OpenIdConnectOptions, SignInHandler>(SignInDefaults.ProviderScheme, displayName: null, configureOptions: null);
        services.AddOptions<CookieAuthenticationOptions>(SignInDefaults.SessionScheme)
                .Configure<SignInSessionStore, IOptions<DockerUpdateGuardOptions>>(ConfigureSessionCookie);
        services.AddOptions<OpenIdConnectOptions>(SignInDefaults.ProviderScheme)
                .Configure<IOptions<DockerUpdateGuardOptions>>(ConfigureProvider);
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IPostConfigureOptions<OpenIdConnectOptions>, OpenIdConnectPostConfigureOptions>());
        services.PostConfigure<OpenIdConnectOptions>(SignInDefaults.ProviderScheme, ConfigureMetadata);
        services.AddAuthorizationBuilder()
                .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser()
                                                                   .Build());
        services.AddCascadingAuthenticationState();

        return services;
    }

    /// <summary>
    /// Configure the cookie that carries the key of the stored session
    /// </summary>
    /// <param name="options">Cookie options</param>
    /// <param name="sessionStore">Store of the sessions</param>
    /// <param name="applicationOptions">Application options</param>
    private static void ConfigureSessionCookie(CookieAuthenticationOptions options,
                                               SignInSessionStore sessionStore,
                                               IOptions<DockerUpdateGuardOptions> applicationOptions)
    {
        options.Cookie.Name = SignInDefaults.SessionScheme;
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.SlidingExpiration = false;
        options.ExpireTimeSpan = TimeSpan.FromMinutes(applicationOptions.Value.Authentication.SessionLifetimeMinutes);
        options.SessionStore = sessionStore;
    }

    /// <summary>
    /// Configure the provider scheme: authorization code flow with PKCE
    /// </summary>
    /// <param name="options">Provider options</param>
    /// <param name="applicationOptions">Application options</param>
    private static void ConfigureProvider(OpenIdConnectOptions options, IOptions<DockerUpdateGuardOptions> applicationOptions)
    {
        var signIn = applicationOptions.Value.Authentication;

        options.SignInScheme = SignInDefaults.SessionScheme;
        options.SignOutScheme = SignInDefaults.SessionScheme;
        options.Authority = signIn.Authority;
        options.ClientId = signIn.ClientId;
        options.ClientSecret = signIn.ClientSecret;

        // Follows the authority and never the opt-in: under https the signing keys are not fetched over http either
        options.RequireHttpsMetadata = signIn.Authority.StartsWith($"{Uri.UriSchemeHttps}{Uri.SchemeDelimiter}", StringComparison.OrdinalIgnoreCase);
        options.ResponseType = OpenIdConnectResponseType.Code;
        options.ResponseMode = OpenIdConnectResponseMode.Query;
        options.UsePkce = true;
        options.MapInboundClaims = false;
        options.SaveTokens = false;
        options.GetClaimsFromUserInfoEndpoint = true;
        options.ClaimActions.MapUniqueJsonKey("preferred_username", "preferred_username");
        options.Scope.Clear();

        foreach (var scope in signIn.Scopes)
        {
            options.Scope.Add(scope);
        }

        options.CorrelationCookie.SameSite = SameSiteMode.Lax;
        options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.NonceCookie.SameSite = SameSiteMode.Lax;
        options.NonceCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.RemoteSignOutPath = PathString.Empty;
        options.DisableTelemetry = true;
        options.BackchannelTimeout = TimeSpan.FromSeconds(10);
        options.Events = new OpenIdConnectEvents
                         {
                             OnTokenValidated = KeepIdTokenAsync,
                             OnTicketReceived = ReplaceSessionAsync,
                             OnRemoteFailure = ShowErrorAsync,
                             OnRedirectToIdentityProviderForSignOut = SetSignOutHintAsync,
                             OnSignedOutCallbackRedirect = ShowSignedOutAsync,
                         };
    }

    /// <summary>
    /// Load the provider's metadata with the check of its endpoints
    /// </summary>
    /// <param name="options">Provider options, after the platform's post-configuration</param>
    private static void ConfigureMetadata(OpenIdConnectOptions options)
    {
        var retriever = new HttpDocumentRetriever(options.Backchannel)
                        {
                            RequireHttps = options.RequireHttpsMetadata,
                        };

        options.ConfigurationManager = new ConfigurationManager<OpenIdConnectConfiguration>(options.MetadataAddress!,
                                                                                            new OpenIdConnectConfigurationRetriever(),
                                                                                            retriever,
                                                                                            new ProviderMetadataValidator(options.RequireHttpsMetadata))
                                       {
                                           RefreshInterval = options.RefreshInterval,
                                           AutomaticRefreshInterval = options.AutomaticRefreshInterval,
                                       };
    }

    /// <summary>
    /// Keep the ID token with the session, the only token the sign-out needs, and note whether it grants the role for container actions
    /// </summary>
    /// <param name="context">Validated token</param>
    /// <returns>Completed task</returns>
    private static Task KeepIdTokenAsync(TokenValidatedContext context)
    {
        context.Properties!.StoreTokens([
                                            new AuthenticationToken
                                            {
                                                Name = OpenIdConnectParameterNames.IdToken,
                                                Value = context.TokenEndpointResponse!.IdToken,
                                            }
                                        ]);

        // Only the ID token's claims are present here; the item is always written, so nothing the sign-in carried along counts
        var isGranted = ContainerActionRole.IsGranted(context.Principal!.Claims, GetSignInOptions(context.HttpContext));

        context.Properties!.Items[ContainerActionRole.GrantedProperty] = isGranted ? bool.TrueString : null;

        return Task.CompletedTask;
    }

    /// <summary>
    /// End a former session of the browser and reduce the user before the new session is stored
    /// </summary>
    /// <param name="context">Received ticket</param>
    /// <returns>Task</returns>
    private static async Task ReplaceSessionAsync(TicketReceivedContext context)
    {
        var httpContext = context.HttpContext;

        try
        {
            await httpContext.AuthenticateAsync(SignInDefaults.SessionScheme)
                             .ConfigureAwait(false);

            // Without the former session its pages would go on
            if (SignInSessionStore.IsUnreadable(httpContext))
            {
                RedirectToError(context);

                return;
            }

            // Otherwise the new user would be written into the former session
            await httpContext.SignOutAsync(SignInDefaults.SessionScheme)
                             .ConfigureAwait(false);
        }
        catch (Exception) when (httpContext.RequestAborted.IsCancellationRequested == false)
        {
            // The store has logged the failure
            RedirectToError(context);

            return;
        }

        context.Principal = SignInPrincipal.Create(context.Principal!);

        context.Properties!.Items.TryGetValue(ContainerActionRole.GrantedProperty, out var granted);
        context.Properties.Items.Remove(ContainerActionRole.GrantedProperty);

        if (granted == bool.TrueString)
        {
            ContainerActionRole.Attach(context.Principal, GetSignInOptions(httpContext));
        }

        // The session's lifetime is the cookie's, not the one of the sign-in attempt
        context.Properties.IssuedUtc = null;
        context.Properties.ExpiresUtc = null;
    }

    /// <summary>
    /// Read the sign-in settings of the running application
    /// </summary>
    /// <param name="httpContext">Request</param>
    /// <returns>Sign-in settings</returns>
    private static SignInOptions GetSignInOptions(HttpContext httpContext)
    {
        return httpContext.RequestServices
                          .GetRequiredService<IOptions<DockerUpdateGuardOptions>>()
                          .Value
                          .Authentication;
    }

    /// <summary>
    /// Answer a ticket with the error page instead of a session
    /// </summary>
    /// <param name="context">Received ticket</param>
    private static void RedirectToError(TicketReceivedContext context)
    {
        context.Response.Redirect("/error");
        context.HandleResponse();
    }

    /// <summary>
    /// Log a failed sign-in and show the error page without detail
    /// </summary>
    /// <param name="context">Failure</param>
    /// <returns>Completed task</returns>
    private static Task ShowErrorAsync(RemoteFailureContext context)
    {
        context.HttpContext
               .RequestServices
               .GetRequiredService<ILogger<SignInHandler>>()
               .SignInFailed(context.Failure);
        context.Response.Redirect("/error");
        context.HandleResponse();

        return Task.CompletedTask;
    }

    /// <summary>
    /// End the sign-out on its own page, whatever state the provider's callback carries
    /// </summary>
    /// <param name="context">Callback after the sign-out</param>
    /// <returns>Completed task</returns>
    private static Task ShowSignedOutAsync(RemoteSignOutContext context)
    {
        context.Response.Redirect(SignInDefaults.SignedOutPath);
        context.HandleResponse();

        return Task.CompletedTask;
    }

    /// <summary>
    /// Send the ID token to the end-session page only when it fits and travels encrypted like the rest, else the client id
    /// </summary>
    /// <param name="context">Redirect to the end-session page</param>
    /// <returns>Completed task</returns>
    private static Task SetSignOutHintAsync(RedirectContext context)
    {
        var idToken = context.Properties.GetParameter<string>(OpenIdConnectParameterNames.IdToken);
        var endpoint = context.ProtocolMessage.IssuerAddress;

        // The handler writes an address that is not well-formed to the log
        var isSafeEndpoint = Uri.IsWellFormedUriString(endpoint, UriKind.Absolute)
                             && (context.Options.RequireHttpsMetadata == false
                                 || endpoint.StartsWith($"{Uri.UriSchemeHttps}{Uri.SchemeDelimiter}", StringComparison.OrdinalIgnoreCase));

        if (isSafeEndpoint && idToken?.Length <= MaximumIdTokenHintLength)
        {
            context.ProtocolMessage.IdTokenHint = idToken;
        }
        else
        {
            context.ProtocolMessage.IdTokenHint = null;
            context.ProtocolMessage.ClientId = context.Options.ClientId;
        }

        return Task.CompletedTask;
    }

    #endregion // Methods
}