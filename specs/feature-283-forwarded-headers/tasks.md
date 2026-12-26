# Tasks: Optional forwarded-headers support behind a reverse proxy

Plan: [plan.md](plan.md)

| # | Group | Task | Files | Criteria | Depends on | Owner | Done |
| - | ----- | ---- | ----- | -------- | ---------- | ----- | ---- |
| 1 | G1 | Skeleton: `ForwardedHeaderTrustOptions` with `Enabled`, `KnownProxies`, `KnownNetworks`, `ForwardLimit`, `AllowedHosts`, and the property `ForwardedHeaders` (real); `ForwardedHeaderEntryParser` with `TryParseAddress`, `TryParseNetwork`, `IsSingleHost`; `ForwardedHeadersConfiguration` with `CreateOptions`; `ApplicationPipelineExtensions` with `UseDockerUpdateGuardRequestPipeline` | `src/DockerUpdateGuard/Configuration/ForwardedHeaderTrustOptions.cs`, `src/DockerUpdateGuard/Configuration/DockerUpdateGuardOptions.cs`, `src/DockerUpdateGuard/Configuration/ForwardedHeaderEntryParser.cs`, `src/DockerUpdateGuard/Configuration/ForwardedHeadersConfiguration.cs`, `src/DockerUpdateGuard/ApplicationPipelineExtensions.cs` | AC1, AC2, AC3, AC4, AC5, AC6, AC7, AC8, AC9, AC10, AC11 | — | Dev | [ ] |
| 2 | G1 | In-memory server and pipeline harness, failing tests of the plan | `src/Tests/DockerUpdateGuard.Tests/` | AC1, AC2, AC3, AC4, AC5, AC6, AC7, AC8, AC9, AC10, AC11, AC13 | 1 | Tester | [ ] |
| 3 | G1 | Implement parser, validation, mapping, pipeline, registration; `Program` calls the pipeline; section in `appsettings.json`; *Image build check* | `src/DockerUpdateGuard/` | AC1, AC2, AC3, AC4, AC5, AC6, AC7, AC8, AC9, AC10, AC11, AC13 | 2 | Dev | [ ] |
| 4 | G2 | No new API: product documentation as the plan lists it | `docs/areas/hosting.md`, `docs/areas/telemetry.md`, `docs/ARCHITECTURE.md`, `README.md`, `DOCKER.md`, `INSTALL.md` | AC13, AC14 | 3 | Dev | [ ] |
| 5 | G2 | Row of `InMemoryServer` in *Test doubles* | `docs/UNIT_TESTS.md` | AC14 | 3 | Tester | [ ] |
| 6 | G2 | Security area entry from the Dev's text | `.squad/project.md` | AC14 | 4 | Orchestrator | [ ] |
| 7 | G2 | *Sandbox run* of the plan with the documented lines, result logged; facts 14 and 15 updated | `specs/feature-283-forwarded-headers/log.md` | AC12, AC13 | 4 | Orchestrator | [ ] |
