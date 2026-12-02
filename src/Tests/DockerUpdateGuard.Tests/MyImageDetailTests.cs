using Bunit;

using DockerUpdateGuard.Components.Pages;
using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.Tests.Helper;
using DockerUpdateGuard.UI;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using MudBlazor;

using NSubstitute;

namespace DockerUpdateGuard.Tests;

/// <summary>
/// Tests for <see cref="MyImageDetail"/>
/// </summary>
[TestClass]
public class MyImageDetailTests
{
    #region Methods

    /// <summary>
    /// Verify the vulnerability assessment card shows the fixable finding count and the update-finding hint chip
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task MyImageDetailWithFixableFindingsShowsFixableSummaryAndUpdateHint()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var observedImageId = Guid.NewGuid();
            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetObservedImageDetailAsync(observedImageId, Arg.Any<CancellationToken>())
                       .Returns(new ObservedImageDetailViewData
                                {
                                    Id = observedImageId,
                                    Name = "Company API",
                                    ImageReference = "docker.io/company/api:1.0.0",
                                    VulnerabilityAssessment = new VulnerabilityAssessmentViewData
                                                              {
                                                                  Status = "Findings detected",
                                                                  ActiveFindingCount = 2,
                                                                  FixableFindingCount = 1,
                                                              },
                                    UpdateFindings = [
                                                         new UpdateFindingViewData
                                                         {
                                                             Type = "Tag recommendation",
                                                             Summary = "Alternative tags are available",
                                                             IsActive = true,
                                                         }
                                                     ],
                                });

            testContext.Services.AddSingleton(viewService);

            var component = testContext.Render<MyImageDetail>(parameters => parameters.Add(page => page.ObservedImageId, observedImageId));

