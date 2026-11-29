# Tasks: App shell with a top navigation instead of the drawer

Plan: [plan.md](plan.md)

| # | Group | Task | Files | Criteria | Depends on | Owner | Done |
| - | ----- | ---- | ----- | -------- | ---------- | ----- | ---- |
| 1 | G1 | Skeleton: NavigationViewData (ShowMyImages, ShowBaseImages, DisplayVersion); NavMenu Navigation, OnEntrySelected, NavigationManager, IsActive, Dispose; MainLayout Configuration, AppOptions, BrowserViewportService, DisposeAsync; the deletions of *Signatures* | `src/DockerUpdateGuard/Components/Layout/*`, `src/DockerUpdateGuard/UI/IApplicationViewService.cs`, `src/DockerUpdateGuard/UI/ApplicationViewService.cs`, `src/DockerUpdateGuard/UI/DashboardSummaryViewData.cs` | AC2, AC3, AC5 | — | Dev | [ ] |
| 2 | G1 | Tests first: navigation entries, active entry, navigation state once per page load and persisted, failure hides *Base Images*; adapt `NavMenuTests`, `MainLayoutTests`, `ApplicationTelemetryTests` | `src/Tests/DockerUpdateGuard.Tests/NavMenuTests.cs`, `src/Tests/DockerUpdateGuard.Tests/MainLayoutTests.cs`, `src/Tests/DockerUpdateGuard.Tests/MainLayoutPersistentStateTests.cs`, `src/Tests/DockerUpdateGuard.Tests/ApplicationTelemetryTests.cs` | AC2, AC3, AC5 | 1 | Tester | [ ] |
| 3 | G1 | Tests first: header, drawer start state and closing, no top-bar values, version line, toggle icons, brand mark; delete the top-bar tests | `src/Tests/DockerUpdateGuard.Tests/MainLayoutRenderTests.cs` | AC1, AC4, AC5, AC6, AC7, AC8 | 1 | Tester | [ ] |
| 4 | G1 | Tests first: breakpoint pair, non-wrapping row, content width and padding, controls, narrowest layout; adapt the rules of fact 15; flat brand assets | `src/Tests/DockerUpdateGuard.Tests/AppStylesheetTests.cs`, `src/Tests/DockerUpdateGuard.Tests/AppBrandAssetsTests.cs` | AC1, AC8, AC9 | 1 | Tester | [ ] |
| 5 | G1 | Implement layout, navigation, viewport subscription, removal of the summary | `src/DockerUpdateGuard/Components/Layout/*`, `src/DockerUpdateGuard/UI/*` | AC1–AC8 | 2, 3, 4 | Dev | [ ] |
| 6 | G1 | Stylesheet and brand assets | `src/DockerUpdateGuard/wwwroot/app.css`, `src/DockerUpdateGuard/wwwroot/favicon.svg`, `src/DockerUpdateGuard/wwwroot/logo-dg-shield.svg` | AC1, AC8, AC9 | 4 | Dev | [ ] |
| 7 | G1 | Manual check on a local run: facts 11 and 12 (widening/narrowing with the drawer open; N1 and N2 widths in both themes), result in `log.md` | — | AC1, AC4, AC9 | 5, 6 | Dev | [ ] |
| 8 | G1 | Documentation updates of the plan | `docs/areas/web-ui.md`, `docs/ARCHITECTURE.md`, `README.md`, `docs/ui-concept/flat-refresh/README.md` | AC10 | 5, 6 | Dev | [ ] |
