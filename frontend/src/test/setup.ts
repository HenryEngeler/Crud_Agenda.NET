/**
 * Node ≥ 25 expõe um localStorage experimental no global que fica indefinido sem
 * --localstorage-file e esconde o do jsdom. Aqui religamos o Storage do jsdom.
 */
const dom = (globalThis as { jsdom?: { window: Window } }).jsdom

for (const key of ['localStorage', 'sessionStorage'] as const) {
  if (dom && !globalThis[key]) {
    Object.defineProperty(globalThis, key, { value: dom.window[key], configurable: true, writable: true })
  }
}

// Desmonta os componentes montados com attachTo entre os testes (Dialog/Drawer usam teleport no body).
import { afterEach, beforeEach } from 'vitest'
import { enableAutoUnmount } from '@vue/test-utils'

enableAutoUnmount(afterEach)
// Limpa sobras (ex.: overlays do PrimeVue) antes de cada teste — depois do desmonte, nunca antes.
beforeEach(() => {
  document.body.innerHTML = ''
})

// jsdom não implementa matchMedia (usado pela DataTable e pelo tema).
if (typeof window.matchMedia !== 'function') {
  window.matchMedia = (query: string) =>
    ({
      matches: false,
      media: query,
      onchange: null,
      addEventListener: () => {},
      removeEventListener: () => {},
      addListener: () => {},
      removeListener: () => {},
      dispatchEvent: () => false,
    }) as MediaQueryList
}
