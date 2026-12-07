import { describe, expect, it } from 'vitest'
import type { RouteLocationNormalized } from 'vue-router'
import { authGuard, safeRedirect } from '../guard'

function route(fullPath: string, meta: Record<string, unknown> = {}) {
  return { fullPath, meta } as unknown as RouteLocationNormalized
}

describe('authGuard', () => {
  it('rota protegida sem sessão vai para o login com redirect', () => {
    expect(authGuard(route('/?page=2', { requiresAuth: true }), false)).toEqual({
      name: 'login',
      query: { redirect: '/?page=2' },
    })
  })

  it('sessão vencida inclui expired=1 para a tela de login explicar', () => {
    expect(authGuard(route('/', { requiresAuth: true }), false, true)).toEqual({
      name: 'login',
      query: { redirect: '/', expired: '1' },
    })
  })

  it('rota de visitante com sessão vai para os contatos', () => {
    expect(authGuard(route('/login', { guestOnly: true }), true)).toEqual({ name: 'contacts' })
  })

  it('demais casos seguem', () => {
    expect(authGuard(route('/', { requiresAuth: true }), true)).toBe(true)
    expect(authGuard(route('/login', { guestOnly: true }), false)).toBe(true)
    expect(authGuard(route('/qualquer'), false)).toBe(true)
  })
})

describe('safeRedirect', () => {
  it('aceita caminhos internos', () => {
    expect(safeRedirect('/contacts?page=2')).toBe('/contacts?page=2')
  })

  it.each([['//evil.com'], ['https://evil.com'], ['/\\evil.com'], [undefined], [['/a']], ['']])(
    'rejeita %j',
    (value) => {
      expect(safeRedirect(value)).toBe('/')
    },
  )
})
