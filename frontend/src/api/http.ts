import axios, { type AxiosInstance } from 'axios'
import { toApiError } from './errors'

export interface HttpHooks {
  /** Token atual (ou null) — lido a cada requisição. */
  getToken: () => string | null
  /** Chamado quando uma rota protegida responde 401 (sessão vencida/inválida). */
  onUnauthorized: () => void
}

/** Rotas de autenticação: 401 aqui é credencial errada, não sessão vencida. */
function isAuthRoute(url: string | undefined): boolean {
  return (url ?? '').startsWith('/auth/')
}

/**
 * Cliente da API: baseURL relativa (/api), Bearer automático e erros sempre como ApiError.
 * Em dev o Vite faz proxy de /api; no Docker, o nginx.
 */
export function createHttp(hooks: HttpHooks): AxiosInstance {
  const instance = axios.create({ baseURL: '/api', timeout: 15_000 })

  instance.interceptors.request.use((config) => {
    const token = hooks.getToken()
    if (token) config.headers.Authorization = `Bearer ${token}`
    return config
  })

  instance.interceptors.response.use(undefined, (error: unknown) => {
    const apiError = toApiError(error)
    const url = axios.isAxiosError(error) ? error.config?.url : undefined
    if (apiError.status === 401 && !isAuthRoute(url)) hooks.onUnauthorized()
    return Promise.reject(apiError)
  })

  return instance
}

let hooks: HttpHooks = { getToken: () => null, onUnauthorized: () => {} }

/** Liga o cliente à sessão e ao roteador (feito no main.ts, evita dependência circular). */
export function configureHttp(value: HttpHooks): void {
  hooks = value
}

export const http = createHttp({
  getToken: () => hooks.getToken(),
  onUnauthorized: () => hooks.onUnauthorized(),
})
