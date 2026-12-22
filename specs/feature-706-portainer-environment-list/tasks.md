# Tasks: An unknown Portainer environment lists the available ones

Plan: [plan.md](plan.md)

| # | Group | Task | Files | Criteria | Depends on | Owner | Done |
| - | ----- | ---- | ----- | -------- | ---------- | ----- | ---- |
| 1 | G1 | Skeleton: `PortainerEnvironmentListUnreadable` | src/DockerUpdateGuard/Portainer/PortainerClientLogging.cs | AC6 | — | Dev | [x] |
| 2 | G1 | Failing client tests of *Tests per criterion*, without the deferred ones | src/Tests/DockerUpdateGuard.Tests/PortainerClientTests.cs | AC1, AC2, AC3, AC4, AC6, AC8, AC9 | 1 | Tester | [x] |
| 3 | G1 | Adapt the existing tests of *Test files* | src/Tests/DockerUpdateGuard.Tests/PortainerClientTests.cs, src/Tests/DockerUpdateGuard.Tests/ContainerActionServiceTests.cs, src/Tests/DockerUpdateGuard.Tests/RuntimeContainerDetailTests.cs | AC4, AC5, AC7 | 1 | Tester | [x] |
| 4 | G1 | Shared formatter and reader, one bound, list after an unknown environment, fallback, the two comments | src/DockerUpdateGuard/Portainer/PortainerClient.cs, src/DockerUpdateGuard/Portainer/PortainerRequestBounds.cs | AC1, AC2, AC3, AC4, AC5, AC6, AC7, AC8, AC9 | 2, 3 | Dev | [x] |
| 5 | G1 | Deferred tests of AC5 (E5; the environment check breaking off) and coverage | src/Tests/DockerUpdateGuard.Tests/PortainerClientTests.cs | AC5 | 4 | Tester | [x] |
| 6 | G1 | Documentation updates of the plan | docs/areas/container-actions.md, docs/ARCHITECTURE.md, README.md | AC10 | 4 | Dev | [ ] |
