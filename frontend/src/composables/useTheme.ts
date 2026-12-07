import { ref } from 'vue'
import { safeStorage } from '@/lib/storage'

const STORAGE_KEY = 'agenda.theme'
const DARK_CLASS = 'app-dark'

const isDark = ref(false)

function apply(dark: boolean) {
  isDark.value = dark
  document.documentElement.classList.toggle(DARK_CLASS, dark)
}

/** Tema claro/escuro: salvo no navegador; na primeira visita segue a preferência do sistema. */
export function useTheme() {
  function init() {
    const saved = safeStorage.get(STORAGE_KEY)
    const prefersDark = window.matchMedia?.('(prefers-color-scheme: dark)').matches ?? false
    apply(saved ? saved === 'dark' : prefersDark)
  }

  function toggle() {
    apply(!isDark.value)
    safeStorage.set(STORAGE_KEY, isDark.value ? 'dark' : 'light')
  }

  return { isDark, init, toggle }
}
