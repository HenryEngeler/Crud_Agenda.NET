import { beforeEach, describe, expect, it, vi } from 'vitest'
import RegisterForm from '../RegisterForm.vue'
import { authApi } from '@/api/auth'
import { ApiError } from '@/api/errors'
import { flush, mountWithPlugins } from '@/test/mount'
import { session } from '@/test/fixtures'

vi.mock('@/api/auth', () => ({
  authApi: { login: vi.fn<typeof authApi.login>(), register: vi.fn<typeof authApi.register>() },
}))

const FIELDS = ['register-name', 'register-email', 'register-password', 'register-confirm'] as const

async function setup() {
  const mounted = await mountWithPlugins(RegisterForm)
  const { wrapper } = mounted
  const fill = async (values: Partial<Record<(typeof FIELDS)[number], string>>) => {
    for (const [id, value] of Object.entries(values)) await wrapper.get(`#${id}`).setValue(value)
  }
  const submit = async () => {
    await wrapper.get('form').trigger('submit')
    await flush()
  }
  return { ...mounted, fill, submit }
}

const valid = {
  'register-name': 'Ana Souza',
  'register-email': 'ana@mail.com',
  'register-password': 'Senha123',
  'register-confirm': 'Senha123',
}

describe('RegisterForm', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    localStorage.clear()
  })

  it('cadastra com os dados normalizados e emite success', async () => {
    vi.mocked(authApi.register).mockResolvedValue(session())
    const { wrapper, fill, submit } = await setup()

    await fill({ ...valid, 'register-name': '  Ana   Souza ' })
    await submit()

    expect(authApi.register).toHaveBeenCalledWith({ name: 'Ana Souza', email: 'ana@mail.com', password: 'Senha123' })
    expect(wrapper.emitted('success')).toHaveLength(1)
  })

  it('senhas diferentes mostram erro na confirmação', async () => {
    const { wrapper, fill, submit } = await setup()

    await fill({ ...valid, 'register-confirm': 'Senha124' })
    await submit()

    expect(wrapper.get('#register-confirm-error').text()).toBe('As senhas não conferem.')
    expect(authApi.register).not.toHaveBeenCalled()
  })

  it('senha só com espaços é tratada como vazia', async () => {
    const { wrapper, fill, submit } = await setup()

    await fill({ ...valid, 'register-password': '        ', 'register-confirm': '        ' })
    await submit()

    expect(wrapper.get('#register-password-error').text()).toBe('A senha é obrigatória.')
  })

  it('e-mail já cadastrado (409) aparece no campo e-mail', async () => {
    vi.mocked(authApi.register).mockRejectedValue(new ApiError(409, 'Conflito.', 'Já existe uma conta com este e-mail.'))
    const { wrapper, fill, submit } = await setup()

    await fill(valid)
    await submit()

    expect(wrapper.get('#register-email-error').text()).toBe('Já existe uma conta com este e-mail.')
  })

  it('todos os campos ligam o erro por aria-describedby', async () => {
    const { wrapper, submit } = await setup()

    await submit()

    for (const id of FIELDS) expect(wrapper.get(`#${id}`).attributes('aria-describedby')).toBe(`${id}-error`)
  })

  it('campos de senha usam autocomplete new-password', async () => {
    const { wrapper } = await setup()

    expect(wrapper.get('#register-password').attributes('autocomplete')).toBe('new-password')
    expect(wrapper.get('#register-confirm').attributes('autocomplete')).toBe('new-password')
  })

  it('erro 500 aparece só no toast', async () => {
    vi.mocked(authApi.register).mockRejectedValue(new ApiError(500, 'Erro interno.', 'Ocorreu um erro inesperado.'))
    const { wrapper, fill, submit, toast } = await setup()

    await fill(valid)
    await submit()

    expect(toast.add).toHaveBeenCalledOnce()
    expect(wrapper.text()).not.toContain('Ocorreu um erro inesperado.')
  })
})
