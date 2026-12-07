import { describe, expect, it, vi } from 'vitest'
import { ref } from 'vue'
import type { Router } from 'vue-router'
import { handleUnauthorized } from '../unauthorized'

function fakes(routeName: string, fullPath: string, authenticated = true) {
  const auth = {
    isAuthenticated: authenticated,
    logout: vi.fn<() => void>(() => {
      auth.isAuthenticated = false
    }),
  }
  const router = {
    currentRoute: ref({ name: routeName, fullPath }),
    push: vi.fn<Router['push']>().mockResolvedValue(undefined),
  } as unknown as Router & { push: ReturnType<typeof vi.fn> }
  return { auth, router }
}

describe('handleUnauthorized', () => {
  it('desloga e vai ao login com redirect e aviso de sessão expirada', () => {
    const { auth, router } = fakes('contacts', '/?page=2')

    handleUnauthorized(auth, router)

    expect(auth.logout).toHaveBeenCalledOnce()
    expect(router.push).toHaveBeenCalledWith({ name: 'login', query: { redirect: '/?page=2', expired: '1' } })
  })

  it('vários 401 simultâneos navegam uma única vez (o aviso não se perde)', () => {
    const { auth, router } = fakes('contacts', '/')

    handleUnauthorized(auth, router)
    handleUnauthorized(auth, router)
    handleUnauthorized(auth, router)

    expect(auth.logout).toHaveBeenCalledOnce()
    expect(router.push).toHaveBeenCalledOnce()
  })

  it('sem sessão não faz nada', () => {
    const { auth, router } = fakes('contacts', '/', false)

    handleUnauthorized(auth, router)

    expect(router.push).not.toHaveBeenCalled()
  })

  it('já no login só desloga', () => {
    const { auth, router } = fakes('login', '/login')

    handleUnauthorized(auth, router)

    expect(auth.logout).toHaveBeenCalledOnce()
    expect(router.push).not.toHaveBeenCalled()
  })
})
