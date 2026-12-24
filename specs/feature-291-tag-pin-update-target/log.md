# Log: issue #291 (feature: manual tag pin)

One line per pipeline step: date and time of day (UTC), step, member, result. Lead decisions and escalations
are quoted in full.

| Date | Step | Member | Result |
| ---- | ---- | ------ | ------ |
| 2026-12-24 11:49 | 1 Intake | Orchestrator | feature: label enhancement (title [Feature]); issue by OWNER, milestone v1.5.0; branch claude/pensive-pasteur-nzg74w at main c4c6cfb |
| 2026-12-24 11:52 | 2a Spec | Lead | RESULT: ESCALATE — spec.md drafted (17 AC); Q1 to the Product Manager: should a pin follow a replacement container of the same name on the same instance? (A) yes, by name, no migration; (B) no, pin lasts only as long as that container, documented; (C) follow-up issue, ship B now. Lead recommends A (opus/medium · 157,241 tokens · 27 tool uses · 145 s · 14 in · 17,814 out · 607,539 cache read · 142,385 cache write · 594,884 weighted) |
| 2026-12-24 12:59 | 2a Spec | Product Manager | Q1 answered: A — the pin follows a replacement container of the same name on the same instance (moved unchanged, no migration); shown with the added Pin current tag button and existing selections becoming pins, no objection |
| 2026-12-24 12:59 | 2a Spec (answer) | Lead | RESULT: DONE — Q1 answered A in spec.md (S7 reworded); plan-check --spec PASS, 17 AC; status Draft until the challenge (opus/medium · 2,444 tokens · 3 tool uses · 13 s · 8 in · 1,480 out · 316,285 cache read · 159,171 cache write · 444,372 weighted · continued) |
| 2026-12-24 13:01 | 2a Spec challenge | Devil's Advocate | VERDICT: OBJECTIONS 1 major, 8 minor — M1 pin move can revive cleared/stale pins (predecessor-only, clear stays final); m1 downgrade note for version-line tags; m2 available version for unresolvable alias; m3 pin state after upgrade; m4 which candidate reads Pinned; m5 Pin current tag edge cases; m6 lookup count wording; m7 scan mid-recreate; m8 pin change during scan (opus/medium · 127,101 tokens · 20 tool uses · 119 s · 14 in · 14,015 out · 429,701 cache read · 124,262 cache write · 493,803 weighted) |
| 2026-12-24 13:02 | 2a Spec revise (challenge) | Lead | RESULT: DONE — all 9 objections answered in the spec's Challenge section (M1, m1-m4, m6, m8 accepted; m5 partly; m7 loss accepted); plan-check --spec PASS, 18 AC (opus/medium · 11,344 tokens · 2 tool uses · 44 s · 6 in · 5,542 out · 320,683 cache read · 11,034 cache write · 115,085 weighted · continued) |
| 2026-12-24 13:09 | 2b Plan | Lead | RESULT: DONE — tier standard; plan.md and tasks.md (3 groups), spec Approved by Lead, records 0111-0113 Proposed; security area: Registry and Docker Scout calls; plan challenge due (opus/medium · 126,915 tokens · 25 tool uses · 422 s · 22 in · 40,605 out · 2,478,914 cache read · 126,744 cache write · 970,845 weighted · continued) |
