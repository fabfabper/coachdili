import { describe, expect, it } from 'vitest';
import { resources } from './i18n';

function keys(value: unknown, prefix = ''): string[] {
  if (typeof value !== 'object' || value === null) {
    return [prefix];
  }
  return Object.entries(value).flatMap(([key, child]) =>
    keys(child, prefix ? `${prefix}.${key}` : key),
  );
}

describe('locales', () => {
  it.each(Object.keys(resources.de))('%s has the same keys in German and English', (namespace) => {
    const de = resources.de[namespace as keyof typeof resources.de];
    const en = resources.en[namespace as keyof typeof resources.en];

    expect(keys(en).sort()).toEqual(keys(de).sort());
  });
});
