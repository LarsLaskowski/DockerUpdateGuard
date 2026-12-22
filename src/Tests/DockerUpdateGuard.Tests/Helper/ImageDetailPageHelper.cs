using System.Text.RegularExpressions;

using AngleSharp.Dom;

using Bunit;

using DockerUpdateGuard.Components.Common;
using DockerUpdateGuard.Images.Interfaces;
using DockerUpdateGuard.Tests.Data;
using DockerUpdateGuard.UI;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using NSubstitute;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Test data and queries shared by the render tests of the My Image and Observed Image detail pages
/// </summary>
internal static class ImageDetailPageHelper
{
    #region Constants

    /// <summary>
    /// Reference of the image of the tests
    /// </summary>
    public const string ImageReference = "docker.io/company/api:1.0.0";

    /// <summary>
    /// Scan message whose second line reports a timed out image configuration lookup
    /// </summary>
    public const string RegistryTimeoutMessage = "Tag metadata lookup failed\nReading the image configuration of 'docker.io/library/app:latest' timed out after 30 seconds while fetching the manifest (DockerUpdateGuard:DockerHub:RequestTimeoutSeconds)";

    /// <summary>
    /// Guidance shown for a timed out image configuration lookup
    /// </summary>
    public const string RegistryTimeoutGuidance = "Increase DockerUpdateGuard:DockerHub:RequestTimeoutSeconds (applies after a restart) or check the connection to the registry and its token service.";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Start of the latest scan of the tests
    /// </summary>
    public static readonly DateTimeOffset LatestScanStartedAtUtc = new(2026, 3, 5, 12, 0, 0, TimeSpan.Zero);

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Collapse the white space of a text
    /// </summary>
    /// <param name="text">Text</param>
    /// <returns>Text with single spaces</returns>
    public static string Normalize(string text)
    {
        return Regex.Replace(text, @"\s+", " ", RegexOptions.None, TimeSpan.FromSeconds(1)).Trim();
    }

    /// <summary>
    /// Create a detail of an image scanned successfully at a fixed time, without optional values
    /// </summary>
    /// <param name="isOwnImage">Whether the image is an own image</param>
    /// <returns>Detail</returns>
    public static ObservedImageDetailViewData CreateDetail(bool isOwnImage)
    {
        return new ObservedImageDetailViewData
               {
                   Id = Guid.NewGuid(),
                   ImageVersionId = Guid.NewGuid(),
                   Name = "Company API",
                   ImageReference = ImageReference,
                   IsOwnImage = isOwnImage,
                   LatestScanStatus = "Succeeded",
                   LatestScanStartedAtUtc = LatestScanStartedAtUtc,
                   VulnerabilityAssessment = new VulnerabilityAssessmentViewData
                                             {
                                                 Status = "No findings",
                                             },
               };
    }

    /// <summary>
    /// Create a vulnerability assessment with findings, checked at a fixed time
    /// </summary>
    /// <returns>Assessment</returns>
    public static VulnerabilityAssessmentViewData CreateAssessment()
    {
        return new VulnerabilityAssessmentViewData
               {
                   Status = "Findings detected",
                   Source = "Trivy",
                   ActiveFindingCount = 6,
                   FixableFindingCount = 4,
                   CheckedAtUtc = new DateTimeOffset(2026, 3, 14, 10, 30, 0, TimeSpan.Zero),
                   SeveritySummary = new VulnerabilitySeveritySummaryViewData
                                     {
                                         CriticalCount = 1,
                                         HighCount = 2,
                                     },
               };
    }

