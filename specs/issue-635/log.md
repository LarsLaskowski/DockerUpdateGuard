# Log: issue #635

One line per pipeline step: date and time of day (UTC), step, member, result. Lead decisions and escalations
are quoted in full.

| Date | Step | Member | Result |
| ---- | ---- | ------ | ------ |
| 2026-12-05 19:51 | 1 Intake | Orchestrator | Bug issue #635 (open, label bug); branch ccr-36f29288-12qpd8 off main 697c52a |
| 2026-12-05 19:58 | 2 Plan | Lead | RESULT: DONE. Tier standard, AC1-AC9, record 0090 added, 0081 edited, area split planned (opus/medium · 160,154 tokens · 52 tool uses · 390 s · 98 in · 38,610 out · 4,872,613 cache read · 158,216 cache write · 1,269,097 weighted) |
| 2026-12-05 20:01 | 2 Plan challenge | Devil's Advocate | VERDICT: OBJECTIONS 1 major, 2 minor. Major: header controls (menu button, brand) sit under the open drawer, so the plan's reachable header fails WCAG 2.4.11; make header inert too or add in-drawer close. Minor: single ElementReference in NavMenu; AC3 test must assert focus is requested in the render where mud-drawer--closed is gone. (opus/medium · 65,648 tokens · 13 tool uses · 153 s · 26 in · 15,779 out · 571,051 cache read · 57,360 cache write · 358,347 weighted) |
| 2026-12-05 20:03 | 2 Plan revise | Lead | RESULT: DONE. Major accepted (header inert too, focus in OnAfterRenderAsync); minor 3 accepted; minor 2 rejected (@ref in loop) (opus/medium · 17,867 tokens · 9 tool uses · 104 s · 20 in · 11,803 out · 1,498,930 cache read · 18,564 cache write · 314,373 weighted · continued) |
| 2026-12-05 20:05 | 4 Skeleton | Dev | NavMenu.FocusFirstEntryAsync skeleton added with pragma S2325, CA1822; format clean, Release build 0 warnings (sonnet/medium · 75,570 tokens · 4 tool uses · 116 s · 8 in · 1,362 out · 260,520 cache read · 30,545 cache write · 71,051 weighted) |
| 2026-12-05 20:10 | 5 Tests first | Tester | 12 new/adapted tests (AC1-AC8) fail on current code, confirmed by orchestrator run; FocusRecordingJSRuntime helper + UNIT_TESTS.md row added. Deferred: none (sonnet/medium · 133,188 tokens · 18 tool uses · 271 s · 36 in · 19,308 out · 1,865,844 cache read · 86,811 cache write · 391,674 weighted) |
| 2026-12-05 20:23 | 6 Implement | Dev | Production change and docs done (MainLayout, NavMenu, app.css, layout-navigation area). Suite 3235 passed, 2 failed: MainLayoutEscapeMovesFocusToMenuButton (bUnit focus count 2 after open+Escape) and MainLayoutOpeningDrawerMovesFocusToFirstDrawerEntry (blazor:elementReference empty in markup after re-render); Dev disputes both as test defects. Coverage gate not run. (sonnet/medium · 140,241 tokens · 37 tool uses · 789 s · 74 in · 29,702 out · 3,922,541 cache read · 93,299 cache write · 657,462 weighted) |
