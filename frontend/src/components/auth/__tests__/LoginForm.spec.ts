import { beforeEach, describe, expect, it, vi } from 'vitest'
import LoginForm from '../LoginForm.vue'
import { authApi } from '@/api/auth'
import { ApiError, NETWORK_ERROR_MESSAGE } from '@/api/errors'
import { flush, mountWithPlugins } from '@/test/mount'
import { session } from '@/test/fixtures'

vi.mock('@/api/auth', () => ({
  authApi: { login: vi.fn<typeof authApi.login>(), register: vi.fn<typeof authApi.register>() },
}))

async function setup() {
  const mounted = await mountWithPlugins(LoginForm)
  const { wrapper } = mounted
  const fill = async (email: string, password: string) => {
    await wrapper.get('#login-email').setValue(email)
    await wrapper.get('#login-password').setValue(password)
  }
  const submit = async () => {
    await wrapper.get('form').trigger('submit')
    await flush()
  }
  return { ...mounted, fill, submit }
}

describe('LoginForm', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    localStorage.clear()
  })

  it('campos vazios mostram os erros e não chamam a API', async () => {
    const { wrapper, submit } = await setup()

    await submit()

    expect(wrapper.get('#login-email-error').text()).toBe('O e-mail é obrigatório.')
    expect(wrapper.get('#login-password-error').text()).toBe('A senha é obrigatória.')
    expect(authApi.login).not.toHaveBeenCalled()
  })

  it('erros ficam ligados aos campos por aria-describedby', async () => {
    const { wrapper, submit } = await setup()

    await submit()

    expect(wrapper.get('#login-email').attributes('aria-describedby')).toBe('login-email-error')
    expect(wrapper.get('#login-password').attributes('aria-describedby')).toBe('login-password-error')
  })

  it('senha informa autocomplete para gerenciadores de senha', async () => {
    const { wrapper } = await setup()

    expect(wrapper.get('#login-password').attributes('autocomplete')).toBe('current-password')
    expect(wrapper.get('#login-email').attributes('autocomplete')).toBe('email')
  })

  it('credenciais válidas entram com e-mail normalizado e emitem success', async () => {
    vi.mocked(authApi.login).mockResolvedValue(session())
    const { wrapper, fill, submit } = await setup()

    await fill(' ANA@Mail.com ', 'Senha123')
    await submit()

    expect(authApi.login).toHaveBeenCalledWith({ email: 'ana@mail.com', password: 'Senha123' })
    expect(wrapper.emitted('success')).toHaveLength(1)
  })

  it('senha errada mostra a mensagem do servidor no formulário, sem toast', async () => {
    vi.mocked(authApi.login).mockRejectedValue(new ApiError(401, 'Não autenticado.', 'E-mail ou senha inválidos.'))
    const { wrapper, fill, submit, toast } = await setup()

    await fill('ana@mail.com', 'Errada123')
    await submit()

    expect(wrapper.text()).toContain('E-mail ou senha inválidos.')
    expect(toast.add).not.toHaveBeenCalled()
    expect(wrapper.emitted('success')).toBeUndefined()
  })

  it('erro de rede aparece só no toast', async () => {
    vi.mocked(authApi.login).mockRejectedValue(new ApiError(0, 'Falha de conexão', NETWORK_ERROR_MESSAGE))
    const { wrapper, fill, submit, toast } = await setup()

    await fill('ana@mail.com', 'Senha123')
    await submit()

    expect(toast.add).toHaveBeenCalledWith(expect.objectContaining({ severity: 'error', detail: NETWORK_ERROR_MESSAGE }))
    expect(wrapper.text()).not.toContain(NETWORK_ERROR_MESSAGE)
  })
})
