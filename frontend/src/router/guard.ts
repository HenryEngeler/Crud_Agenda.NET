import type { RouteLocationNormalized, RouteLocationRaw } from 'vue-router'

declare module 'vue-router' {
  interface RouteMeta {
    requiresAuth?: boolean
    guestOnly?: boolean
  }
}

/** Regras de acesso (puras, para testar sem montar o roteador). */
export function authGuard(to: RouteLocationNormalized, isAuthenticated: boolean): true | RouteLocationRaw {
  if (to.meta.requiresAuth && !isAuthenticated) return { name: 'login', query: { redirect: to.fullPath } }
  if (to.meta.guestOnly && isAuthenticated) return { name: 'contacts' }
  return true
}

/** Só aceita caminhos internos (evita redirecionar para outro site após o login). */
export function safeRedirect(value: unknown): string {
  if (typeof value !== 'string' || !value.startsWith('/')) return '/'
  if (value.startsWith('//') || value.startsWith('/\\')) return '/'
  return value
}
