# Tasks: Flat refresh 2/9 — shared components for status, severity, page header, panel and tables

Plan: [plan.md](plan.md)

| # | Group | Task | Files | Criteria | Depends on | Owner | Done |
| - | ----- | ---- | ----- | -------- | ---------- | ----- | ---- |
| 1 | G1 | Skeleton: `StatusTone` (Neutral, Info, Success, Warning, Danger, Critical, High, Medium, Low) and `StatusToneFormatter` (`GetStatusTone`, `GetSeverityTone`, `GetCssName`) | `src/DockerUpdateGuard/UI/StatusTone.cs`, `src/DockerUpdateGuard/UI/StatusToneFormatter.cs` | AC1, AC2 | — | Dev | [x] |
| 2 | G1 | Failing tests for the mapping | `src/Tests/DockerUpdateGuard.Tests/StatusToneFormatterTests.cs` | AC1, AC2 | 1 | Tester | [x] |
| 3 | G1 | Implement the mapping | `src/DockerUpdateGuard/UI/StatusToneFormatter.cs` | AC1, AC2 | 2 | Dev | [x] |
| 4 | G2 | Skeleton: `partial` classes `StatusChip`, `ScanStatusIndicator`, `SeverityBar`, `PageHeader`, `SectionPanel` with their `Parameter` properties | `src/DockerUpdateGuard/Components/Common/{StatusChip,ScanStatusIndicator,SeverityBar,PageHeader,SectionPanel}.razor*` | AC3–AC7 | 3 | Dev | [ ] |
| 5 | G2 | Failing tests for the five components and the adapted skeleton tests | `src/Tests/DockerUpdateGuard.Tests/{StatusChip,ScanStatusIndicator,SeverityBar,PageHeader,SectionPanel,PageHeaderSkeleton,TableSkeleton}Tests.cs` | AC3–AC7 | 4 | Tester | [ ] |
| 6 | G2 | Implement the components and convert `PageHeaderSkeleton` and `TableSkeleton` | `src/DockerUpdateGuard/Components/Common/*.razor*` | AC3–AC7 | 5 | Dev | [ ] |
| 7 | G3 | No new API: failing tests for the rescan control and the three vulnerability widgets | `src/Tests/DockerUpdateGuard.Tests/{VulnerabilityRescanControl,VulnerabilitySeverityChips,VulnerabilityFindingsTable,VulnerabilityAssessmentCard}Tests.cs` | AC9 (search field), AC10, AC11 | 6 | Tester | [ ] |
| 8 | G3 | Convert the rescan control and the widgets to `StatusChip`, delete `GetSeverityColor` | `src/DockerUpdateGuard/Components/Common/{VulnerabilityRescanControl,VulnerabilitySeverityChips,VulnerabilityFindingsTable,VulnerabilityAssessmentCard}.razor*` | AC9, AC10, AC11, AC12 | 7 | Dev | [ ] |
| 9 | G4 | No new API: failing stylesheet tests, adapted row card radius and new contrast pair | `src/Tests/DockerUpdateGuard.Tests/AppStylesheetSharedComponentsTests.cs`, `src/Tests/DockerUpdateGuard.Tests/AppStylesheetTests.cs` | AC3–AC9 | 8 | Tester | [ ] |
| 10 | G4 | Stylesheet rules of the plan's *Approach* | `src/DockerUpdateGuard/wwwroot/app.css` | AC3–AC9, AC12 | 9 | Dev | [ ] |
| 11 | G4 | Documentation updates of the plan | `docs/areas/web-ui.md`, `docs/ARCHITECTURE.md` | AC1–AC11 | 10 | Dev | [ ] |