    /// <summary>
    /// Create a detail with a value in every optional field and in every list
    /// </summary>
    /// <param name="isOwnImage">Whether the image is an own image</param>
    /// <returns>Detail</returns>
    public static ObservedImageDetailViewData CreateFullDetail(bool isOwnImage)
    {
        var detail = CreateDetail(isOwnImage);

        detail.Description = "Public API of the company";
        detail.LatestScanMessage = "Scan finished with warnings";
        detail.BaseRuntimeAlertSummary = "The base runtime is outdated";
        detail.BaseRuntimeAlertDetails = "Rebuild the image";
        detail.ActiveBaseImageVulnerabilityFindingCount = 2;
        detail.BaseImageVulnerabilitySummary = "2 base image findings";
        detail.VulnerabilityAssessment = CreateAssessment();
        detail.LinkedRuntimeContainers = [
                                             new LinkedRuntimeContainerViewData
                                             {
                                                 DockerInstanceId = Guid.Parse("11111111-2222-3333-4444-555555555555"),
                                                 ContainerId = "abc123",
                                                 ContainerName = "api",
                                                 DockerInstanceName = "Production",
                                                 RuntimeStatus = "Running",
                                                 ImageReference = $"{ImageReference}@sha256:0123456789abcdef",
                                                 RecordedAtUtc = new DateTimeOffset(2026, 11, 23, 21, 27, 0, TimeSpan.Zero),
                                             },
                                         ];
        detail.UpdateFindings = [
                                    new UpdateFindingViewData
                                    {
                                        Type = "Tag recommendation",
                                        Summary = "Alternative tags are available",
                                        IsActive = true,
                                    },
                                ];
        detail.VulnerabilityFindings = [
                                           new VulnerabilityFindingViewData
                                           {
                                               AdvisoryId = "CVE-2026-0001",
                                               Title = "Test finding",
                                               Severity = "High",
                                               IsActive = true,
                                           },
                                       ];
        detail.BaseImages = [
                                new BaseImageRelationshipData
                                {
                                    Depth = 1,
                                    ImageReference = "docker.io/library/alpine:3.20",
                                    SourceReference = ImageReference,
                                },
                            ];
        detail.ScanHistory = [
                                 new ScanHistoryItemData
                                 {
                                     Type = "ObservedImage",
                                     Status = "Failed",
                                     TriggerSource = "Manual",
                                     StartedAtUtc = LatestScanStartedAtUtc,
                                     ErrorMessage = "Registry unreachable",
                                 },
                             ];

        return detail;
    }

    /// <summary>
    /// Register the services of an image page, with the rescan services when given
    /// </summary>
    /// <param name="testContext">Test context</param>
    /// <param name="viewService">View service</param>
    /// <param name="enrichmentService">Vulnerability enrichment service; null registers none</param>
    /// <param name="controlLogger">Logger of the rescan control; null registers none</param>
    public static void RegisterServices(BunitContext testContext,
                                        IApplicationViewService viewService,
                                        IVulnerabilityEnrichmentService? enrichmentService,
                                        TestLogger<VulnerabilityRescanControl>? controlLogger)
    {
        testContext.Services.AddSingleton(viewService);

        if (enrichmentService is not null)
        {
            testContext.Services.AddSingleton(enrichmentService);
        }

        if (controlLogger is not null)
        {
            testContext.Services.AddSingleton<ILogger<VulnerabilityRescanControl>>(controlLogger);
        }
    }

    /// <summary>
    /// Read the titles of the panels of a column
    /// </summary>
    /// <typeparam name="TComponent">Page type</typeparam>
    /// <param name="page">Rendered page</param>
    /// <param name="columnClass">CSS class of the column</param>
    /// <returns>Panel titles in order</returns>
    public static List<string> GetPanelTitles<TComponent>(IRenderedComponent<TComponent> page, string columnClass)
        where TComponent : IComponent
    {
        return [
                   .. page.FindAll($".{columnClass} > section.dug-panel")
                          .Select(panel => panel.QuerySelector(".dug-panel__title")?.TextContent.Trim() ?? string.Empty)
               ];
    }

    /// <summary>
    /// Find the panel of the main column with a title
    /// </summary>
    /// <typeparam name="TComponent">Page type</typeparam>
    /// <param name="page">Rendered page</param>
    /// <param name="title">Panel title</param>
    /// <returns>Panel element</returns>
    public static IElement FindPanel<TComponent>(IRenderedComponent<TComponent> page, string title)
        where TComponent : IComponent
    {
        return page.FindAll("section.dug-panel")
                   .Single(panel => panel.QuerySelector(".dug-panel__title")?.TextContent.Trim() == title);
    }

