import { isAxiosError } from 'axios'

/** Erro de API já traduzido de ProblemDetails (RFC 7807) para o formato usado pelas telas. */
export class ApiError extends Error {
  constructor(
    readonly status: number,
    readonly title: string,
    message: string,
    readonly fieldErrors: Record<string, string> = {},
  ) {
    super(message)
    this.name = 'ApiError'
  }
}

export const NETWORK_ERROR_MESSAGE = 'Não foi possível conectar ao servidor.'

const GATEWAY_ERRORS = new Set([502, 503, 504])

interface ProblemDetails {
  title?: string
  detail?: string
  status?: number
  errors?: Record<string, string[]>
}

function isProblemDetails(data: unknown): data is ProblemDetails {
  return typeof data === 'object' && data !== null && 'title' in data
}

function firstMessages(errors: ProblemDetails['errors']): Record<string, string> {
  const result: Record<string, string> = {}
  for (const [field, messages] of Object.entries(errors ?? {})) {
    if (Array.isArray(messages) && messages.length > 0) result[field] = String(messages[0])
  }
  return result
}

export function toApiError(error: unknown): ApiError {
  if (error instanceof ApiError) return error

  if (isAxiosError(error)) {
    const response = error.response
    if (!response) return new ApiError(0, 'Falha de conexão', NETWORK_ERROR_MESSAGE)

    if (isProblemDetails(response.data)) {
      const problem = response.data
      const title = problem.title ?? 'Erro'
      return new ApiError(response.status, title, problem.detail ?? title, firstMessages(problem.errors))
    }

    // 502/503/504 sem ProblemDetails vêm do proxy (Vite/nginx): a API está fora do ar.
    if (GATEWAY_ERRORS.has(response.status))
      return new ApiError(response.status, 'Falha de conexão', NETWORK_ERROR_MESSAGE)

    const message = `Erro inesperado (HTTP ${response.status}).`
    return new ApiError(response.status, 'Erro', message)
  }

  const message = error instanceof Error ? error.message : String(error)
  return new ApiError(0, 'Erro', message)
}
