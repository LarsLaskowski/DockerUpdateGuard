using System.Reflection;

using Bunit;

using DockerUpdateGuard.Components.Pages;
using DockerUpdateGuard.Configuration;
using DockerUpdateGuard.Images.Interfaces;
using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.UI;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using NSubstitute;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="MyImages"/>
/// </summary>
[TestClass]
public class MyImagesTests
{
    #region Fields

    /// <summary>
    /// Non-public section-title builder
    /// </summary>
    private static readonly MethodInfo _getSectionTitleMethod = typeof(MyImages).GetMethod("GetSectionTitle", BindingFlags.NonPublic | BindingFlags.Static)
                                                                    ?? throw new InvalidOperationException("MyImages must expose the non-public static GetSectionTitle method");

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Verify the section title is the trimmed Docker Hub user name when one is configured
    /// </summary>
    /// <param name="userName">Configured user name</param>
    [TestMethod]
    [TestCategory("AC1")]
    [DataRow("myuser")]
    [DataRow("  myuser  ")]
    public void MyImagesGetSectionTitleWithUserNameReturnsTrimmedUserName(string userName)
    {
        var title = (string)_getSectionTitleMethod.Invoke(null, [userName])!;

        Assert.AreEqual("myuser",
                        title,
                        "Section title must be the trimmed Docker Hub user name");
    }

    /// <summary>
    /// Verify the section title omits parentheses when no user name is configured
    /// </summary>
    /// <param name="userName">Null or blank user name</param>
    [TestMethod]
    [TestCategory("AC1")]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    public void MyImagesGetSectionTitleWithoutUserNameReturnsFallback(string? userName)
    {
        var title = (string)_getSectionTitleMethod.Invoke(null, [userName])!;

        Assert.AreEqual("Images from Docker account",
                        title,
                        "Section title must be the fallback when no user name is set");
    }

    /// <summary>
    /// Verify a failed first load shows the fixed error alert in place of the skeleton and logs the failure once
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    [TestCategory("AC2")]
    public async Task MyImagesLoadFailureShowsFixedErrorAndLogs()
    {
        var exception = new InvalidOperationException("secret text");
        var logger = new TestLogger<MyImages>();
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetDiscoveryObservedImagesAsync(Arg.Any<CancellationToken>())
                       .Returns(Task.FromException<IReadOnlyList<ObservedImageListItemData>>(exception));

            testContext.Services.AddSingleton(viewService);
            testContext.Services.AddSingleton(new DashboardRefreshState());
            testContext.Services.AddSingleton(Options.Create(new DockerUpdateGuardOptions()));
            testContext.Services.AddSingleton<ILogger<MyImages>>(logger);

            var page = testContext.Render<MyImages>();

            await DetailPageAssert.AssertLoadErrorAsync(page, "Loading the images failed: unexpected error", "secret text").ConfigureAwait(false);
            DetailPageAssert.AssertLoadLoggedOnce(logger, "LoadMyImages", exception);
        }
    }

    /// <summary>
    /// Verify the list shows the latest scan status as an indicator in its tone
    /// </summary>
    /// <param name="status">Scan status</param>
    /// <param name="tone">Expected tone CSS name</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    [DataRow("Succeeded", "success")]
    [DataRow("Partial", "warning")]
    [DataRow("NotScanned", "neutral")]
    public async Task MyImagesLatestScanShowsIndicatorInToneAsync(string status, string tone)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var viewService = Substitute.For<IApplicationViewService>();
            IReadOnlyList<ObservedImageListItemData> items = [
                                                                 new()
                                                                 {
                                                                     Id = Guid.NewGuid(),
                                                                     Name = "Company API",
                                                                     ImageReference = "docker.io/company/api:1.0.0",
                                                                     LatestScanStatus = status,
                                                                 }
                                                             ];

            viewService.GetDiscoveryObservedImagesAsync(Arg.Any<CancellationToken>())
                       .Returns(Task.FromResult(items));

            testContext.Services.AddSingleton(viewService);
            testContext.Services.AddSingleton(Substitute.For<IVulnerabilityEnrichmentService>());
            testContext.Services.AddSingleton(new DashboardRefreshState());
            testContext.Services.AddSingleton(Options.Create(new DockerUpdateGuardOptions()));
            testContext.Services.AddSingleton<ILogger<MyImages>>(new TestLogger<MyImages>());

            var page = testContext.Render<MyImages>();

            await page.WaitForAssertionAsync(() => Assert.IsNotEmpty(page.FindAll("td[data-label='Latest scan']"), "The page must render the latest scan cell"),
                                             TimeSpan.FromSeconds(DetailPageAssert.WaitSeconds)).ConfigureAwait(false);

            ListPageAssert.AssertIndicator(page.Find("td[data-label='Latest scan']"), status, tone);
        }
    }

    #endregion // Methods
}