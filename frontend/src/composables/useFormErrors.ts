import { ref } from 'vue'
import type { z } from 'zod'
import { fieldErrors } from '@/validation/rules'
import { toApiError, type ApiError } from '@/api/errors'

/** Erros de um formulário: por campo (Zod ou API) e uma mensagem geral. */
export function useFormErrors() {
  const errors = ref<Record<string, string>>({})
  const formError = ref<string | null>(null)

  function reset() {
    errors.value = {}
    formError.value = null
  }

  /** Valida com o schema; retorna os dados já normalizados ou null (com os erros preenchidos). */
  function validate<S extends z.ZodType>(schema: S, values: unknown): z.output<S> | null {
    reset()
    const result = schema.safeParse(values)
    if (result.success) return result.data
    errors.value = fieldErrors(result.error)
    return null
  }

  /**
   * Distribui um erro da API: erros por campo → campos; 409 → `conflictField` (se informado);
   * resto → mensagem geral. Retorna o ApiError para quem quiser reagir (ex.: toast de rede).
   */
  function applyApiError(error: unknown, conflictField?: string): ApiError {
    reset()
    const apiError = toApiError(error)
    if (Object.keys(apiError.fieldErrors).length > 0) errors.value = { ...apiError.fieldErrors }
    else if (apiError.status === 409 && conflictField) errors.value = { [conflictField]: apiError.message }
    else formError.value = apiError.message
    return apiError
  }

  return { errors, formError, reset, validate, applyApiError }
}
