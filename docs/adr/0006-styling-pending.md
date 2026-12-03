# ADR-0006: Styling / UI library

- **Status**: **Pending** — decision needed from product owner
- **Date**: 2026-12-03

## Context
The visual design and styling approach are not decided yet. Agents must not lock the project into a styling solution prematurely, but features need usable UI.

## Interim rules (until this ADR is accepted)
- Do **not** add CSS frameworks or component libraries (Tailwind, MUI, Chakra, Mantine, Bootstrap, shadcn/ui, styled-components, …).
- Build UI from semantic HTML via small wrappers in `frontend/src/shared/ui/` (`Button`, `TextField`, `Select`, `Dialog`, `Table`, `Card`, `PageLayout`, …). Feature code uses only these wrappers, never raw styled elements — so the styling solution can be swapped in one place later.
- Minimal styling via a single global stylesheet with CSS custom properties (design tokens: colors, spacing, radius, font sizes) in `shared/ui/tokens.css`, plus CSS Modules for wrapper components if needed.
- Accessibility requirements apply regardless (labels, focus states, contrast).
- Mobile-first applies regardless: base styles for phones, `min-width` media queries only (see [frontend.md](../frontend.md) §7). Any chosen solution must support this.

## Options to decide between
1. **Tailwind CSS + shadcn/ui (Radix primitives)** — fast to build, components copied into the repo, very agent-friendly, good a11y.
2. **Mantine** — complete component library incl. date pickers/calendar-ish components, less custom design work.
3. **MUI** — mature, Material look, heavier.
4. **CSS Modules + Radix/React Aria primitives** — full design control, more work.

Considerations: mobile-first, calendar/date picking UI, PWA bundle size, need for a custom brand look.

## Decision
_TBD._ When decided: set Status to Accepted, document the choice and migrate `shared/ui/` wrappers.
