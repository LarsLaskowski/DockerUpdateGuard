# Tasks: Keycloak example and operator documentation for the sign-in

Plan: [plan.md](plan.md)

No new API. The Keycloak measurement is done: [measurements.md](measurements.md).

| # | Group | Task | Files | Criteria | Depends on | Owner | Done |
| - | ----- | ---- | ----- | -------- | ---------- | ----- | ---- |
| 1 | G1 | Example compose file, its `.env` block and the Dependabot rule | `docs/docker-compose.keycloak.yml`, `docs/.env.example`, `.github/dependabot.yml` | AC2, AC3 | — | Dev | [ ] |
| 2 | G1 | The steps and notes | `INSTALL.md` | AC4, AC6 | 1 | Dev | [ ] |
| 3 | G1 | Requirements on a provider; the recommended protection | `docs/areas/sign-in.md`, `docs/areas/hosting.md` | AC5, AC7 | 2 | Dev | [ ] |
| 4 | G1 | The remaining documents | `DOCKER.md`, `README.md`, `docs/ARCHITECTURE.md`, `docs/CONTRIBUTING.md` | AC3, AC7 | 2 | Dev | [ ] |
| 5 | G1 | Run the checks of AC2 and AC3; no file changes | — | AC2, AC3 | 1 | Tester | [ ] |
| 7 | G2 | The section on an existing Keycloak realm (plan, *Existing realm*) and the links to it | `INSTALL.md`, `docs/areas/sign-in.md` | AC8 | 2, 3 | Dev | [ ] |
| 8 | G2 | Run the compose and JSON checks of AC8; no file changes | — | AC8 | 7 | Tester | [ ] |
| 6 | PM | Dry run on the LAN host, on the stamped head | — | AC1 | 2, 5, 7 | Product Manager | [ ] |
