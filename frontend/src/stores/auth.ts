import { computed, ref } from 'vue'
import { defineStore } from 'pinia'
import { authApi, type AuthResponse } from '@/api/auth'
import type { LoginInput, RegisterInput } from '@/validation/auth'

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
function loadSession(): AuthResponse | null {
  try {
    const raw = localStorage.getItem(AUTH_STORAGE_KEY)
    if (!raw) return null
    const parsed: unknown = JSON.parse(raw)
    if (isValidSession(parsed) && !isExpired(parsed)) return parsed
  } catch {
    // JSON corrompido: trata como deslogado.
  }
  localStorage.removeItem(AUTH_STORAGE_KEY)
  return null
}

export const useAuthStore = defineStore('auth', () => {
  const session = ref<AuthResponse | null>(loadSession())

  const user = computed(() => session.value?.user ?? null)
  const token = computed(() => session.value?.accessToken ?? null)
  const isAuthenticated = computed(() => session.value !== null)

  function save(value: AuthResponse) {
    session.value = value
    localStorage.setItem(AUTH_STORAGE_KEY, JSON.stringify(value))
  }

  async function login(input: LoginInput) {
    save(await authApi.login({ email: input.email, password: input.password }))
  }

  async function register(input: RegisterInput) {
    save(await authApi.register({ name: input.name, email: input.email, password: input.password }))
  }

  function logout() {
    session.value = null
    localStorage.removeItem(AUTH_STORAGE_KEY)
  }

  /** Desloga se o token venceu com a aba aberta; retorna true se deslogou. */
  function dropIfExpired(): boolean {
    if (session.value && isExpired(session.value)) {
      logout()
      return true
    }
    return false
  }

  return { user, token, isAuthenticated, login, register, logout, dropIfExpired }
})
