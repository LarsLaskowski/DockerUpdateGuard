# Tasks: Runtime Containers list with separate update and vulnerability columns

Plan: [plan.md](plan.md)

| # | Group | Task | Files | Criteria | Depends on | Owner | Done |
| - | ----- | ---- | ----- | -------- | ---------- | ----- | ---- |
| 1 | G1 | Skeleton: `RuntimeContainerListFormatter` with `FormatInventoryMeta`, `FormatActiveFindings`, `IsStatusShownBesideSeverity`, and the `RenderFragment` parameters `LeadingContent`, `TrailingContent` of `VulnerabilityRescanControl` (*Signatures*) | `src/DockerUpdateGuard/UI/RuntimeContainerListFormatter.cs`, `src/DockerUpdateGuard/Components/Common/VulnerabilityRescanControl.razor.cs` | AC1, AC5, AC6 | — | Dev | [x] |
| 2 | G1 | Failing tests for the formatter and the split rescan layout; retag stale ids in `VulnerabilityRescanControlTests.cs` | `src/Tests/DockerUpdateGuard.Tests/RuntimeContainerListFormatterTests.cs`, `src/Tests/DockerUpdateGuard.Tests/VulnerabilityRescanControlTests.cs` | AC1, AC5, AC6, AC8 | 1 | Tester | [x] |
| 3 | G1 | Implement the formatter and the split layout with its `--split` CSS | `src/DockerUpdateGuard/UI/RuntimeContainerListFormatter.cs`, `src/DockerUpdateGuard/Components/Common/VulnerabilityRescanControl.razor*`, `src/DockerUpdateGuard/wwwroot/app.css` | AC1, AC5, AC6 | 2 | Dev | [x] |
| 4 | G2 | Skeleton: no new API (the page's helpers are removed in task 6) | — | AC10 | 3 | Dev | [x] |
| 5 | G2 | Failing render and stylesheet tests of the page; retag stale ids in `RuntimeContainersTests.cs` | `src/Tests/DockerUpdateGuard.Tests/RuntimeContainersRenderTests.cs`, `src/Tests/DockerUpdateGuard.Tests/AppStylesheetRuntimeContainersTests.cs`, `src/Tests/DockerUpdateGuard.Tests/RuntimeContainersTests.cs` | AC1–AC9 | 4 | Tester | [x] |
| 6 | G2 | Rewrite the page markup, remove the color helpers, rework the `.runtime-containers-table*` rules | `src/DockerUpdateGuard/Components/Pages/RuntimeContainers.razor*`, `src/DockerUpdateGuard/wwwroot/app.css` | AC1–AC10 | 5 | Dev | [ ] |
| 7 | G2 | Update `docs/areas/web-ui.md` as *Documentation updates* says, against the green code | `docs/areas/web-ui.md` | AC10 | 6 | Dev | [ ] |
| 8 | PM | Manual check of AC9 at 390, 768, 959, 1024 and 1280 px on a local build of the branch head | — | AC9 | 7 | Product Manager | [ ] |
