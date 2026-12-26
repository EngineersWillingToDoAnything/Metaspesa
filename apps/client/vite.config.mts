import path from 'node:path';

import { configDefaults, defineConfig } from 'vitest/config';

export default defineConfig({
  resolve: {
    alias: {
      '@': path.resolve(import.meta.dirname, './src/'),
      '@/generated-protos': path.resolve(
        import.meta.dirname,
        './src/infrastructure/protos_generated',
      ),
      '@/generated-protos/markets': path.resolve(
        import.meta.dirname,
        './src/infrastructure/protos_generated/Metaspesa/Protos/Markets/',
      ),
      '@/generated-protos/shopping': path.resolve(
        import.meta.dirname,
        './src/infrastructure/protos_generated/Metaspesa/Protos/Shopping/',
      ),
      'server-only': 'next/dist/compiled/server-only/empty.js',
    },
  },
  test: {
    exclude: [...configDefaults.exclude, 'test/e2e/**'],
    setupFiles: ['./test/component/setup.ts'],
  },
});