    /// <summary>
    /// Read the entries of the details panel
    /// </summary>
    /// <typeparam name="TComponent">Page type</typeparam>
    /// <param name="page">Rendered page</param>
    /// <returns>Label and value element of each entry, in order</returns>
    public static List<(string Label, IElement Value)> GetEntries<TComponent>(IRenderedComponent<TComponent> page)
        where TComponent : IComponent
    {
        return [
                   .. page.FindAll(".dug-detail__aside dl .dug-detail-list__entry")
                          .Select(entry => (Label: entry.QuerySelector("dt")?.TextContent.Trim() ?? string.Empty, Value: entry.QuerySelector("dd") ?? entry))
               ];
    }

    /// <summary>
    /// Find the entry of the details panel with a label
    /// </summary>
    /// <typeparam name="TComponent">Page type</typeparam>
    /// <param name="page">Rendered page</param>
    /// <param name="label">Entry label</param>
    /// <returns>Value element of the entry</returns>
    public static IElement GetEntry<TComponent>(IRenderedComponent<TComponent> page, string label)
        where TComponent : IComponent
    {
        return GetEntries(page).Single(entry => entry.Label == label).Value;
    }

    /// <summary>
    /// Read the message lines below the latest scan of the details panel
    /// </summary>
    /// <typeparam name="TComponent">Page type</typeparam>
    /// <param name="page">Rendered page</param>
    /// <returns>Texts of the lines, in order</returns>
    public static List<string> GetLatestScanTexts<TComponent>(IRenderedComponent<TComponent> page)
        where TComponent : IComponent
    {
        return [
                   .. GetEntry(page, "Latest scan").QuerySelectorAll(".dug-message-text")
                                                   .Select(element => element.TextContent.Trim())
               ];
    }

    /// <summary>
    /// Create a detail whose latest scan reports a timed out image configuration lookup
    /// </summary>
    /// <param name="isOwnImage">Whether the image is an own image</param>
    /// <returns>Detail</returns>
    public static ObservedImageDetailViewData CreateRegistryTimeoutDetail(bool isOwnImage)
    {
        var detail = CreateDetail(isOwnImage);

        detail.LatestScanMessage = RegistryTimeoutMessage;

        return detail;
    }

    /// <summary>
    /// Assert the guidance follows the scan message of <see cref="CreateRegistryTimeoutDetail"/> directly, once
    /// </summary>
    /// <typeparam name="TComponent">Page type</typeparam>
    /// <param name="page">Rendered page</param>
    public static void AssertRegistryTimeoutGuidance<TComponent>(IRenderedComponent<TComponent> page)
        where TComponent : IComponent
    {
        Assert.AreSequenceEqual([RegistryTimeoutMessage, RegistryTimeoutGuidance], GetLatestScanTexts(page), "The guidance must follow the scan message directly, once");
    }

    /// <summary>
    /// Find the button with the given text
    /// </summary>
    /// <typeparam name="TComponent">Page type</typeparam>
    /// <param name="page">Rendered page</param>
    /// <param name="text">Button text</param>
    /// <returns>Button</returns>
    public static IElement FindButton<TComponent>(IRenderedComponent<TComponent> page, string text)
        where TComponent : IComponent
    {
        return page.FindAll("button")
                   .Single(button => button.TextContent.Trim() == text);
    }

    /// <summary>
    /// Read the chips of an element as text and tone name
    /// </summary>
    /// <param name="root">Element to search</param>
    /// <returns>Chip texts with their tone names, comma separated</returns>
    public static string DescribeChips(IParentNode root)
    {
        return string.Join(",",
                           root.QuerySelectorAll(".dug-chip")
                               .Select(chip => $"{chip.TextContent.Trim()}:{chip.ClassList.First(name => name.StartsWith("dug-chip--", StringComparison.Ordinal))["dug-chip--".Length..]}"));
    }

    #endregion // Methods
}