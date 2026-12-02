# 0079: Statuses map to tones in one mapping, beside the chip colors of unconverted pages

- **Status:** Accepted
- **Date:** 2026-11-28
- **Area:** Web UI
- **Source:** Issue #452
- **Supersedes:** —

## Context

The flat refresh (#450) colors statuses from the design tokens of #451 through plain elements, not MudBlazor chips.
Today scan statuses get a MudBlazor `Color` from `UI/ScanStatusDisplayFormatter.cs`, vulnerability statuses and
severities from `UI/VulnerabilityDisplayFormatter.cs`, update states from two private copies in the runtime container
pages, and every runtime status is a fixed info chip. Issue #452 builds the shared components but converts no page:
the pages keep binding MudBlazor colors until their own sub-issues.

## Options considered

1. **A new tone type and one tone mapping in `UI/`, next to the existing formatters, which stay until no page uses
   them (chosen)** — the components get one mapping for every status kind and severity; the pages and their tests stay
   untouched. Two mappings live side by side until the page sub-issues remove the old ones.
2. **Rename `VulnerabilityDisplayFormatter` and make it return tones** — one formatter at once, but every page that
   binds its MudBlazor colors (four list pages, three detail pages, the Vulnerabilities page) would have to change
   now, which the issue rules out.
3. **Let each formatter return a tone besides its color** — no new type of mapping, but the mapping of one status
   would stay spread over three classes plus the page copies, which is what #452 removes.

## Decision

Statuses and severities map to a `StatusTone` in `UI/StatusToneFormatter.cs`, the only mapping the shared components
use; `ScanStatusDisplayFormatter` and `VulnerabilityDisplayFormatter` stay unchanged for the pages that have not
adopted the components. The tones of each value are stated in [Web UI](../areas/web-ui.md).

## Consequences

Until the last page sub-issue of #450, a scan status can be colored by both mappings, and they differ for `Pending`
(orange in the old one, neutral in the new one; the application never stores it) and for update states and
vulnerability statuses the old mappings default to blue. Each page sub-issue removes the page's private mappings, and
the last one (#459) deletes the two old formatters with their tests, leaving `StatusToneFormatter` as the only mapping.
