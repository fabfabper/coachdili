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

describe('stylesheets', () => {
  it('are found', () => {
    expect(stylesheets.length).toBeGreaterThan(0);
  });

  it.each(stylesheets)('%s uses only min-width media queries', (_file, css) => {
    expect(css).not.toMatch(desktopFirstQuery);
  });
});
