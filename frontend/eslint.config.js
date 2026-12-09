import { existsSync, readdirSync } from 'node:fs';
import js from '@eslint/js';
import { defineConfig, globalIgnores } from 'eslint/config';
import prettier from 'eslint-config-prettier';
import i18next from 'eslint-plugin-i18next';
import { importX } from 'eslint-plugin-import-x';
import jsxA11y from 'eslint-plugin-jsx-a11y';
import reactHooks from 'eslint-plugin-react-hooks';
import reactRefresh from 'eslint-plugin-react-refresh';
import globals from 'globals';
import tseslint from 'typescript-eslint';

const featuresDir = new URL('./src/features', import.meta.url);
const features = existsSync(featuresDir)
  ? readdirSync(featuresDir, { withFileTypes: true })
      .filter((entry) => entry.isDirectory())
      .map((entry) => entry.name)
  : [];

// docs/frontend.md §2: shared/ never imports features/ or app/; features (and app) reach other features
// only through the feature's public index.ts.
const boundaryZones = [
  {
    target: './src/shared',
    from: ['./src/features', './src/app'],
    message: 'shared/ must not depend on features/ or app/.',
  },
  // ADR-0006: shadcn/ui primitives are an implementation detail of the shared/ui wrappers.
  {
    target: ['./src/features', './src/app'],
    from: './src/shared/ui/shadcn',
    message: 'Use the wrappers in shared/ui instead of shadcn/ui primitives (ADR-0006).',
  },
  ...features.flatMap((feature) =>
    [
      './src/app',
      ...features.filter((other) => other !== feature).map((other) => `./src/features/${other}`),
    ].map((target) => ({
      target,
      from: `./src/features/${feature}`,
      except: ['./index.ts'],
      message: `Import "${feature}" only through its public API (features/${feature}/index.ts).`,
    })),
  ),
];

export default defineConfig([
  globalIgnores(['dist', 'coverage', 'src/shared/api/schema.d.ts']),
  {
    files: ['**/*.{ts,tsx}'],
    extends: [
      js.configs.recommended,
      tseslint.configs.strictTypeChecked,
      tseslint.configs.stylisticTypeChecked,
      reactHooks.configs.flat.recommended,
      reactRefresh.configs.vite,
      jsxA11y.flatConfigs.recommended,
      importX.flatConfigs.recommended,
      importX.flatConfigs.typescript,
    ],
    languageOptions: {
      globals: globals.browser,
      parserOptions: {
        projectService: true,
        tsconfigRootDir: import.meta.dirname,
      },
    },
    settings: {
      'import-x/resolver': { typescript: true, node: true },
    },
    rules: {
      'import-x/no-restricted-paths': ['error', { zones: boundaryZones }],
      'import-x/no-default-export': 'error',
      '@typescript-eslint/restrict-template-expressions': ['error', { allowNumber: true }],
    },
  },
  {
    files: ['src/**/*.tsx'],
    ignores: ['src/**/*.test.tsx', 'src/test/**'],
    extends: [i18next.configs['flat/recommended']],
    rules: {
      'i18next/no-literal-string': ['error', { mode: 'jsx-only' }],
    },
  },
  {
    // ADR-0006: features and app stay independent of the UI library, so it can be swapped in shared/ui only.
    files: ['src/features/**/*.{ts,tsx}', 'src/app/**/*.{ts,tsx}'],
    ignores: ['src/**/*.test.{ts,tsx}'],
    rules: {
      'no-restricted-imports': [
        'error',
        {
          patterns: [
            {
              group: [
                'radix-ui',
                '@radix-ui/*',
                'lucide-react',
                'class-variance-authority',
                'clsx',
                'tailwind-merge',
              ],
              message: 'Use the wrappers and icons in shared/ui (ADR-0006).',
            },
          ],
        },
      ],
      'no-restricted-syntax': [
        'error',
        {
          selector: "JSXAttribute[name.name='className'] Literal[value=/[a-z]/i]",
          message:
            'Style features with CSS Modules and theme tokens; Tailwind classes belong in shared/ui (ADR-0006).',
        },
        {
          selector:
            "JSXAttribute[name.name='className'] TemplateLiteral > TemplateElement[value.raw=/[a-z]/]",
          message:
            'Style features with CSS Modules and theme tokens; Tailwind classes belong in shared/ui (ADR-0006).',
        },
      ],
    },
  },
  {
    // Vendored shadcn/ui primitives: `data-slot` attributes and exported variants are part of their design.
    files: ['src/shared/ui/shadcn/**/*.tsx'],
    rules: {
      'i18next/no-literal-string': 'off',
      'react-refresh/only-export-components': 'off',
    },
  },
  {
    // Route modules are lazy-loaded via their default export; config files need one by convention.
    files: ['src/**/*Page.tsx', '*.config.{js,ts}'],
    rules: { 'import-x/no-default-export': 'off' },
  },
  {
    files: ['*.config.{js,ts}'],
    languageOptions: { globals: globals.node },
  },
  {
    files: ['**/*.js'],
    extends: [tseslint.configs.disableTypeChecked],
  },
  prettier,
]);
