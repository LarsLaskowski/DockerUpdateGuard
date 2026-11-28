# Tasks: Flat refresh 1/9 — design tokens, typography and MudBlazor theme

Plan: [plan.md](plan.md)

| # | Group | Task | Files | Criteria | Depends on | Owner | Done |
| - | ----- | ---- | ----- | -------- | ---------- | ----- | ---- |
| 1 | G1 | Skeleton: no new API (stylesheet, font and preload only) | — | — | — | Dev | [ ] |
| 2 | G1 | Test helpers `StylesheetReader` and `ContrastRatio` with their tests (normalizer with CRLF input first) | `src/Tests/DockerUpdateGuard.Tests/Helper/StylesheetReader.cs`, `src/Tests/DockerUpdateGuard.Tests/Helper/ContrastRatio.cs`, `src/Tests/DockerUpdateGuard.Tests/StylesheetReaderTests.cs`, `src/Tests/DockerUpdateGuard.Tests/ContrastRatioTests.cs` | AC1, AC2, AC6 | 1 | Tester | [ ] |
| 3 | G1 | Failing tests of the stylesheet and the preload | `src/Tests/DockerUpdateGuard.Tests/AppStylesheetTests.cs`, `src/Tests/DockerUpdateGuard.Tests/AppTests.cs` | AC1, AC2, AC3, AC4, AC6, AC7, AC8 | 2 | Tester | [ ] |
| 4 | G1 | Copy the font and its license, add `@font-face` and the preload, rewrite tokens and rules of `app.css` | `src/DockerUpdateGuard/wwwroot/fonts/`, `src/DockerUpdateGuard/wwwroot/app.css`, `src/DockerUpdateGuard/Components/App.razor` | AC1, AC2, AC3, AC4, AC6, AC7, AC8 | 3 | Dev | [ ] |
| 5 | G2 | Skeleton: no new API (the theme stays the private field `_theme`) | — | — | 4 | Dev | [ ] |
| 6 | G2 | Failing theme tests in both modes (typography, palettes, contrast texts, elevations, radius) | `src/Tests/DockerUpdateGuard.Tests/MainLayoutRenderTests.cs` | AC4, AC5, AC6, AC8, AC9 | 5 | Tester | [ ] |
| 7 | G2 | Theme of `MainLayout`: radius, shadows, typography, both palettes | `src/DockerUpdateGuard/Components/Layout/MainLayout.razor.cs` | AC4, AC5, AC6, AC8, AC9 | 6 | Dev | [ ] |
| 8 | G2 | Image build check: the font and its license in `publish/wwwroot/fonts/` | — | AC3 | 7 | Dev | [ ] |
| 9 | G2 | Local run and the screenshots of the plan's manual check | — | AC2, AC4, AC7, AC8, AC9 | 7 | Orchestrator | [ ] |
| 10 | G2 | Documentation: Web UI *Light and dark mode* and *Related decisions*, ARCHITECTURE section 9 | `docs/areas/web-ui.md`, `docs/ARCHITECTURE.md` | AC10 | 7 | Dev | [ ] |
