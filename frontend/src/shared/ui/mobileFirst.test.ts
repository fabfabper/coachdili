/// <reference types="node" />
import { readdirSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { describe, expect, it } from 'vitest';

// Mobile-first guard (docs/frontend.md §7): styles start at phone size and only widen with min-width queries.
// Read from disk because Vitest stubs CSS modules, even with `?raw`.
const srcDir = join(import.meta.dirname, '..', '..');
const stylesheets = readdirSync(srcDir, { recursive: true, encoding: 'utf8' })
  .filter((file) => file.endsWith('.css'))
  .map((file) => [file, readFileSync(join(srcDir, file), 'utf8')] as const);

const desktopFirstQuery = /@media[^{]*(max-width|width\s*<)/i;

// Tailwind's `max-sm:`, `max-lg:`, `max-[…]:` variants compile to max-width queries too.
const components = readdirSync(srcDir, { recursive: true, encoding: 'utf8' })
  .filter(
    (file) => /\.tsx?$/.test(file) && !file.endsWith('.test.ts') && !file.endsWith('.test.tsx'),
  )
  .map((file) => [file, readFileSync(join(srcDir, file), 'utf8')] as const);

const desktopFirstVariant = /(^|[\s"'`])max-(sm|md|lg|xl|2xl|\[[^\]]*\]):/;

describe('stylesheets', () => {
  it('are found', () => {
    expect(stylesheets.length).toBeGreaterThan(0);
  });

  it.each(stylesheets)('%s uses only min-width media queries', (_file, css) => {
    expect(css).not.toMatch(desktopFirstQuery);
  });

  it('and components use no max-width Tailwind variants', () => {
    const offenders = components
      .filter(([, source]) => desktopFirstVariant.test(source))
      .map(([file]) => file);

    expect(offenders).toEqual([]);
  });
});
