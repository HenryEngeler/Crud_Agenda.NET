import { AxiosError, AxiosHeaders, type AxiosResponse } from 'axios'
import { describe, expect, it } from 'vitest'
import { ApiError, toApiError } from '../errors'

function httpError(status: number, data: unknown): AxiosError {
  const config = { headers: new AxiosHeaders() }
  const response = { status, data, statusText: '', headers: {}, config } as AxiosResponse
  return new AxiosError(`HTTP ${status}`, 'ERR_BAD_RESPONSE', config, {}, response)
}

describe('toApiError', () => {
  it('400 com erros por campo usa a primeira mensagem de cada campo', () => {
    const error = toApiError(
      httpError(400, { title: 'Dados inválidos.', status: 400, errors: { name: ['a', 'b'], email: ['c'] } }),
    )

    expect(error).toBeInstanceOf(ApiError)
    expect(error.status).toBe(400)
    expect(error.fieldErrors).toEqual({ name: 'a', email: 'c' })
    expect(error.message).toBe('Dados inválidos.')
  })

  it('usa o detail como mensagem quando existe', () => {
    const error = toApiError(
      httpError(401, { title: 'Não autenticado.', status: 401, detail: 'E-mail ou senha inválidos.' }),
    )

    expect(error.status).toBe(401)
    expect(error.title).toBe('Não autenticado.')
    expect(error.message).toBe('E-mail ou senha inválidos.')
  })

  it('409 sem errors não tem erros por campo', () => {
    const error = toApiError(httpError(409, { title: 'Conflito.', status: 409, detail: 'Já existe.' }))

    expect(error.fieldErrors).toEqual({})
    expect(error.message).toBe('Já existe.')
  })

  it('erro de rede vira status 0 com mensagem de conexão', () => {
    const error = toApiError(new AxiosError('Network Error', 'ERR_NETWORK'))

    expect(error.status).toBe(0)
    expect(error.message).toBe('Não foi possível conectar ao servidor.')
  })

  it('resposta que não é ProblemDetails vira mensagem genérica com o status', () => {
    const error = toApiError(httpError(500, '<html>Internal Server Error</html>'))

    expect(error.status).toBe(500)
    expect(error.message).toBe('Erro inesperado (HTTP 500).')
  })

  it.each([502, 503, 504])('%i do proxy (API fora do ar) vira mensagem de conexão', (status) => {
    const error = toApiError(httpError(status, status === 502 ? '' : '<html>Bad Gateway</html>'))

    expect(error.status).toBe(status)
    expect(error.message).toBe('Não foi possível conectar ao servidor.')
  })

  it('erro comum preserva a mensagem', () => {
    const error = toApiError(new Error('x'))

    expect(error.status).toBe(0)
    expect(error.message).toBe('x')
  })

  it('ApiError existente é devolvido como está', () => {
    const original = new ApiError(404, 'Recurso não encontrado.', 'Contato não encontrado.')

    expect(toApiError(original)).toBe(original)
  })
})
