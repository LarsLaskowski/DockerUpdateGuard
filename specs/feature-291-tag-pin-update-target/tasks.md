# Tasks: A pinned tag is the update target of a runtime container

Plan: [plan.md](plan.md)

Paths are repository-relative; `T/` stands for `src/Tests/DockerUpdateGuard.Tests/`, `H/` for `src/DockerUpdateGuard/`.

| # | Group | Task | Files | Criteria | Depends on | Owner | Done |
| - | ----- | ---- | ----- | -------- | ---------- | ----- | ---- |
| 1 | G1 | Skeleton: `Evaluate` with a pin on the interface and the service, `UpdatePinData` (`Tag`, `Digest`, `PinnedAtUtc`, `RegistryTag`), `PinnedUpdateEvaluator`, `Reason`, `IsPinned` of the evaluation result | `H/Images/` | AC1, AC2, AC3, AC4, AC5, AC7, AC9 | — | Dev | [ ] |
| 2 | G1 | Tests of the pinned evaluation | `T/PinnedUpdateEvaluatorTests.cs`, `T/UpdateDetectionServicePinTests.cs` | AC1, AC2, AC3, AC4, AC5, AC7, AC9 | 1 | Tester | [ ] |
| 3 | G1 | Implement the pinned evaluation | `H/Images/` | AC1, AC2, AC3, AC4, AC5, AC7, AC9 | 2 | Dev | [ ] |
| 4 | G2 | Skeleton: `ContainerPinState`, `ContainerPinAssessment` (`MessagePrefix`, `IsEvaluatedWithPin`, `IsForCurrentImage`, `GetState`), `ContainerPinLoader` (`LoadAsync`), `Pins` | `H/Images/` | AC6, AC8, AC9, AC10, AC11, AC16, AC18 | 3 | Dev | [ ] |
| 5 | G2 | Tests of the scan, of the pin's state and of the model, with the command interceptor | `T/RuntimeContainerScanOrchestratorPinTests.cs`, `T/ContainerPinAssessmentTests.cs`, `T/Helper/TagSelectionCommandInterceptor.cs`, `src/Tests/DockerUpdateGuard.Data.Tests/DockerUpdateGuardDbContextModelTests.cs` | AC1, AC4, AC5, AC6, AC7, AC8, AC9, AC10, AC11, AC16, AC17, AC18 | 4 | Tester | [ ] |
| 6 | G2 | Implement loading, moving and looking up pins, the assessment and the findings | `H/Images/` | AC1, AC4, AC5, AC6, AC7, AC8, AC9, AC10, AC11, AC16, AC17, AC18 | 5 | Dev | [ ] |
| 7 | G3 | Skeleton: `ContainerUpdateTargetData`, `GetEffectiveTargetAsync`, constructor of `RuntimeContainerTagSelectionService`, `PinState`, `PinnedRepository`, `CurrentDigest`, `CanPinCurrentTag`, `IsPinned` of the list item | `H/UI/` | AC11, AC12, AC14, AC15 | 6 | Dev | [ ] |
| 8 | G3 | Tests of the view data, the service and the pages; adapt the assertions on the old texts | `T/ApplicationViewServicePinTests.cs`, `T/RuntimeContainerTagSelectionServiceTests.cs`, `T/Helper/TagSelectionWriteFailingInterceptor.cs`, `T/RuntimeContainerDetailRenderTests.cs`, `T/RuntimeContainerDetailTests.cs`, `T/RuntimeContainersRenderTests.cs` | AC4, AC11, AC12, AC13, AC14, AC15 | 7 | Tester | [ ] |
| 9 | G3 | Implement the view data, the service and the pages | `H/UI/`, `H/Components/Pages/` | AC4, AC11, AC12, AC13, AC14, AC15 | 8 | Dev | [ ] |
| 10 | G3 | Documentation as the plan lists it | `docs/areas/update-detection.md`, `docs/areas/web-ui.md`, `docs/areas/detail-pages.md`, `docs/areas/list-pages.md`, `docs/areas/container-actions.md`, `docs/areas/README.md`, `docs/ARCHITECTURE.md` | AC1–AC18 | 9 | Dev | [ ] |
| 11 | G3 | Both interceptors under *Test doubles* | `docs/UNIT_TESTS.md` | AC13, AC18 | 9 | Tester | [ ] |
