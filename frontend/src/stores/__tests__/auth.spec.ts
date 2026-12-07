import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { AUTH_STORAGE_KEY, useAuthStore } from '../auth'
import { authApi, type AuthResponse } from '@/api/auth'

vi.mock('@/api/auth', () => ({
  authApi: { login: vi.fn<typeof authApi.login>(), register: vi.fn<typeof authApi.register>() },
}))

function session(minutesToExpire = 60): AuthResponse {
  return {
    accessToken: 'token-abc',
    expiresAt: new Date(Date.now() + minutesToExpire * 60_000).toISOString(),
    user: { id: 'u1', name: 'Ana Souza', email: 'ana@mail.com' },
  }
}

describe('useAuthStore', () => {
  beforeEach(() => {
    localStorage.clear()
    setActivePinia(createPinia())
  })

  it('sem sessão salva começa deslogado', () => {
    const auth = useAuthStore()

    expect(auth.isAuthenticated).toBe(false)
    expect(auth.token).toBeNull()
  })

  it('restaura sessão válida do localStorage', () => {
    localStorage.setItem(AUTH_STORAGE_KEY, JSON.stringify(session()))

    const auth = useAuthStore()

    expect(auth.isAuthenticated).toBe(true)
    expect(auth.user?.name).toBe('Ana Souza')
    expect(auth.token).toBe('token-abc')
  })

  it.each([
    ['expirada', JSON.stringify(session(-1))],
    ['JSON corrompido', '{nao-e-json'],
    ['formato inesperado', JSON.stringify({ token: 'x' })],
    ['data inválida', JSON.stringify({ ...session(), expiresAt: 'ontem' })],
  ])('sessão %s é descartada', (_, stored) => {
    localStorage.setItem(AUTH_STORAGE_KEY, stored)

    const auth = useAuthStore()

    expect(auth.isAuthenticated).toBe(false)
    expect(localStorage.getItem(AUTH_STORAGE_KEY)).toBeNull()
  })

  it('login salva a sessão', async () => {
    vi.mocked(authApi.login).mockResolvedValue(session())
    const auth = useAuthStore()

    await auth.login({ email: 'ana@mail.com', password: 'Senha123' })

    expect(authApi.login).toHaveBeenCalledWith({ email: 'ana@mail.com', password: 'Senha123' })
    expect(auth.isAuthenticated).toBe(true)
    expect(JSON.parse(localStorage.getItem(AUTH_STORAGE_KEY)!).accessToken).toBe('token-abc')
  })

  it('register envia só nome, e-mail e senha', async () => {
    vi.mocked(authApi.register).mockResolvedValue(session())
    const auth = useAuthStore()

    await auth.register({ name: 'Ana Souza', email: 'ana@mail.com', password: 'Senha123', confirmPassword: 'Senha123' })

    expect(authApi.register).toHaveBeenCalledWith({ name: 'Ana Souza', email: 'ana@mail.com', password: 'Senha123' })
    expect(auth.user?.email).toBe('ana@mail.com')
  })

  it('logout limpa estado e storage', () => {
    localStorage.setItem(AUTH_STORAGE_KEY, JSON.stringify(session()))
    const auth = useAuthStore()

    auth.logout()

    expect(auth.isAuthenticated).toBe(false)
    expect(localStorage.getItem(AUTH_STORAGE_KEY)).toBeNull()
  })

  it('dropIfExpired desloga quando o token venceu com a aba aberta', () => {
    vi.useFakeTimers()
    try {
      localStorage.setItem(AUTH_STORAGE_KEY, JSON.stringify(session(1)))
      const auth = useAuthStore()
      expect(auth.dropIfExpired()).toBe(false)

      vi.advanceTimersByTime(2 * 60_000)

      expect(auth.dropIfExpired()).toBe(true)
      expect(auth.isAuthenticated).toBe(false)
    } finally {
      vi.useRealTimers()
    }
  })

  it('takeExpiredNotice avisa uma vez quando a sessão salva já tinha vencido', () => {
    localStorage.setItem(AUTH_STORAGE_KEY, JSON.stringify(session(-1)))
    const auth = useAuthStore()

    expect(auth.takeExpiredNotice()).toBe(true)
    expect(auth.takeExpiredNotice()).toBe(false)
  })

  it('takeExpiredNotice avisa quando o token vence com a aba aberta', () => {
    vi.useFakeTimers()
    try {
      localStorage.setItem(AUTH_STORAGE_KEY, JSON.stringify(session(1)))
      const auth = useAuthStore()
      expect(auth.takeExpiredNotice()).toBe(false)

      vi.advanceTimersByTime(2 * 60_000)

      expect(auth.takeExpiredNotice()).toBe(true)
      expect(auth.isAuthenticated).toBe(false)
    } finally {
      vi.useRealTimers()
    }
  })

  it('takeExpiredNotice não avisa sem sessão nem após logout manual', () => {
    localStorage.setItem(AUTH_STORAGE_KEY, JSON.stringify(session()))
    const auth = useAuthStore()

    auth.logout()

    expect(auth.takeExpiredNotice()).toBe(false)
  })
})

describe('useAuthStore com armazenamento bloqueado', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    const denied = () => {
      throw new DOMException('Acesso negado', 'SecurityError')
    }
    vi.spyOn(Storage.prototype, 'getItem').mockImplementation(denied)
    vi.spyOn(Storage.prototype, 'setItem').mockImplementation(denied)
    vi.spyOn(Storage.prototype, 'removeItem').mockImplementation(denied)
  })

  afterEach(() => vi.restoreAllMocks())

  it('abre deslogado sem quebrar e mantém a sessão em memória', async () => {
    vi.mocked(authApi.login).mockResolvedValue(session())
    const auth = useAuthStore()
    expect(auth.isAuthenticated).toBe(false)

    await auth.login({ email: 'ana@mail.com', password: 'Senha123' })
    expect(auth.isAuthenticated).toBe(true)

    expect(() => auth.logout()).not.toThrow()
    expect(auth.isAuthenticated).toBe(false)
  })
})
