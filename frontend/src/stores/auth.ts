import { computed, ref } from 'vue'
import { defineStore } from 'pinia'
import { authApi, type AuthResponse } from '@/api/auth'
import type { LoginInput, RegisterInput } from '@/validation/auth'
import { safeStorage } from '@/lib/storage'

export const AUTH_STORAGE_KEY = 'agenda.auth'

function isValidSession(value: unknown): value is AuthResponse {
  if (typeof value !== 'object' || value === null) return false
  const candidate = value as Partial<AuthResponse>
  return (
    typeof candidate.accessToken === 'string' &&
    typeof candidate.expiresAt === 'string' &&
    !Number.isNaN(Date.parse(candidate.expiresAt)) &&
    typeof candidate.user?.id === 'string' &&
    typeof candidate.user?.name === 'string' &&
    typeof candidate.user?.email === 'string'
  )
}

function isExpired(session: AuthResponse): boolean {
  return Date.parse(session.expiresAt) <= Date.now()
}

/** Lê a sessão salva; qualquer coisa inválida ou vencida é descartada. */
function loadSession(): { session: AuthResponse | null; expired: boolean } {
  const raw = safeStorage.get(AUTH_STORAGE_KEY)
  if (!raw) return { session: null, expired: false }
  try {
    const parsed: unknown = JSON.parse(raw)
    if (isValidSession(parsed)) {
      if (!isExpired(parsed)) return { session: parsed, expired: false }
      safeStorage.remove(AUTH_STORAGE_KEY)
      return { session: null, expired: true }
    }
  } catch {
    // JSON corrompido: trata como deslogado.
  }
  safeStorage.remove(AUTH_STORAGE_KEY)
  return { session: null, expired: false }
}

export const useAuthStore = defineStore('auth', () => {
  const initial = loadSession()
  const session = ref<AuthResponse | null>(initial.session)
  /** Sessão venceu (ao abrir o app ou com a aba aberta) e o aviso ainda não foi mostrado. */
  let expiredPending = initial.expired

  const user = computed(() => session.value?.user ?? null)
  const token = computed(() => session.value?.accessToken ?? null)
  const isAuthenticated = computed(() => session.value !== null)

  function save(value: AuthResponse) {
    session.value = value
    expiredPending = false
    safeStorage.set(AUTH_STORAGE_KEY, JSON.stringify(value))
  }

  async function login(input: LoginInput) {
    save(await authApi.login({ email: input.email, password: input.password }))
  }

  async function register(input: RegisterInput) {
    save(await authApi.register({ name: input.name, email: input.email, password: input.password }))
  }

  function logout() {
    session.value = null
    safeStorage.remove(AUTH_STORAGE_KEY)
  }

  /** Desloga se o token venceu com a aba aberta; retorna true se deslogou. */
  function dropIfExpired(): boolean {
    if (session.value && isExpired(session.value)) {
      logout()
      expiredPending = true
      return true
    }
    return false
  }

  /** Verifica a validade e informa, uma única vez, se a sessão venceu (para a tela de login explicar). */
  function takeExpiredNotice(): boolean {
    dropIfExpired()
    const notice = expiredPending
    expiredPending = false
    return notice
  }

  return { user, token, isAuthenticated, login, register, logout, dropIfExpired, takeExpiredNotice }
})
