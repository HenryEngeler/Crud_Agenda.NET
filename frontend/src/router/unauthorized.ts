import type { Router } from 'vue-router'

interface SessionLike {
  readonly isAuthenticated: boolean
  logout(): void
}

/**
 * Reação a um 401 de rota protegida (token vencido/inválido): sai e vai ao login avisando que a
 * sessão expirou. Só a primeira de várias respostas simultâneas age — as demais já encontram a
 * sessão encerrada, então o aviso e o destino não se perdem.
 */
export function handleUnauthorized(auth: SessionLike, router: Router): void {
  if (!auth.isAuthenticated) return
  auth.logout()

  const current = router.currentRoute.value
  if (current.name === 'login') return
  void router.push({ name: 'login', query: { redirect: current.fullPath, expired: '1' } })
}
