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
import { afterEach } from 'vitest'
import { enableAutoUnmount } from '@vue/test-utils'

enableAutoUnmount(afterEach)
afterEach(() => {
  document.body.innerHTML = ''
})
