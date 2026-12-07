import { afterEach, describe, expect, it, vi } from 'vitest'
import ContactToolbar from '../ContactToolbar.vue'
import { mountWithPlugins } from '@/test/mount'

describe('ContactToolbar', () => {
  afterEach(() => vi.useRealTimers())

  it('emite a busca 300 ms depois da última tecla', async () => {
    const { wrapper } = await mountWithPlugins(ContactToolbar, { props: { search: '' } })
    vi.useFakeTimers()

    await wrapper.get('input').setValue('an')
    await wrapper.get('input').setValue('ana')
    vi.advanceTimersByTime(299)
    await wrapper.vm.$nextTick()
    expect(wrapper.emitted('update:search')).toBeUndefined()

    vi.advanceTimersByTime(1)
    await wrapper.vm.$nextTick()
    expect(wrapper.emitted('update:search')).toEqual([['ana']])
  })

  it('espaço extra nas pontas não dispara nova busca', async () => {
    const { wrapper } = await mountWithPlugins(ContactToolbar, { props: { search: 'ana' } })
    vi.useFakeTimers()

    await wrapper.get('input').setValue('ana ')
    vi.advanceTimersByTime(300)
    await wrapper.vm.$nextTick()

    expect(wrapper.emitted('update:search')).toBeUndefined()
  })

  it('limpar a busca emite termo vazio', async () => {
    const { wrapper } = await mountWithPlugins(ContactToolbar, { props: { search: 'ana' } })
    vi.useFakeTimers()

    await wrapper.get('input').setValue('')
    vi.advanceTimersByTime(300)
    await wrapper.vm.$nextTick()

    expect(wrapper.emitted('update:search')).toEqual([['']])
  })

  it('"Novo contato" emite create', async () => {
    const { wrapper } = await mountWithPlugins(ContactToolbar, { props: { search: '' } })

    await wrapper.findAll('button').find((b) => b.text().includes('Novo contato'))!.trigger('click')

    expect(wrapper.emitted('create')).toHaveLength(1)
  })
})
