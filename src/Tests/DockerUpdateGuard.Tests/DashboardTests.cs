using System.Reflection;

using DockerUpdateGuard.Components.Pages;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="Dashboard"/>
/// </summary>
[TestClass]
public class DashboardTests
{
    #region Fields

    /// <summary>
    /// Non-public dashboard route resolver
    /// </summary>
    private static readonly MethodInfo _getMetricNavigationTargetMethod = typeof(Dashboard).GetMethod("GetMetricNavigationTarget",
                                                                                                      BindingFlags.NonPublic | BindingFlags.Static)
                                                                              ?? throw new InvalidOperationException("The dashboard page must expose the non-public GetMetricNavigationTarget method for inventory-cell navigation");

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Verify dashboard inventory cells point to the expected overview routes
    /// </summary>
    /// <param name="metricLabel">Metric label</param>
    /// <param name="expectedRoute">Expected route</param>
    [TestMethod]
    [DataRow("My Images", "/my-images")]
    [DataRow("Observed Images", "/observed-images")]
    [DataRow("Docker Instances", "/docker-instances")]
    [DataRow("Runtime Containers", "/runtime-containers")]
    [DataRow("Base Images", "/base-images")]
    [TestCategory("AC7")]
    public void DashboardGetMetricNavigationTargetKnownMetricReturnsExpectedRoute(string metricLabel, string expectedRoute)
    {
        var route = _getMetricNavigationTargetMethod.Invoke(null, [metricLabel]) as string;

        Assert.AreEqual(expectedRoute,
                        route,
                        $"The dashboard inventory cell '{metricLabel}' must navigate to '{expectedRoute}'");
    }

    /// <summary>
    /// Verify an unknown dashboard metric label is rejected
    /// </summary>
    [TestMethod]
    [TestCategory("AC7")]
    public void DashboardGetMetricNavigationTargetUnknownMetricThrowsArgumentOutOfRange()
    {
        var exception = Assert.ThrowsExactly<TargetInvocationException>(() => _getMetricNavigationTargetMethod.Invoke(null, ["Unknown"]),
                                                                        "An unknown metric label must make the route resolver throw");

        Assert.IsInstanceOfType<ArgumentOutOfRangeException>(exception.InnerException, "The resolver must reject an unknown metric label with an ArgumentOutOfRangeException");
    }

    #endregion // Methods
}