import { describe, expect, it } from 'vitest'
import ContactTable from '../ContactTable.vue'
import { mountWithPlugins } from '@/test/mount'
import { contact } from '@/test/fixtures'
import type { Contact } from '@/api/contacts'

const ana = contact()
const bruno = contact({ id: 'c2', name: 'Bruno Lima', email: 'bruno@mail.com', phoneFormatted: '(21) 3456-7890' })

function setup(items: Contact[] = [ana, bruno], extra: Record<string, unknown> = {}) {
  return mountWithPlugins(ContactTable, {
    props: {
      items,
      totalCount: 25,
      loading: false,
      page: 1,
      pageSize: 10,
      sortBy: 'name',
      descending: false,
      busyIds: new Set<string>(),
      ...extra,
    },
  })
}

describe('ContactTable', () => {
  it('renderiza nome, e-mail e telefone formatado', async () => {
    const { wrapper } = await setup()
    const rows = wrapper.findAll('tbody tr')

    expect(rows).toHaveLength(2)
    expect(rows[0]!.text()).toContain('Ana Souza')
    expect(rows[0]!.text()).toContain('ana@mail.com')
    expect(rows[1]!.text()).toContain('(21) 3456-7890')
  })

  it('lista vazia mostra a mensagem de vazio', async () => {
    const { wrapper } = await setup([], { totalCount: 0 })

    expect(wrapper.text()).toContain('Nenhum contato encontrado.')
  })

  it.each([
    ['Editar Bruno Lima', 'edit'],
    ['Histórico de Bruno Lima', 'history'],
    ['Excluir Bruno Lima', 'delete'],
    ['Favorito: Bruno Lima', 'toggle-favorite'],
  ])('botão "%s" emite %s com o contato', async (label, event) => {
    const { wrapper } = await setup()

    await wrapper.get(`button[aria-label="${label}"]`).trigger('click')

    expect(wrapper.emitted(event)).toEqual([[bruno]])
  })

  it('trocar de página emite page(2, 10)', async () => {
    const { wrapper } = await setup()

    await wrapper.get('button[aria-label="Próxima página"]').trigger('click')

    expect(wrapper.emitted('page')).toEqual([[2, 10]])
  })

  it('clicar no cabeçalho E-mail emite sort por e-mail crescente', async () => {
    const { wrapper } = await setup()

    await wrapper.findAll('th').find((th) => th.text().includes('E-mail'))!.trigger('click')

    expect(wrapper.emitted('sort')).toEqual([['email', false]])
  })

  it('linha ocupada desabilita editar e excluir', async () => {
    const { wrapper } = await setup([ana, bruno], { busyIds: new Set(['c2']) })

    expect(wrapper.get('button[aria-label="Editar Bruno Lima"]').attributes('disabled')).toBeDefined()
    expect(wrapper.get('button[aria-label="Excluir Bruno Lima"]').attributes('disabled')).toBeDefined()
    expect(wrapper.get('button[aria-label="Editar Ana Souza"]').attributes('disabled')).toBeUndefined()
  })
})
