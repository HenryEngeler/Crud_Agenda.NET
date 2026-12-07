import { fileURLToPath } from 'node:url'
import { mergeConfig, defineConfig, configDefaults } from 'vitest/config'
import viteConfig from './vite.config.ts'

export default mergeConfig(
  viteConfig,
  defineConfig({
    test: {
      environment: 'jsdom',
      exclude: [...configDefaults.exclude, 'e2e/**'],
      root: fileURLToPath(new URL('./', import.meta.url)),
      passWithNoTests: true,
      setupFiles: ['./src/test/setup.ts'],
      // Node ≥ 25: desliga o localStorage experimental do Node (o jsdom fornece o seu).
      execArgv: ['--no-experimental-webstorage'],
      coverage: {
        provider: 'v8',
        reporter: ['text-summary', 'text', 'html'],
        reportsDirectory: 'coverage',
        include: ['src/**/*.{ts,vue}'],
        exclude: ['src/main.ts', 'src/locale/**', 'src/test/**', 'src/**/__tests__/**', 'src/**/*.d.ts'],
        thresholds: { lines: 80, functions: 80 },
      },
      restoreMocks: true,
    },
  }),
)
