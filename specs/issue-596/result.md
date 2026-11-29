I picked tier **`patch/security`** for issue #596, so I wrote no `plan.md`. I also did not write `result.md` myself: routing has the orchestrator write it word for word with `squad-notes.py`, so the result text below is what goes into it.

One thing the issue does not say: running `dotnet-rules.py` will undo part of what the owner did on purpose in #593. That PR hand-edited the managed block, raising IDE0001 to `error` and adding IDE0090, IDE0300, IDE0301, IDE0305 and IDE0350 at `error` "so they stay fixed". The regeneration puts those rules back to the template baseline. The build effect is small (see Verified facts), but if the owner wants these rules strict, the place to do that is the template. That is the `squad-upstream` follow-up described below.

---

**Tier:** `patch/security`. Two edits, about 10 changed lines outside `specs/`, with no logic, control-flow, dependency, permission or schema change. One edit is in `.editorconfig`, which is build configuration, so the tier is `patch/security`.

**Security areas touched:** build configuration: the analyzer severities in the `squad:dotnet-rules` block of `.editorconfig`. `src/GlobalSuppressions.cs` also holds the S4830/CA5359 suppressions for *TLS relaxation of Docker instances*, but those lines are not touched.

**Verified facts**
1. The `.editorconfig` finding comes from #593 (fada378), which hand-edited the managed block. `python3 .squad/tools/dotnet-rules.py --check` on HEAD exits 1. I regenerated a scratch copy, and the only difference from HEAD is in `.editorconfig` lines 206–212: `IDE0001` goes back to `warning`, and the five `error` lines for IDE0090, IDE0300, IDE0301, IDE0305 and IDE0350 are removed. The baseline `.squad/dotnet-rules.editorconfig` line 204 has `IDE0001 = warning` and does not set the other five. Verified.
2. The assembly-wide suppression finding is `src/GlobalSuppressions.cs` line 21, the S1125 `SuppressMessage` with no `Scope`/`Target`, also added by #593. Every other entry has a `Target`. `dotnet_config.py` `rule_set_findings` flags only an entry without `TARGET_ARGUMENT`. Verified.
3. The S1125 suppression does nothing. S1125 is already `none` in the dotnet-rules block (`.editorconfig` line 550) and in `.squad/dotnet-rules.globalconfig` (which also covers Razor-generated code and is named in `Directory.Build.props` line 39). The #593 PR body says so too ("the rule is already off in `.editorconfig`"). Removing it, rather than scoping it or putting it on `DOTNET_RULES_PENDING`, is the only fitting fix. `dotnet-rules.py` refuses a pending entry for a rule the baseline switches off (line 278). Verified.
4. Undoing the #593 severities changes almost nothing in the build. `TreatWarningsAsErrors` and `EnforceCodeStyleInBuild` are true (`Directory.Build.props` lines 10–11), so IDE0001 at `warning` still fails the build. The other five fall back to their analyzer defaults. #593 already fixed the code, so no existing file starts failing. Whether the *Analyzer gate* still reports them in a changed file depends on those defaults, which I have **not verified**; no criterion here depends on it.

**Exact edits**
- E1, `src/GlobalSuppressions.cs`: delete line 21 (the S1125 `SuppressMessage`) and the blank line 22 after it. The CA1304/CA1311 lines stay last and the file still ends without a final newline.
- E2, `.editorconfig`: run `python3 .squad/tools/dotnet-rules.py` from the repository root (do not edit by hand). The expected diff is the 1 changed and 5 removed lines from fact 1, and nothing else. Any other hunk is a stop-and-report.

**Acceptance criteria and their checks** (no unit test applies; the build and the tools cover every edit, so the Tester has no work)
- AC1: `python3 .squad/tools/dotnet-rules.py --check` exits 0. Covers E2.
- AC2: `python3 .squad/tools/config-check.py` no longer reports the assembly-wide `SuppressMessage` or the out-of-date blocks. Covers E1 and E2.
- AC3: *Build* passes with 0 warnings and 0 errors, and the *Analyzer gate* reports no diagnostic in `src/GlobalSuppressions.cs` or anywhere else, S1125 included. This shows S1125 stays off without the attribute. Covers E1.
- AC4: `python3 .squad/tools/gate-stamp.py` passes on the head, and then `gate-stamp.py --verify` passes. This is the issue's actual symptom.

**Gates of a patch:** this is the *production code* row (`GlobalSuppressions.cs`): *Format check*, *Analyzer gate*, *Test with coverage* and the *Coverage gate*, plus the checks for AC1 and AC2.

**Documentation updates:** none. The sweep found nothing that mentions the removed attribute or the five IDE severities. `.github/instructions/csharp.instructions.md` (Suppressed rules) already lists S1125 as off in the baseline, and `docs/ARCHITECTURE.md` line 77 names only the file. There is no changelog entry, since the change is not user-visible.

**Options considered:**
- Scope the S1125 suppression to a `Target`: rejected. It is redundant (fact 3), and the code violates S1125 all over, so no single member or type is the right target.
- Put S1125 on `DOTNET_RULES_PENDING`: rejected, because the tool refuses it (fact 3).
- Keep #593's stricter IDE severities by editing the block or adding settings outside it: rejected. The block is template-managed, settings for every C# file outside the blocks are refused, and the next refresh would overwrite them anyway. Raising them belongs in the template.

**Follow-up issue for the orchestrator** (label `squad-upstream`, per `lesson-label.py`):
- Title: `[Squad] Raise IDE0001, IDE0090, IDE0300, IDE0301, IDE0305 and IDE0350 to error in the dotnet rule baseline (from DockerUpdateGuard#596)`
- Body: DockerUpdateGuard#593 raised these IDE rules to `error` by hand inside the `squad:dotnet-rules` block of `.editorconfig`, after fixing the code to meet them, so the rules would stay fixed. The hand edit made `dotnet-rules.py --check` fail, which made every Analyzer gate stamp fail. #596 restored the block from the baseline. If the template takes these severities into `.squad/dotnet-rules.editorconfig`, the stricter setting wins, as the baseline intends.

A second candidate lesson for step 12: an outside-squad PR (#593) hand-edited a managed block and added an assembly-wide suppression, and nothing caught it before merge. PR checks that run `config-check.py` / `dotnet-rules.py --check` would.

The scratch copy I regenerated in is `/tmp/claude-0/-home-user-DockerUpdateGuard/cea6634e-ef63-598e-a318-6add31a1ac9a/scratchpad/repo`; nothing in the working tree was changed.

RESULT: DONE
