using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Http.Features;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Web server without a socket: hands requests a test builds to the complete pipeline of the application
/// </summary>
internal sealed class InMemoryServer : IServer
{
    #region Fields

    /// <summary>
    /// Runs a request through the started application
    /// </summary>
    private Func<IFeatureCollection, Task> _processAsync = _ => Task.FromException(new InvalidOperationException("The application has not been started"));

    #endregion // Fields

    #region Static methods

    /// <summary>
    /// Run a request through the application, as a web server does
    /// </summary>
    /// <typeparam name="TContext">Type of the application's request context</typeparam>
    /// <param name="application">Application</param>
    /// <param name="features">Features of the request</param>
    /// <returns>Task</returns>
    private static async Task ProcessAsync<TContext>(IHttpApplication<TContext> application, IFeatureCollection features)
        where TContext : notnull
    {
        var context = application.CreateContext(features);

        try
        {
            await application.ProcessRequestAsync(context);
        }
        catch (Exception exception)
        {
            application.DisposeContext(context, exception);

            throw;
        }

        application.DisposeContext(context, null);
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Run a request through the application until its response is complete
    /// </summary>
    /// <param name="features">Features of the request, which hold the response afterwards</param>
    /// <returns>Task</returns>
    public Task ProcessAsync(IFeatureCollection features)
    {
        return _processAsync(features);
    }

    #endregion // Methods

    #region IServer

    /// <inheritdoc/>
    public IFeatureCollection Features { get; } = new FeatureCollection();

    /// <inheritdoc/>
    public Task StartAsync<TContext>(IHttpApplication<TContext> application, CancellationToken cancellationToken)
        where TContext : notnull
    {
        _processAsync = features => ProcessAsync(application, features);

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task StopAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }

    #endregion // IServer

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        // The server holds no resources
    }

    #endregion // IDisposable
}