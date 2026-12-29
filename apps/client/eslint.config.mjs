import nextVitals from 'eslint-config-next/core-web-vitals';
import nextTs from 'eslint-config-next/typescript';
import { defineConfig, globalIgnores } from 'eslint/config';

const eslintConfig = defineConfig([
  ...nextVitals,
  ...nextTs,
  {
    languageOptions: {
      ecmaVersion: 'latest',
    },
    rules: {
      '@typescript-eslint/no-magic-numbers': [
        'error',
        {
          ignore: [0, 1, 2],
          ignoreEnums: true,
          ignoreReadonlyClassProperties: true,
        },
      ],
      curly: ['error', 'multi-line', 'consistent'],
      'dot-notation': 'error',
      eqeqeq: 'error',
      'max-nested-callbacks': ['error', { max: 4 }],
      'no-empty-function': 'error',
      'no-eval': 'error',
      'no-inline-comments': 'error',
      'no-lonely-if': 'error',
      'no-magic-numbers': 'off',
      'no-multi-assign': 'error',
      'no-negated-condition': 'error',
      'no-nested-ternary': 'error',
      'no-new': 'error',
      'no-new-wrappers': 'error',
      'no-param-reassign': 'error',
      'no-sequences': 'error',
      'no-shadow': ['error', { allow: ['err', 'resolve', 'reject'] }],
      'no-throw-literal': 'error',
      'no-useless-catch': 'error',
      'no-useless-computed-key': 'error',
      'no-useless-concat': 'error',
      'no-useless-constructor': 'error',
      'no-useless-rename': 'error',
      'no-useless-return': 'error',
      'no-var': 'error',
      'no-with': 'error',
      'object-shorthand': ['error', 'always', { avoidQuotes: true }],
      'operator-assignment': ['error', 'always'],
      'prefer-const': 'error',
      'prefer-destructuring': [
        'error',
        {
          array: true,
          object: true,
        },
      ],
      'prefer-exponentiation-operator': 'error',
      'prefer-named-capture-group': 'error',
      'prefer-object-spread': 'error',
      'prefer-promise-reject-errors': 'error',
      'prefer-regex-literals': ['error', { disallowRedundantWrapping: true }],
      'prefer-rest-params': 'error',
      'prefer-template': 'error',
      'require-await': 'error',
      'sort-keys': 'error',
      yoda: 'error',
    },
  },
  {
    files: [
      'src/**/*.ts',
      'src/**/*.tsx',
      'test/**/*.ts',
      'test/**/*.mts',
      'test/**/*.tsx',
    ],
    languageOptions: { parserOptions: { projectService: true } },
    rules: {
      '@typescript-eslint/no-base-to-string': 'error',
      '@typescript-eslint/no-deprecated': 'error',
      '@typescript-eslint/require-array-sort-compare': [
        'error',
        { ignoreStringArrays: false },
      ],
    },
  },
  {
    files: ['**/*.{jsx,tsx}'],
    rules: {
      'jsx-a11y/no-redundant-roles': 'error',
      'react/jsx-child-element-spacing': 'error',
    },
  },
  {
    files: ['src/features/catalog-administration/**/*.tsx'],
    rules: { 'react/jsx-no-leaked-render': 'error' },
  },
  {
    files: ['src/features/**/*.tsx'],
    rules: {
      'jsx-a11y/no-noninteractive-element-interactions': ['error', {}],
      'jsx-a11y/prefer-tag-over-role': 'error',
    },
  },
  globalIgnores([
    // Default ignores of eslint-config-next:
    '.next/**',
    'out/**',
    'build/**',
    'playwright-report/**',
    'test-results/**',
    'next-env.d.ts',
    'src/infrastructure/protos_generated/**',
    'src/infrastructure/openapi_generated/**',
  ]),
]);

export default eslintConfig;
