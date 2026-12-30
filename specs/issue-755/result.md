## Result, issue #755

**Tier: `docs`.** The only product file that changes is `.squad/stack.md` (*Writing tests*). It is not *Security areas* and not a command the pipeline runs (`.squad/routing.md`, *Tiers*).
**Security areas touched:** none.
**Decision record:** none. This is a test-writing rule, with no change to code or a guarantee.

### Verified facts

| Claim | Evidence | Status |
| ----- | -------- | ------ |
| An awaited click only gets past an open dialog when the handler does not await its action | XML docs of bUnit 2.15.2: `ClickAsync` returns "a task that completes when the event handler is done". | confirmed by reading |
| Today's dialog tests pass because the handler discards its task | `ObservedImageStateControl.StartAction` is `_ = RunGuardedAsync(action);`. | confirmed |
| Dialog tests still await the click today | `ObservedImageStateControlTests` (including `RunActionAsync`), `ObservedImagesRenderTests.ObservedImagesDeleteConfirmedAfterReloadRuns`, and `RuntimeContainerDetailTests.ConfirmAsync`. #754 removed the forced render, not the awaited click. | confirmed; the issue does not mention it |
| Waiting on the component forces it to render | bUnit docs: `WaitForAssertion` is attempted initially "and then each time the renderedComponent renders". A condition that no render follows is never checked again. | confirmed by reading |
| A callback completion signal works here | In `ObservedImageStateControlTests`, `Render` completes a `TaskCompletionSource` on `BusyChanged(false)`, and `WaitForCompletionAsync` waits on it with a bound. | confirmed |
| Starting a click, continuing, and awaiting it later works | `MyImageDetailRenderTests` and `RuntimeContainerDetailTests` do this (`var clickTask = … ClickAsync();`, awaited later). No test does it with a dialog yet. | confirmed for non-dialog clicks |
| The shared helpers fit the rule unchanged | `ObservedImageActionAssert.ClickAsync` returns a task, so it can be started without `await`. `AnswerDialogAsync` waits for the dialog itself. | confirmed by reading |
| A cancelled dialog raises no callback | `ObservedImageStateControl.RunAsync` returns before `BusyChanged` and `OnFinished`. The cancel test waits for the dialog to close. | confirmed |

The issue's proposal is right but has two gaps, which the note closes:
- **Unawaited click:** a click that is never awaited hides an exception from the handler, so the test awaits it after the answer.
- **Cancel:** a cancelled dialog gives no callback to wait for.

### Where the note belongs

It goes in `.squad/stack.md` only, as the issue proposes. The Tester and the Reviewer both read *Writing tests* on every launch, and a copy in `docs/UNIT_TESTS.md` would state the rule twice. *Testing Blazor components* there stays true: it says what a test asserts (the markup), while this note says how it waits.

**Options considered**
- `docs/UNIT_TESTS.md` only: lost because the issue names `stack.md` and the squad reads both.
- Both files: lost because of the duplication.
- Rewriting the existing dialog tests as well: lost because they pass against handlers that discard their task on purpose. It would also raise the tier to `tests`. The note has them move when they are changed, so no follow-up issue is needed.

### Exact edit (the orchestrator applies it)

In `.squad/stack.md`, section *Writing tests*, insert the block below after the paragraph that ends `` `StringAssert` (MSTEST0037 / MSTEST0046). `` and before `## Skeleton`, with one blank line on each side. Keep the file's CRLF line endings.

```markdown
**Dialog tests.** A bUnit test of a component that asks through a dialog constrains neither how the click handler awaits
its action nor when the component renders:

- Start the click without awaiting it (`var click = ObservedImageActionAssert.ClickAsync(…);`), answer the dialog, then
  await `click` with a time bound. bUnit's `ClickAsync` ends only when the handler is done, so a click awaited before the
  answer hangs as soon as the handler awaits the dialog; one never awaited hides the handler's exception.
- Wait for the outcome on a signal the component's callbacks complete (a `TaskCompletionSource`, as in
  `ObservedImageStateControlTests`), not with `WaitForAssertionAsync` on the component: that checks again only when the
  component renders, so it can force a `StateHasChanged` only the test needs. Wait on the markup only where the markup is
  the asserted behavior. A cancelled dialog raises no callback: wait until the dialog provider shows no dialog.

Existing tests that await the click first move to this form when they are changed.
```

No other documentation changes. There is no user-visible change, so no changelog entry, area document or `docs/ARCHITECTURE.md` edit.

### Acceptance criteria

- **AC1:** *Writing tests* in `.squad/stack.md` says a dialog test starts the click without awaiting it, answers the dialog, then awaits the click with a time bound, and gives the reason. Check: the Reviewer reads the diff against the bUnit 2.15.2 docs of `ClickAsync`.
- **AC2:** It says the outcome is awaited on a completion signal from the component's callbacks, not on a render of the component. It names the two other cases: markup that is itself the asserted behavior, and a cancelled dialog. Check: the Reviewer reads the diff against `ObservedImageStateControlTests` and `ObservedImageStateControl.RunAsync`.
- **AC3:** Every type and member the note names exists on the head, and the note does not contradict *Testing Blazor components* in `docs/UNIT_TESTS.md`. Check: the Reviewer.
- **AC4:** Outside `specs/`, only `.squad/stack.md` changes. Check: `python3 .squad/tools/scope-check.py --tier docs`, *Format check*, and `python3 .squad/tools/config-check.py` all pass (`config-check.py` passes on the current head).

**For the orchestrator:** I read the code and the bUnit docs and ran no tests. `gh api` returned 403 because I queried a wrong owner name (`thoenissen` instead of `LarsLaskowski`), so that says nothing about access to this repository. I did not read PR #754; its history here comes from the issue text.

RESULT: DONE
