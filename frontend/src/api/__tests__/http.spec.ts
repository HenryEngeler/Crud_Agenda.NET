import { AxiosError, type AxiosAdapter, type AxiosResponse, type InternalAxiosRequestConfig } from 'axios'
import { describe, expect, it, vi } from 'vitest'
import { createHttp } from '../http'
import { ApiError } from '../errors'

function respond(status: number, data: unknown = {}): AxiosAdapter {
  return async (config: InternalAxiosRequestConfig) => {
    const response = { status, data, statusText: '', headers: {}, config } as AxiosResponse
    if (status >= 400) throw new AxiosError(`HTTP ${status}`, 'ERR_BAD_REQUEST', config, {}, response)
    return response
  }
}

function setup(token: string | null, adapter: AxiosAdapter) {
  const onUnauthorized = vi.fn<() => void>()
  const http = createHttp({ getToken: () => token, onUnauthorized })
  http.defaults.adapter = adapter
  return { http, onUnauthorized }
}

describe('createHttp', () => {
  it('usa /api como base e injeta o Bearer quando há token', async () => {
    let seen: InternalAxiosRequestConfig | undefined
    const { http } = setup('abc', async (config) => {
      seen = config
      return respond(200)(config)
    })

    await http.get('/contacts')

    expect(seen?.baseURL).toBe('/api')
    expect(seen?.headers.Authorization).toBe('Bearer abc')
  })

  it('não injeta Authorization sem token', async () => {
    let seen: InternalAxiosRequestConfig | undefined
    const { http } = setup(null, async (config) => {
      seen = config
      return respond(200)(config)
    })

    await http.get('/contacts')

    expect(seen?.headers.Authorization).toBeUndefined()
  })

  it('401 numa rota protegida chama onUnauthorized e rejeita com ApiError', async () => {
    const { http, onUnauthorized } = setup('abc', respond(401, { title: 'Não autenticado.', status: 401 }))

    const error = await http.get('/contacts').catch((e: unknown) => e)

    expect(error).toBeInstanceOf(ApiError)
    expect((error as ApiError).status).toBe(401)
    expect(onUnauthorized).toHaveBeenCalledTimes(1)
  })

  it('401 em /auth/* não desloga (é senha errada, não sessão vencida)', async () => {
    const { http, onUnauthorized } = setup(
      null,
      respond(401, { title: 'Não autenticado.', detail: 'E-mail ou senha inválidos.' }),
    )

    const error = (await http.post('/auth/login', {}).catch((e: unknown) => e)) as ApiError

    expect(error.message).toBe('E-mail ou senha inválidos.')
    expect(onUnauthorized).not.toHaveBeenCalled()
  })

  it('400 rejeita com erros por campo', async () => {
    const { http } = setup(
      'abc',
      respond(400, { title: 'Dados inválidos.', errors: { name: ['O nome é obrigatório.'] } }),
    )

    const error = (await http.post('/contacts', {}).catch((e: unknown) => e)) as ApiError

    expect(error.fieldErrors).toEqual({ name: 'O nome é obrigatório.' })
  })
})
