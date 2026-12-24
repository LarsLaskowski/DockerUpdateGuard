# Plan: Disable, enable and delete observed images, and let discovery respect it

Source: Issue #282
Tier: standard — new user-visible behavior with a migration; no security control is created, changed or removed (the app has no sign-in by design, and the new actions follow the existing ones).
Security areas touched: Database and migrations
Plan size: one state change reaches the entity and a migration, a new service, discovery, five read paths, four pages and the list layout, each with its own criteria.

## Problem / root cause

`ObservedImage.IsEnabled` is the only state, and nothing records who cleared it. `DockerHubAccountImageDiscoveryService.SynchronizeRepositoryAsync` sets it to `true` for every listed repository, no page or service offers disable or delete, and several read paths ignore the flag.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | Discovery enables every listed repository on each run | `SynchronizeRepositoryAsync`, `existingObservedImage.IsEnabled = true` | confirmed |
| 2 | Only discovery disables, so every stored `IsEnabled = false` row is a discovered one | search for writes of `IsEnabled` in `src`; a manual row changed by hand in the database is possible, the migration maps it to *Disabled by user* | confirmed |
| 3 | The live set ignores the flag | `LiveImageInventoryQueryService.GetLiveImageVersionIdsAsync` | confirmed |
| 4 | The dashboard counts ignore the flag | `ApplicationViewService.GetDashboardAsync`; the runtime warnings too, through `LoadObservedImagesAsync` | confirmed |
| 5 | The own-image base refresh and the shared base images view must still get the filter | `OwnImageBaseRefreshBackgroundService.GetIntervalAsync`, `ImageScanOrchestrator.ScanAllAsync` and `SharedBaseImageQueryService.QueryBaseImageUsageRowsAsync` filter on `IsEnabled` already, so no change is needed. `GetObservedImagesByBaseImageAsync` does not filter but has no production caller | refuted |
| 6 | Pending discovery changes are saved only at the end of the run | `SaveChangesAsync` at the end, but `ImageCatalogRepository` saves the same context whenever it creates an entry | refuted |
| 7 | `ScanRuns` and `UpdateFindings` clear their reference when the image is deleted | `ScanRunConfiguration`, `UpdateFindingConfiguration` (`SetNull`); the page *Scan History* then shows no target | confirmed |
| 8 | History of a disabled image is kept | Scan runs, update findings and relationships yes. `ScanCleanupBackgroundService` removes *inactive vulnerability findings* of image versions that are not live, an existing rule that applies here too | confirmed |
| 9 | An own image is found for a container by repository, in any state | `ApplicationViewService.LoadOwnImagesByRepositoryAsync`, `RuntimeContainerScanOrchestrator.LoadOwnRepositoryKeysAsync` | confirmed |
| 10 | Dialog and snackbar providers exist | `MainLayout.razor`; `BlazorTestContextFactory` registers the MudBlazor services | confirmed |
| 11 | MudBlazor 9.17.0 encodes a `string` snackbar and message box text | measured by Security in its plan review; AC14's encoding tests keep it so (the control is empty in the skeleton, so they run in step 6) | confirmed |
| 12 | Text widths behind the column shares | headless Chrome with the shipped Inter: `Missing from account` 125.8 px (`Missing from` 75.7), `NotScanned` 81.8, `containers` 69.7, `warning` 55.0, `Base images affected` 124.8 | confirmed |
| 13 | The shares of AC16 hold every fixed value | to verify: both rendered tables measured in headless Chrome at 961 and 1200 px, Dev, step 6; a share that does not hold is reported to the Lead. Computed from fact 12 | unverified |
| 14 | Registration on a circuit's context decides on old values once another context wrote the row | `ObservedImages` injects the scoped `IImageRegistrationService`, `RegisterAsync` loads tracked candidates; measured on SQLite with two contexts by the Devil's Advocate | confirmed |
| 15 | A list reload with new item instances disposes and recreates every row component | measured with `MudTable` 9.17.0 in bUnit by the Devil's Advocate | confirmed |

