import { beforeEach, describe, expect, it } from 'vitest'
import AppHeader from '../AppHeader.vue'
import { flush, mountWithPlugins } from '@/test/mount'
import { signIn } from '@/test/fixtures'
import { useAuthStore } from '@/stores/auth'

describe('AppHeader', () => {
  beforeEach(() => {
    localStorage.clear()
    document.documentElement.classList.remove('app-dark')
    signIn('Ana Maria Souza')
  })

  it('mostra o nome e as iniciais do usuário', async () => {
    const { wrapper } = await mountWithPlugins(AppHeader)

    expect(wrapper.text()).toContain('Ana Maria Souza')
    expect(wrapper.text()).toContain('AM')
  })

  it('Sair encerra a sessão, avisa e vai para o login', async () => {
    const { wrapper, router, toast } = await mountWithPlugins(AppHeader)

    await wrapper.findAll('button').find((b) => b.text().includes('Sair'))!.trigger('click')
    await flush()

    expect(useAuthStore().isAuthenticated).toBe(false)
    expect(toast.add).toHaveBeenCalledWith(expect.objectContaining({ summary: 'Sessão encerrada.' }))
    expect(router.currentRoute.value.name).toBe('login')
  })

  it('botão de tema alterna o tema e o rótulo', async () => {
    const { wrapper } = await mountWithPlugins(AppHeader)
    const button = () => wrapper.get('button[aria-label^="Usar tema"]')
    const startDark = document.documentElement.classList.contains('app-dark')

    await button().trigger('click')

    expect(document.documentElement.classList.contains('app-dark')).toBe(!startDark)
    expect(button().attributes('aria-label')).toBe(startDark ? 'Usar tema escuro' : 'Usar tema claro')
  })
})
