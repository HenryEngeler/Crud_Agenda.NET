import { describe, expect, it } from 'vitest'
import FavoriteToggle from '../FavoriteToggle.vue'
import { mountWithPlugins } from '@/test/mount'

describe('FavoriteToggle', () => {
  it.each([true, false])('rótulo fixo com o nome e aria-pressed=%s', async (active) => {
    const { wrapper } = await mountWithPlugins(FavoriteToggle, { props: { active, name: 'Ana Souza' } })
    const button = wrapper.get('button')

    expect(button.attributes('aria-label')).toBe('Favorito: Ana Souza')
    expect(button.attributes('aria-pressed')).toBe(String(active))
  })

  it('clique emite toggle', async () => {
    const { wrapper } = await mountWithPlugins(FavoriteToggle, { props: { active: false, name: 'Ana Souza' } })

    await wrapper.get('button').trigger('click')

    expect(wrapper.emitted('toggle')).toHaveLength(1)
  })

  it('loading desabilita o botão', async () => {
    const { wrapper } = await mountWithPlugins(FavoriteToggle, {
      props: { active: false, name: 'Ana Souza', loading: true },
    })

    expect(wrapper.get('button').attributes('disabled')).toBeDefined()
  })
})
