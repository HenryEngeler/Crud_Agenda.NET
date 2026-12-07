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
      restoreMocks: true,
    },
  }),
)
