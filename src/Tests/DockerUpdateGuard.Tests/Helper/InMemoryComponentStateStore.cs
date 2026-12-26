using Bunit;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Carries the persisted component state of one page to another, whatever keys the components use
/// </summary>
internal sealed class InMemoryComponentStateStore : IPersistentComponentStateStore
{
    #region Fields

    /// <summary>
    /// Persisted entries
    /// </summary>
    private Dictionary<string, byte[]> _entries = [];

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Persist the state of every component of a page, as at the end of a prerender or when a running page is paused
    /// </summary>
    /// <param name="testContext">Context of the page</param>
    /// <returns>Task</returns>
    public Task PersistFromAsync(BunitContext testContext)
    {
        var manager = testContext.Services.GetRequiredService<ComponentStatePersistenceManager>();

        return testContext.Renderer.Dispatcher.InvokeAsync(() => manager.PersistStateAsync(this, testContext.Renderer));
    }

    /// <summary>
    /// Hand the state to a page whose components are not rendered yet
    /// </summary>
    /// <param name="testContext">Context of the page</param>
    /// <returns>Task</returns>
    public Task RestoreIntoAsync(BunitContext testContext)
    {
        return testContext.Services.GetRequiredService<ComponentStatePersistenceManager>().RestoreStateAsync(this);
    }

    #endregion // Methods

    #region IPersistentComponentStateStore

    /// <inheritdoc/>
    public Task<IDictionary<string, byte[]>> GetPersistedStateAsync()
    {
        // The page takes its entries out of the dictionary it gets
        return Task.FromResult<IDictionary<string, byte[]>>(_entries.ToDictionary());
    }

    /// <inheritdoc/>
    public Task PersistStateAsync(IReadOnlyDictionary<string, byte[]> state)
    {
        _entries = state.ToDictionary();

        return Task.CompletedTask;
    }

    #endregion // IPersistentComponentStateStore
}