            Assert.Contains("1 of 2 findings can be fixed by updating this image",
                            ImageDetailPageHelper.GetEntry(component, "Vulnerabilities").TextContent,
                            "The vulnerabilities entry must show the fixable finding count");
            Assert.AreEqual("Updating may resolve up to 1 of 2 active findings:info",
                            ImageDetailPageHelper.DescribeChips(ImageDetailPageHelper.FindPanel(component, "Update findings")),
                            "The update findings panel must show the fixable update hint as an info chip");
        }
    }

    /// <summary>
    /// Verify the update-finding hint chip is hidden when no active finding has a fix available
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    public async Task MyImageDetailWithoutFixableFindingsHidesUpdateHint()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var observedImageId = Guid.NewGuid();
            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetObservedImageDetailAsync(observedImageId, Arg.Any<CancellationToken>())
                       .Returns(new ObservedImageDetailViewData
                                {
                                    Id = observedImageId,
                                    Name = "Company API",
                                    ImageReference = "docker.io/company/api:1.0.0",
                                    VulnerabilityAssessment = new VulnerabilityAssessmentViewData
                                                              {
                                                                  Status = "No findings",
                                                                  ActiveFindingCount = 0,
                                                                  FixableFindingCount = 0,
                                                              },
                                    UpdateFindings = [
                                                         new UpdateFindingViewData
                                                         {
                                                             Type = "Tag recommendation",
                                                             Summary = "Alternative tags are available",
                                                             IsActive = true,
                                                         }
                                                     ],
                                });

            testContext.Services.AddSingleton(viewService);

            var component = testContext.Render<MyImageDetail>(parameters => parameters.Add(page => page.ObservedImageId, observedImageId));

            Assert.DoesNotContain("summary-remediation",
                                  component.Markup,
                                  "The remediation line must be hidden when there are no active findings");
            Assert.DoesNotContain("Updating may resolve",
                                  component.Markup,
                                  "The update findings hint chip must be hidden when no active finding has a fix available");
        }
    }

    /// <summary>
    /// Verify the linked container observation time and the scan history times are shown in UTC
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task MyImageDetailWithLinkedContainerRendersTimestampsInUtcAsync()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var observedImageId = Guid.NewGuid();
            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetObservedImageDetailAsync(observedImageId, Arg.Any<CancellationToken>())
                       .Returns(new ObservedImageDetailViewData
                                {
                                    Id = observedImageId,
                                    Name = "Company API",
                                    ImageReference = "docker.io/company/api:1.0.0",
                                    LinkedRuntimeContainers = [
                                                                  new LinkedRuntimeContainerViewData
                                                                  {
                                                                      DockerInstanceId = Guid.NewGuid(),
                                                                      ContainerId = "abc",
                                                                      ContainerName = "api",
                                                                      RecordedAtUtc = new DateTimeOffset(2026, 11, 23, 23, 27, 0, TimeSpan.FromHours(2)),
                                                                  },
                                                              ],
                                    ScanHistory = [
                                                      new ScanHistoryItemData
                                                      {
                                                          Type = "Registry",
                                                          Status = "Succeeded",
                                                          StartedAtUtc = new DateTimeOffset(2026, 11, 23, 10, 5, 0, TimeSpan.FromHours(2)),
                                                          CompletedAtUtc = new DateTimeOffset(2026, 11, 23, 10, 9, 0, TimeSpan.FromHours(2)),
                                                      },
                                                      new ScanHistoryItemData
                                                      {
                                                          Type = "Registry",
                                                          Status = "Running",
                                                          StartedAtUtc = new DateTimeOffset(2026, 11, 22, 1, 30, 0, TimeSpan.Zero),
                                                      },
                                                  ],
                                });

            testContext.Services.AddSingleton(viewService);

            var component = testContext.Render<MyImageDetail>(parameters => parameters.Add(page => page.ObservedImageId, observedImageId));
            var started = ImageDetailPageHelper.FindPanel(component, "Scan history")
                                               .QuerySelectorAll("td[data-label='Started']")
                                               .Select(cell => cell.TextContent.Trim())
                                               .ToList();

            Assert.AreEqual("2026-11-23 21:27 UTC",
                            ImageDetailPageHelper.FindPanel(component, "Running containers").QuerySelector("td[data-label='Container'] .table-secondary")?.TextContent.Trim(),
                            "The linked container observation time must be shown in UTC");
            Assert.AreSequenceEqual(["2026-11-23 08:05 UTC", "2026-11-22 01:30 UTC"], started, "The scan starts must be shown in UTC and a UTC start must keep its wall-clock time");
            Assert.IsEmpty(ImageDetailPageHelper.FindPanel(component, "Scan history").QuerySelectorAll("td[data-label='Completed']"), "The scan history must no longer show the completion time");
        }
    }

    /// <summary>
    /// Verify an unknown identifier shows the not-found panel with a link back to the list instead of the skeleton
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task MyImageDetailUnknownIdShowsNotFoundPanel()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var id = Guid.NewGuid();
            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetObservedImageDetailAsync(id, Arg.Any<CancellationToken>())
                       .Returns(Task.FromResult<ObservedImageDetailViewData?>(null));

            testContext.Services.AddSingleton(viewService);

            var page = testContext.Render<MyImageDetail>(parameters => parameters.Add(component => component.ObservedImageId, id));

            await DetailPageAssert.AssertNotFoundAsync(page, "This image does not exist.", "Back to My Images", "/my-images").ConfigureAwait(false);
            DetailPageAssert.AssertGenericHeader(page, "My Image Details", "My Images", "/my-images");
        }
    }

    /// <summary>
    /// Verify a failed load shows the fixed reason instead of the exception text, shows no skeleton and logs the exception once
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task MyImageDetailLoadFailureShowsFixedErrorAndLogs()
    {
        var exception = new InvalidOperationException("secret text");
        var logger = new TestLogger<MyImageDetail>();
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var id = Guid.NewGuid();
            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetObservedImageDetailAsync(id, Arg.Any<CancellationToken>())
                       .Returns(Task.FromException<ObservedImageDetailViewData?>(exception));

            testContext.Services.AddSingleton(viewService);
            testContext.Services.AddSingleton<ILogger<MyImageDetail>>(logger);

            var page = testContext.Render<MyImageDetail>(parameters => parameters.Add(component => component.ObservedImageId, id));

            await DetailPageAssert.AssertLoadErrorAsync(page, "Loading the image failed: unexpected error", "secret text").ConfigureAwait(false);
            DetailPageAssert.AssertGenericHeader(page, "My Image Details", "My Images", "/my-images");
            DetailPageAssert.AssertLoadLoggedOnce(logger, "LoadMyImageDetail", exception);
        }
    }

    /// <summary>
    /// Verify a pending load shows the skeleton only, and the loaded detail replaces it
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC3")]
    public async Task MyImageDetailPendingLoadShowsSkeletonOnly()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var id = Guid.NewGuid();
            var pending = new TaskCompletionSource<ObservedImageDetailViewData?>();
            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetObservedImageDetailAsync(id, Arg.Any<CancellationToken>())
                       .Returns(pending.Task);

            testContext.Services.AddSingleton(viewService);

            var page = testContext.Render<MyImageDetail>(parameters => parameters.Add(component => component.ObservedImageId, id));

            DetailPageAssert.AssertDetailSkeleton(page);

            pending.SetResult(new ObservedImageDetailViewData
                              {
                                  Id = id,
                                  Name = "Company API",
                                  ImageReference = "docker.io/company/api:1.0.0"
                              });

            await DetailPageAssert.AssertLoadedAsync(page, "Company API", "This image does not exist.").ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Verify a route change while the new load is pending shows the skeleton only and none of the previous record
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC1")]
    public async Task MyImageDetailRouteChangeWhileLoadPendingShowsSkeleton()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var firstId = Guid.NewGuid();
            var secondId = Guid.NewGuid();
            var pending = new TaskCompletionSource<ObservedImageDetailViewData?>();
            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetObservedImageDetailAsync(firstId, Arg.Any<CancellationToken>())
                       .Returns(CreateLoadDetail(firstId, "Company API"));
            viewService.GetObservedImageDetailAsync(secondId, Arg.Any<CancellationToken>())
                       .Returns(pending.Task);

            testContext.Services.AddSingleton(viewService);

            var page = testContext.Render<MyImageDetail>(parameters => parameters.Add(component => component.ObservedImageId, firstId));

            await DetailPageAssert.AssertLoadedAsync(page, "Company API", "This image does not exist.").ConfigureAwait(false);

            page.Render(parameters => parameters.Add(component => component.ObservedImageId, secondId));

            DetailPageAssert.AssertDetailSkeleton(page);
            Assert.DoesNotContain("Company API", page.Markup, "The previous record must not be shown while the new load is pending");
        }
    }

    /// <summary>
    /// Verify a record of the earlier route that arrives after the route change is dropped
    /// </summary>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC2")]
    public async Task MyImageDetailLateDetailOfPreviousRouteIsDropped()
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var firstId = Guid.NewGuid();
            var secondId = Guid.NewGuid();
            var pendingFirst = new TaskCompletionSource<ObservedImageDetailViewData?>();
            var pendingSecond = new TaskCompletionSource<ObservedImageDetailViewData?>();
            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetObservedImageDetailAsync(firstId, Arg.Any<CancellationToken>())
                       .Returns(pendingFirst.Task);
            viewService.GetObservedImageDetailAsync(secondId, Arg.Any<CancellationToken>())
                       .Returns(pendingSecond.Task);

            testContext.Services.AddSingleton(viewService);

            var page = testContext.Render<MyImageDetail>(parameters => parameters.Add(component => component.ObservedImageId, firstId));

            page.Render(parameters => parameters.Add(component => component.ObservedImageId, secondId));
            pendingFirst.SetResult(CreateLoadDetail(firstId, "Company API"));

            await DetailPageAssert.SettleAsync(page).ConfigureAwait(false);

            DetailPageAssert.AssertDetailSkeleton(page);
            Assert.DoesNotContain("Company API", page.Markup, "The late record of the earlier route must not be shown");

            pendingSecond.SetResult(CreateLoadDetail(secondId, "Company Web"));

            await DetailPageAssert.AssertLoadedAsync(page, "Company Web", "This image does not exist.").ConfigureAwait(false);

            Assert.DoesNotContain("Company API", page.Markup, "The shown record must stay the one of the current route");
        }
    }

    /// <summary>
    /// Verify the header, the latest scan entry and the scan history show the scan status as an indicator of its tone
    /// </summary>
    /// <param name="status">Scan status</param>
    /// <param name="expectedToneClass">Expected indicator tone class</param>
    /// <returns>Task</returns>
    [TestMethod]
    [TestCategory("AC4")]
    [DataRow("Succeeded", "dug-status--success")]
    [DataRow("Partial", "dug-status--warning")]
    public async Task MyImageDetailScanStatusIndicatorsShowStatusToneAsync(string status, string expectedToneClass)
    {
        var testContext = BlazorTestContextFactory.Create();

        await using (testContext)
        {
            var id = Guid.NewGuid();
            var viewService = Substitute.For<IApplicationViewService>();

            viewService.GetObservedImageDetailAsync(id, Arg.Any<CancellationToken>())
                       .Returns(new ObservedImageDetailViewData
                                {
                                    Id = id,
                                    Name = "Company API",
                                    ImageReference = "docker.io/company/api:1.0.0",
                                    LatestScanStatus = status,
                                    ScanHistory = [
                                                      new ScanHistoryItemData
                                                      {
                                                          Type = "Registry",
                                                          Status = status,
                                                          StartedAtUtc = DateTimeOffset.UtcNow,
                                                      }
                                                  ],
                                });

            testContext.Services.AddSingleton(viewService);

            var page = testContext.Render<MyImageDetail>(parameters => parameters.Add(component => component.ObservedImageId, id));

            await ScanStatusChipAssert.AssertChipAsync(page, root => root.FindAll(".dug-page-header__description .dug-status"), status, expectedToneClass).ConfigureAwait(false);
            await ScanStatusChipAssert.AssertChipAsync(page, root => root.FindAll(".dug-detail__aside .dug-status"), status, expectedToneClass).ConfigureAwait(false);
            await ScanStatusChipAssert.AssertChipAsync(page, root => root.FindAll("section.dug-panel td[data-label='Status'] .dug-status"), status, expectedToneClass).ConfigureAwait(false);

            Assert.IsEmpty(page.FindAll(".mud-chip"), "The scan status must not be a MudBlazor chip");
        }
    }

    /// <summary>
    /// Create a detail for the load tests
    /// </summary>
    /// <param name="id">Identifier</param>
    /// <param name="name">Name</param>
    /// <returns>Detail</returns>
    private static ObservedImageDetailViewData CreateLoadDetail(Guid id, string name)
    {
        return new ObservedImageDetailViewData
               {
                   Id = id,
                   Name = name,
                   ImageReference = "docker.io/company/api:1.0.0",
               };
    }

    #endregion // Methods
}