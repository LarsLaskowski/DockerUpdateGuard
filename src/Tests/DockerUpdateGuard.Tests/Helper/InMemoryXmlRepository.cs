using System.Collections.Concurrent;
using System.Xml.Linq;

using Microsoft.AspNetCore.DataProtection.Repositories;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Data protection key store of an application that configures none, so no test writes keys to the user's profile
/// </summary>
internal sealed class InMemoryXmlRepository : IXmlRepository
{
    #region Fields

    /// <summary>
    /// Stored keys
    /// </summary>
    private readonly ConcurrentQueue<XElement> _elements = new();

    #endregion // Fields

    #region IXmlRepository

    /// <inheritdoc/>
    public IReadOnlyCollection<XElement> GetAllElements()
    {
        return [.. _elements];
    }

    /// <inheritdoc/>
    public void StoreElement(XElement element, string friendlyName)
    {
        _elements.Enqueue(element);
    }

    #endregion // IXmlRepository
}