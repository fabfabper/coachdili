# ADR-0006: Styling / UI library — Tailwind CSS + shadcn/ui behind `shared/ui` wrappers

- **Status**: Accepted
- **Date**: 2026-12-09 (proposed 2026-12-03)

## Context
Until now the UI was built from semantic HTML, small wrappers in `frontend/src/shared/ui/` and CSS Modules with design
tokens, while the styling solution was pending. The product needs a distinctive, modern look ("liquid glass": translucent,
blurred surfaces; strong on phones, moderate on desktop), light and dark mode, and slightly different accents for the
trainer and the client area. Clients mainly use phones, so the solution must support mobile-first CSS.

## Decision
- **Tailwind CSS v4** (`@tailwindcss/vite`) + **shadcn/ui** (components copied into the repo, Radix primitives,
  `lucide-react` icons, `class-variance-authority`, `tailwind-merge`, `tw-animate-css`).
- **One central theme**: `shared/ui/tokens.css` holds every design decision — palette, the liquid-glass material
  (chrome and card level), radii, spacing, font sizes, area accents (`<html data-area="trainer|client|public">`, set by
  `AppShell`), the desktop variant (`min-width: 64rem`), dark mode (`prefers-color-scheme`) and accessibility fallbacks
  (`prefers-reduced-transparency`, `prefers-contrast`, no `backdrop-filter`). `shared/ui/theme.css` only maps these
  tokens to Tailwind (`@theme inline`) and the shadcn variable names, defines the `glass` / `glass-card` utilities and
  base styles.
- **Swappable**: the UI library stays an implementation detail of `shared/ui`:
  - shadcn primitives live in `shared/ui/shadcn/` (`components.json`); only `shared/ui` imports them.
  - Features and `app/` use the wrappers (`Button`, `TextField`, `Dialog`, `AppShell`, …) and icons from
    `shared/ui/icons.ts`, and style their own layout with **CSS Modules + theme tokens** (`--card-background`, …),
    never with Tailwind classes.
  - Enforced by ESLint: no imports of `shared/ui/shadcn`, `radix-ui`, `lucide-react`, `class-variance-authority`,
    `clsx`, `tailwind-merge` from `features/`/`app/`, and no literal `className` strings there.
  - Replacing Tailwind/shadcn therefore means rewriting `shared/ui` only; changing the look means editing `tokens.css`.
- Mobile-first stays: base classes are the phone layout; only `sm:` (40rem) and `lg:` (64rem) variants; no `max-*:`
  variants (guarded by `shared/ui/mobileFirst.test.ts`). Form controls keep native elements where they are better on
  phones (`<select>`, checkbox, date/time inputs) and at least 1rem font size.

## Consequences
- + Fast, consistent UI work with accessible primitives (Radix dialog: focus trap, inert page, Escape).
- + Theme changes (colours, glass strength, dark mode, area accents) in one file.
- + No lock-in of feature code to Tailwind/shadcn.
- − Bundle +~30 kB gzip JS (Radix dialog, tailwind-merge, icons) and ~40 kB CSS.
- − `backdrop-filter` costs GPU time on low-end phones; card blur is lighter than chrome blur, and users who prefer
  reduced transparency get solid surfaces.
- Other UI/CSS frameworks (MUI, Chakra, Mantine, Bootstrap, styled-components, …) remain forbidden.

## Options considered
1. **Tailwind CSS + shadcn/ui** — chosen.
2. Mantine — complete library, harder to give a custom glass look.
3. MUI — Material look, heavier.
4. CSS Modules + Radix/React Aria only — full control, more work; still possible later behind the same wrappers.

## Update (2026-12): flat editorial look

The liquid-glass look was replaced by a flat editorial design (Soft Linen / Harbor Navy, Candy Pink only for key
actions, condensed uppercase display type via self-hosted Oswald). The decision above is unchanged — the switch was done
in `tokens.css`, `theme.css` and the `shared/ui` wrappers only; features were untouched. See docs/frontend.md §7a.
