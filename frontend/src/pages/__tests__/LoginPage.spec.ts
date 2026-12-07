import { beforeEach, describe, expect, it, vi } from 'vitest'
import LoginPage from '../LoginPage.vue'
import { authApi } from '@/api/auth'
import { flush, mountWithPlugins } from '@/test/mount'
import { session } from '@/test/fixtures'

vi.mock('@/api/auth', () => ({
  authApi: { login: vi.fn<typeof authApi.login>(), register: vi.fn<typeof authApi.register>() },
}))

async function loginAt(route: string) {
  vi.mocked(authApi.login).mockResolvedValue(session())
  const mounted = await mountWithPlugins(LoginPage, { route })
  await mounted.wrapper.get('#login-email').setValue('ana@mail.com')
  await mounted.wrapper.get('#login-password').setValue('Senha123')
  await mounted.wrapper.get('form').trigger('submit')
  await flush()
  return mounted
}

describe('LoginPage', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    localStorage.clear()
  })

  it('com expired=1 explica que a sessão expirou', async () => {
    const { wrapper } = await mountWithPlugins(LoginPage, { route: '/login?expired=1' })

    expect(wrapper.text()).toContain('Sua sessão expirou. Entre novamente.')
  })

  it('sem expired não mostra o aviso', async () => {
    const { wrapper } = await mountWithPlugins(LoginPage, { route: '/login' })

    expect(wrapper.text()).not.toContain('Sua sessão expirou')
  })

  it('após entrar volta para o destino original e dá boas-vindas', async () => {
    const { router, toast } = await loginAt('/login?redirect=%2F%3Fpage%3D2')

    expect(router.currentRoute.value.fullPath).toBe('/?page=2')
    expect(toast.add).toHaveBeenCalledWith(expect.objectContaining({ summary: 'Bem-vindo(a), Ana Souza!' }))
  })

  it('redirect para outro site é ignorado', async () => {
    const { router } = await loginAt('/login?redirect=%2F%2Fevil.com')

    expect(router.currentRoute.value.fullPath).toBe('/')
  })

  it('link para criar conta preserva o redirect', async () => {
    const { wrapper, router } = await mountWithPlugins(LoginPage, { route: '/login?redirect=%2F%3Fpage%3D2' })
    const href = wrapper.get('a[href^="/register"]').attributes('href')!

    expect(router.resolve(href).query.redirect).toBe('/?page=2')
  })
})