## Acceptance criteria

- AC1: An observed image stores `ObservedImageStateReason` (`None` 0, `DisabledByUser` 1, `MissingFromAccount` 2, `Ignored` 3) and an optional `StateChangedAtUtc`. `SetState` sets the reason, `IsEnabled == (reason == None)` and both timestamps; the state it already has changes nothing. Migration `Update8` maps enabled rows to `None`, disabled discovered rows to `MissingFromAccount` and other disabled rows to `DisabledByUser`.
- AC2: `DisableAsync` sets an enabled or missing image to `DisabledByUser`; on a disabled or ignored one it does nothing.
- AC3: `EnableAsync` sets a disabled or missing image to enabled and then runs one manual scan of it; on an enabled one it does nothing. On an ignored one it fails with `The image is ignored; restore it on the My Images page`.
- AC4: `DeleteAsync` on an image that is not discovered sets its active update findings inactive with a resolution time and removes the row in the same save; its scan runs stay without the reference. An unknown id is a no-op, since a deleted manual image cannot be told apart from one.
- AC5: `DeleteAsync` on a discovered image sets it to `Ignored` and keeps the row and its history; on an ignored one it does nothing.
- AC6: `RestoreAsync` sets an ignored image to enabled and runs one manual scan; on any other state it does nothing. `DisableAsync`, `EnableAsync` and `RestoreAsync` fail for an unknown id with `The observed image does not exist`.
- AC7: Registering the reference of a disabled manual image sets it to enabled with reason `None`; an ignored discovered image of that reference is not changed and does not block the registration. Every registration decides on the stored state, also when the same page registered or was rejected before and the state was changed or the image deleted since.
- AC8: Discovery follows the issue's table: a listed disabled or ignored repository gets no tag lookup, no catalog write and no change; a listed missing one is enabled again; an unlisted enabled one becomes `MissingFromAccount`; every other unlisted one stays unchanged, its update time included. The completion log (event 2096) counts disabled and ignored repositories apart from the skipped ones.
- AC9: An image the user disables or ignores while its tag lookup runs keeps that state after the discovery run.
- AC10: Images that are not enabled are missing from the live image versions, the dashboard's image counts and its own base runtime warnings, and get no scheduled scan.
- AC11: An ignored image is not in the image lists, its detail read answers null (the pages show their not-found note), and no container, affected image or runtime finding refers to it as an own image. `GetIgnoredObservedImagesAsync` lists the ignored images with name, `registry/repository` and the time, by name.
- AC12: `/observed-images` and `/my-images` show a *Status* column after *Image*: the chip `Enabled` (success), `Disabled` (neutral) or `Missing from account` (warning), below it *Disable* on an enabled row, else *Enable*, and *Delete*.
- AC13: Both detail pages show the same chip in the title row (after the source chip, before the vulnerability chips) and the same buttons in the header's actions. After a delete the page moves to the list of the image's source, whichever address it was opened under: `/my-images` for an own image, `/observed-images` for a manual one. Otherwise it reloads.
- AC14: *Delete* asks first, titled `Delete image?`, with the issue's text for a manual (`Delete '<name>'? Its scan history stays, findings are deactivated. This cannot be undone.`) or own image (`Delete '<name>'? It will be ignored by the Docker Hub account discovery until you restore it.`) and the buttons `Delete` and `Cancel`; without a confirmation nothing runs, and a confirmed delete runs also when the list was reloaded while the dialog was open. *Disable* shows the snackbar `'<name>' is disabled and will no longer be scanned`. While an action runs, all state buttons of the page, and on Observed Images the registration button, are disabled; afterwards they are usable again. A failure shows `<Disabling|Enabling|Deleting|Restoring> the image failed: <fixed reason>` in the page's error alert, without the `Open own image` link, and the data is reloaded. A reload that fails keeps that message; after a successful action it shows the page's load message instead (`Loading the image failed: <fixed reason>` on both detail pages). Names are rendered as text.
- AC15: `/my-images` shows a collapsed section `Ignored repositories ({n})`, only when there are any and also when the list is empty, with name, repository, the time ignored in UTC and *Restore*.
- AC16: Above 960 px the column shares are, in order, My Images 13 / 17 / 12.5 / 13 / 10 / 9 / 25.5 % and Observed Images 13 / 18 / 12.5 / 13 / 8 / 10 / 25.5 %; between 960.02 and 1199.98 px the inner cell padding of both tables is 8 px; the status chip may wrap.
- AC17: The documents under *Documentation updates* state the behavior as built, and no document still says that observed images cannot be disabled or deleted.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `ObservedImageSetStateKeepsFlagAndReasonInStep`, `ObservedImageSetStateSameStateChangesNothing` | `ObservedImageTests.cs` (Data.Tests) |
| AC1 | `Update8UpAddsStateColumns`, `Update8UpMapsExistingRowsToReasons` (runs the migration's own SQL statement on SQLite rows), `Update8DownRemovesTheAddedColumns` | `Update8MigrationTests.cs` (Data.Tests) |
| AC2 | `ObservedImageManagementServiceDisableSetsDisabledByUserAsync` (enabled, missing), `ObservedImageManagementServiceDisableInactiveImageChangesNothingAsync` | `ObservedImageManagementServiceTests.cs` |
| AC3 | `ObservedImageManagementServiceEnableStartsManualScanAsync`, `ObservedImageManagementServiceEnableEnabledImageStartsNoScanAsync`, `ObservedImageManagementServiceEnableIgnoredImageFailsAsync` | `ObservedImageManagementServiceTests.cs` |
| AC4 | `ObservedImageManagementServiceDeleteManualImageRemovesRowAndDeactivatesFindingsAsync` (SQLite; scan run kept), `ObservedImageManagementServiceDeleteUnknownImageIsNoOpAsync` | `ObservedImageManagementServiceTests.cs` |
| AC5 | `ObservedImageManagementServiceDeleteDiscoveredImageMarksIgnoredAsync`, `ObservedImageManagementServiceDeleteIgnoredImageChangesNothingAsync` | `ObservedImageManagementServiceTests.cs` |
| AC6 | `ObservedImageManagementServiceRestoreIgnoredImageStartsManualScanAsync`, `ObservedImageManagementServiceRestoreDisabledImageChangesNothingAsync`, `ObservedImageManagementServiceUnknownImageFailsAsync` | `ObservedImageManagementServiceTests.cs` |
| AC7 | `ImageRegistrationServiceRegisterDisabledManualImageClearsReasonAsync`, `ImageRegistrationServiceRegisterIgnoredOwnReferenceCreatesManualImageAsync` | `ImageRegistrationServiceTests.cs` |
| AC7 | two registrations on one context, the state changed through a second one between them (SQLite): `ImageRegistrationServiceRegisterAfterDisableElsewhereEnablesImageAsync`, `ImageRegistrationServiceRegisterAfterDeleteElsewhereCreatesNewImageAsync` (may pass today: deferred to step 6), `ImageRegistrationServiceRegisterAfterOwnImageDeactivatedElsewhereCreatesManualImageAsync` (rows: disabled, ignored), `ImageRegistrationServiceRegisterAfterOwnImageEnabledElsewhereIsRejectedAsync` | `ImageRegistrationServiceTests.cs` |
| AC8 | `DockerHubAccountImageDiscoveryServiceSynchronizeUserDisabledImageStaysDisabledAsync`, `DockerHubAccountImageDiscoveryServiceSynchronizeIgnoredRepositoryIsNotRecreatedAsync` (both: no `GetTagsAsync`, log counts), `DockerHubAccountImageDiscoveryServiceSynchronizeMissingImageIsEnabledAgainAsync`, `DockerHubAccountImageDiscoveryServiceSynchronizeUnlistedImagesKeepUserStateAsync` | `DockerHubAccountImageDiscoveryServiceTests.cs` |
| AC9 | `DockerHubAccountImageDiscoveryServiceSynchronizeStateChangedDuringLookupIsKeptAsync` (the client's `GetTagsAsync` answer sets the state through a second context; rows: missing to ignored, enabled to disabled) | `DockerHubAccountImageDiscoveryServiceTests.cs` |
| AC10 | `LiveImageInventoryQueryServiceGetLiveImageVersionIdsExcludesDisabledObservedImagesAsync` | `LiveImageInventoryQueryServiceTests.cs` (Data.Tests) |
| AC10 | `ApplicationViewServiceDashboardExcludesImagesThatAreNotEnabledAsync` | `ApplicationViewServiceDashboardTests.cs` |
| AC10 | `ImageScanOrchestratorScanAllAsyncSkipsImagesThatAreNotEnabledAsync` (passes today: deferred to step 6) | `ImageScanOrchestratorTests.cs` |
| AC11 | `ApplicationViewServiceIgnoredImageIsHiddenAsync` (list, detail, container link, affected image), `ApplicationViewServiceIgnoredImagesAreListedByNameAsync` | `ApplicationViewServiceIgnoredImageTests.cs` |
| AC11 | `RuntimeContainerScanOrchestratorIgnoredOwnImageIsNotNamedOwnAsync` | `RuntimeContainerScanOrchestratorTests.cs` |
| AC12 | `ObservedImageStateFormatterGetStatusTextReturnsText` | `ObservedImageStateFormatterTests.cs` |
| AC12 | `StatusToneFormatterGetStatusToneObservedImageStateReturnsTone` | `StatusToneFormatterTests.cs` |
| AC12 | `ObservedImagesRenderStatusColumnShowsStateAndActions` | `ObservedImagesRenderTests.cs` |
| AC12 | `MyImagesRenderStatusColumnShowsStateAndActions` | `MyImagesRenderTests.cs` |
| AC13 | `ObservedImageDetailHeaderShowsStateAndActions`, `ObservedImageDetailDeleteNavigatesToList` (rows: manual to `/observed-images`, own to `/my-images`) | `ObservedImageDetailRenderTests.cs` |
| AC13 | `MyImageDetailHeaderShowsStateAndActions`, `MyImageDetailDeleteNavigatesToList` | `MyImageDetailRenderTests.cs` |
| AC14 | `ObservedImageStateControlDeleteConfirmsWithTextOfSource`, `ObservedImageStateControlDeleteCancelledRunsNothing`, `ObservedImageStateControlDisableShowsSnackbar`, `ObservedImageStateControlDeleteDialogEncodesName`, `ObservedImageStateControlSnackbarEncodesName`, `ObservedImageStateControlFailureReportsFixedReason` | `ObservedImageStateControlTests.cs` |
| AC14 | `ObservedImagesActionDisablesButtonsWhileRunning` (also: state and registration buttons usable again after the action and its reload, which returns new item instances), `ObservedImagesDeleteConfirmedAfterReloadRuns` (another row's rescan reloads the list while the dialog is open), `ObservedImagesFailedActionShowsErrorWithoutOwnImageLinkAndReloads` | `ObservedImagesRenderTests.cs` |
| AC14 | `ObservedImageDetailFailedActionAndReloadKeepsActionMessage`, `ObservedImageDetailFailedReloadAfterActionShowsLoadMessage` | `ObservedImageDetailRenderTests.cs` |
| AC15 | `MyImagesRenderIgnoredSectionListsRepositories` (also with an empty list), `MyImagesRenderWithoutIgnoredImagesHidesSection` | `MyImagesRenderTests.cs` |
| AC15 | `MyImagesPersistsIgnoredImages` | `MyImagesPersistentStateTests.cs` |
| AC16 | `AppStylesheetListPagesColumnSharesFrom960Px` (changed rows), `AppStylesheetListPagesImageTablesNarrowPaddingBelow1200Px`, `AppStylesheetListPagesStatusChipMayWrap` | `AppStylesheetListPagesTests.cs` |
| AC17 | manual: the Reviewer compares the documents with the diff | — |

`GetStatusText` and the persisted state tests need no real scan. The encoding tests render the real MudBlazor providers, not a substitute, with the name `<b>x</b>` and find no `b` element.

## Approach

**State.** `ObservedImage.SetState` is the only production writer of `IsEnabled` after creation; it compares both the flag and the reason, so an inconsistent row is repaired. `Update8` adds `StateReason` (`integer`, not null, default 0) and `StateChangedAtUtc` (nullable) and runs one constant statement: `UPDATE "ObservedImages" SET "StateReason" = CASE WHEN "Source" = 3 THEN 2 ELSE 1 END WHERE "IsEnabled" = FALSE`.

**Service.** `ObservedImageManagementService` works on the scoped context. The UI resolves it from a scope of its own per action, as `VulnerabilityRescanControl` does: the circuit's context would hold stale tracked rows. Enable and restore save first and then await `ScanAsync(id, Manual)`. Delete loads the active findings, changes them and removes the row in one `SaveChangesAsync`. Nothing waits for a scan that is running during the delete: a finding it adds after the row is gone fails its own save on the foreign key; the two windows between the delete's load and save are under *Out of scope*.

**Registration.** `RegisterAsync` calls `Entry(candidate).ReloadAsync` for each candidate after the query and before it decides, because the page's context lives as long as the circuit. A row deleted between query and reload behaves like one deleted right after the registration. The page keeps its injected services, so its tests stay valid.

**Discovery.** Unlisted rows are changed only when enabled, and saved right after loading. For each listed repository the existing row is found first; a disabled or ignored one is counted and skipped before `GetTagsAsync`. After lookup and catalog call, `Entry(row).ReloadAsync` reads the row again; if the user has decided meanwhile, it is skipped and counted like that, otherwise updated through `SetState`. Each synchronized repository is saved on its own. The method returns `RepositorySynchronizationOutcome` instead of `bool`. Timestamps come from the injected `TimeProvider`.

**Read paths.** `LiveImageInventoryQueryService`, both dashboard counts and the dashboard's runtime warnings filter on `IsEnabled`. `LoadObservedImagesAsync`, `LoadObservedImageAsync`, `LoadOwnImagesByRepositoryAsync`, `CreateAffectedImage` and `LoadOwnRepositoryKeysAsync` leave out ignored images; disabled and missing ones keep their links. The gauges stay as they are.

**UI.** `ObservedImageStateControl` is the shared home of the buttons, the confirmation (`IDialogService.ShowMessageBoxAsync` with a plain string), the snackbar, the dashboard signal and the error text; for an ignored image it shows only *Restore*. Buttons are small and outlined, *Delete* in the error color, wrapping in one flex row; their accessible names carry the image name (`Disable web`). It raises `BusyChanged(true)` before and `BusyChanged(false)` after an action, and `OnFinished` with the outcome. A list reload may dispose the control at any time (fact 15), so it takes id, name and source when the button is clicked, never checks whether it was disposed, and raises `OnFinished` and then, in a `finally`, `BusyChanged(false)` in every case. The click handler starts the action without awaiting it, as `RuntimeContainerDetail.StartAction` does, and the action logs what escapes it. The control renders nothing itself after an action: the page's callbacks do. The dashboard signal is raised after a failed action too, because a failed scan leaves the image enabled. The dialog is modal and is not part of the busy time; a cancelled one raises nothing.

- List pages: `BusyChanged(true)` clears the error and `_ownImageId`; `OnFinished` sets the error and reloads, a failed reload shows the page's load message when there is no action error. My Images shows the error alert between header and panel, loads and persists the ignored images beside the list, and renders them in a native `details` element styled as a panel, table columns *Name*, *Repository*, *Ignored* and the action, the open state left to the browser.
- `ImageDetailView` hosts the control in `PageHeader`'s `Actions`, holds busy flag and error (alert below the header) and navigates after a delete by `Detail.IsOwnImage`, not by `PageKind`. For every other outcome it sets the action's error first and then raises `OnRescanned` through `PageLoader.LoadAsync`, which logs a failed reload; the load message is shown only when the action succeeded. Both pages stay unchanged. The busy flag is always cleared, but an outcome that arrives after the view was disposed or its `RouteKey` changed neither navigates nor shows an error.

Files that already carry diagnostics: the *Analyzer gate* lists `RH2008` (method length) as a suggestion; new logic in `SynchronizeRepositoryAsync` and `GetDashboardAsync` goes into helpers.

The Dev runs the *Image build check* (Razor files change).

Early draft PR: no

## Options considered

- State: flag plus reason (chosen), one state enum, a tombstone table, a concurrency token — [0109](../../docs/decisions/0109-an-observed-image-records-why-it-is-not-tracked-beside-its-enabled-flag.md).
- List layout: one status column with narrower padding (chosen), two columns, below the name, a menu — [0110](../../docs/decisions/0110-the-image-lists-hold-the-status-and-its-actions-in-one-column-and-narrow-the-cell-padding-below-1200-px.md).
- Ignored image's old URL: the not-found note (chosen, as for a deleted manual image) or a page with *Restore* — the second needs a fourth detail state for a rarely opened address.
- Registration on current values: reload the candidates in `RegisterAsync` (chosen, holds for every caller and is testable in the service), or resolve registration and scan from a scope of the page — changes the page and its tests, and the service would stay wrong on a long-lived context.
- Restore of a repository that is no longer listed: always enabled, the next run decides (chosen, the issue allows it), or remember what discovery last saw — needs a second stored value for ignored rows, which discovery leaves alone.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| Data | `ObservedImage`, `ObservedImageStateReason` (new), `ObservedImageConfiguration`, `Update8` with designer and snapshot | state and migration |
| Data | `LiveImageInventoryQueryService` | filter |
| Host | `ObservedImageManagementService`, its interface (new), `ServiceCollectionExtensions` | transitions, scoped registration |
| Host | `DockerHubAccountImageDiscoveryService`, `RepositorySynchronizationOutcome` (new), `ImageHostLoggingExtensions` | discovery rules, log count |
| Host | `ImageRegistrationService`, `RuntimeContainerScanOrchestrator` | `SetState` and reload of the candidates; ignored images are not own |
| Host | `ApplicationViewService`, `IApplicationViewService`, view data types, `ObservedImageStateFormatter` (new), `StatusToneFormatter` | read paths, status text and tone |
| Host | `ObservedImageStateControl` (new), `ImageDetailView`, `ObservedImages`, `MyImages`, `wwwroot/app.css` | UI |

## Signatures (for the Dev's skeleton)

Data, `Entities`:

- `public enum ObservedImageStateReason` with the members of AC1
- `public ObservedImageStateReason StateReason { get; set; }` and `public DateTimeOffset? StateChangedAtUtc { get; set; }` on `ObservedImage`
- `public void SetState(ObservedImageStateReason stateReason, DateTimeOffset changedAtUtc)` on `ObservedImage`

Host, `Images` and `Images/Interfaces`:

- `public interface IObservedImageManagementService`
- `Task DisableAsync(Guid observedImageId, CancellationToken cancellationToken = default)`
- `Task EnableAsync(Guid observedImageId, CancellationToken cancellationToken = default)`
- `Task DeleteAsync(Guid observedImageId, CancellationToken cancellationToken = default)`
- `Task RestoreAsync(Guid observedImageId, CancellationToken cancellationToken = default)`
- `public ObservedImageManagementService(DockerUpdateGuardDbContext dbContext, IImageScanOrchestrator imageScanOrchestrator, TimeProvider timeProvider)`
- `public DockerHubAccountImageDiscoveryService(DockerUpdateGuardDbContext dbContext, IDockerHubClient dockerHubClient, IImageCatalogRepository imageCatalogRepository, ILogger<DockerHubAccountImageDiscoveryService> logger, IOptionsMonitor<DockerUpdateGuardOptions> optionsMonitor, TimeProvider timeProvider)`
- `internal enum RepositorySynchronizationOutcome` (`Images/Enums`): `NotSet` 0, `Synchronized`, `SkippedByUserDecision`, `Skipped`
- `public static partial void DockerHubAccountSynchronizationCompleted(this ILogger logger, string accountName, int repositoryCount, int synchronizedImageCount, int disabledImageCount, int skippedRepositoryCount, int userSkippedRepositoryCount)`

Host, `UI`:

- `Task<IReadOnlyList<IgnoredObservedImageData>> GetIgnoredObservedImagesAsync(CancellationToken cancellationToken = default)` on `IApplicationViewService`
- `public class IgnoredObservedImageData` with `Guid Id`, `string Name`, `string Repository`, `DateTimeOffset? IgnoredAtUtc`
- `public ObservedImageStateReason StateReason { get; set; }` on `ObservedImageListItemData` and `ObservedImageDetailViewData`
- `public enum ObservedImageAction`: `NotSet` 0, `Disable`, `Enable`, `Delete`, `Restore`
- `public class ObservedImageActionResult` with `ObservedImageAction Action` and `string? ErrorMessage` (null on success)
- `internal static class ObservedImageStateFormatter` with `public static string GetStatusText(ObservedImageStateReason stateReason)` (`Ignored` reads `Ignored`)

Host, `Components/Common`, `public sealed partial class ObservedImageStateControl` with the parameters `Guid ObservedImageId`, `string Name`, `ObservedImageStateReason StateReason`, `bool IsOwnImage`, `bool Disabled`, `EventCallback<bool> BusyChanged`, `EventCallback<ObservedImageActionResult> OnFinished`; it injects `IServiceScopeFactory`, `IDialogService`, `ISnackbar` and its logger, and resolves the service and `DashboardRefreshState` from its own scope, so existing page tests keep rendering.

The skeleton holds for real: the enums, the plain properties, the entity mapping, `Update8` with its SQL statement, and the service registration (the migration tests of AC1 are therefore deferred to step 6). The control is empty in the skeleton and not yet placed on a page.

## Test files

New: `ObservedImageTests.cs` and `Update8MigrationTests.cs` in `DockerUpdateGuard.Data.Tests`; `ObservedImageManagementServiceTests.cs`, `ObservedImageStateControlTests.cs` and `ObservedImageStateFormatterTests.cs` in `DockerUpdateGuard.Tests`. All others of the table exist.

Existing tests affected:

- Four constructor calls in `DockerHubAccountImageDiscoveryServiceTests.cs`: the Dev adds the time provider in step 4.
- The Tester adapts: the exact title-row chips in `ObservedImageDetailRenderTests.cs` and `MyImageDetailRenderTests.cs`; column heads in the two list render tests; the My Images and Observed Images rows (7 columns, new shares) of `AppStylesheetListPagesTests.cs`; the enum numbers of `MappingTests.cs`, which gain the new enum.
- `SetState` leaves tests that seed `IsEnabled = false` without a reason valid.

Files no unit test can cover: none beyond the generated migrations, which are already excluded.

## Areas

- `docs/areas/image-catalog.md` (+345 words): states, transitions, who writes them, ignored images, registration decides on the stored state; *Enabled state*, live versions, the own-image link, the registration rules and the sentence on duplicates (`deletable once #282 lands`) corrected; the *Known gaps* entry removed.
- `docs/areas/registries.md` (+90 words): the discovery rules, the saving per repository, the separate count.
- `docs/areas/scan-engine.md` (+25 words): *Live images* (enabled only), started by enabling or restoring, *Scan History* target after a delete.
- `docs/areas/vulnerabilities.md` (+5 words): *What a refresh covers*, enabled observed images.
- `docs/areas/list-pages.md` (+230 words): *Status* column, ignored section, error alert, shares, padding, chip wrap.
- `docs/areas/detail-pages.md` (+110 words): status chip, buttons, error alert, failed reload, the list opened after a delete, both rows of the differences table that name chips.
- `docs/areas/web-ui.md` (-5 words): one short row in *Actions* that links to List pages and Image catalog; the sentence that the UI cannot delete, enable or disable images is cut; the dashboard's sub line and *Own base runtime warnings* say enabled images. The document is one word below its limit, so the *Register and scan* row loses the rejected own-image reference, which the paragraph below the table states already (`and starts no scan` moves there).
- `docs/areas/base-images.md` (+5 words): a container's own-image wording leaves out ignored images.
- `docs/areas/hosting.md` (+8 words): *Security posture*, the actions open to anyone who reaches the UI.

## Documentation updates

Owner is the Dev, once the code is green:

- the area documents above;
- `docs/areas/README.md`: the scope of *Image catalog* names the states of observed images;
- `docs/ARCHITECTURE.md`: §5.1 `ObservedImage` row (state and reason), §5.3 (`Update8` latest), §7 the management service among the orchestration bullets, §9 `ObservedImageStateControl` in *Components\Common*, links to 0109.

`README.md`, `INSTALL.md`, `docs/UNIT_TESTS.md` and `.squad/project.md` stay true; the repository has no changelog.

## Architecture check

- No sign-in is added; the new actions are open to whoever reaches the UI, like the existing ones, and only change this app's own rows.
- `IImageCatalogRepository` stays the only catalog writer, and no catalog entry is deleted.
- Migrations stay serialized at startup; `Update8` touches one small table.
- Pages keep using `IApplicationViewService` for reads and a service for writes.

## Security considerations

- [x] No limits: the change parses no external input. Ids are GUIDs from the route or the rendered row and reach the database only as query parameters; the migration's SQL is a constant.
- [x] Texts that reach the user: the two `ReportableException` messages of AC3 and AC6, otherwise the fixed reasons of `FailureReason`, each after the action's prefix. Image names, which Docker Hub or the user supplies, are rendered as text (AC14).
- Actions run only from a click on the interactive page; no route, query string or page load starts one.
- The completion log gains a number, no external text.

## Decision records

- `docs/decisions/0109-an-observed-image-records-why-it-is-not-tracked-beside-its-enabled-flag.md` (Proposed)
- `docs/decisions/0110-the-image-lists-hold-the-status-and-its-actions-in-one-column-and-narrow-the-cell-padding-below-1200-px.md` (Proposed)

## Challenge

- M1 (major), registration decides on stale rows of the circuit's context: accepted. `RegisterAsync` reloads its candidates before it decides (*Approach*, *Registration*; fact 14); AC7 states it and has one test per sequence, the own image both disabled and ignored. The page scope lost under *Options considered*.
- m1 (minor), a reload disposes the row control in the middle of its action: accepted. The disposed check is dropped, so a confirmed delete always runs and `BusyChanged(false)` is always raised (*UI*, fact 15). Holding back reloads or moving the confirmation to the page is not needed then: the control's work rests on its own scope and on the page's callbacks, not on its rendering. AC14 and two tests cover it.
- m2 (minor), a failed reload on the detail pages is unhandled: accepted. `ImageDetailView` keeps the action's error, logs the failed reload and shows a load message only after a successful action (*UI*, AC14, two tests).
- m3 (minor), "its list" is ambiguous for an own image under `/observed-images/{id}`: accepted. AC13 now navigates by the image's source, with a row for that case.

## Security review

- Observation (no finding), a scan that commits between the delete's load and its save: accepted as it is, both windows are listed below. Closing them needs a lock or a retry around scan and delete for a window of milliseconds in a single-instance app.

## Out of scope / follow-ups

- A scan that commits between the load and the save of a manual image's delete: a finding it adds stays active without an image, which only the gauge of active update findings counts; a finding it removes makes the delete fail with `unexpected error`, and the user repeats it. Recorded in 0109.
- An image disabled while a scheduled batch runs may still be scanned once in that batch; the issue accepts it.
- The gauges keep counting all rows (`docs/areas/telemetry.md` already says so).
