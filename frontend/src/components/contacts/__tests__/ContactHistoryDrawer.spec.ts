import { beforeEach, describe, expect, it, vi } from 'vitest'
import ContactHistoryDrawer from '../ContactHistoryDrawer.vue'
import { contactsApi, type ContactHistoryEntry } from '@/api/contacts'
import { ApiError } from '@/api/errors'
import { flush, mountWithPlugins } from '@/test/mount'
import { contact } from '@/test/fixtures'
import { bodyText } from '@/test/dom'

vi.mock('@/api/contacts', () => ({ contactsApi: { history: vi.fn<typeof contactsApi.history>() } }))

function entry(action: string, payload: object, occurredAt: string): ContactHistoryEntry {
  return { id: occurredAt, action, payload: JSON.stringify(payload), occurredAt }
}

async function open() {
  await mountWithPlugins(ContactHistoryDrawer, { props: { visible: true, contact: contact() } })
  await flush()
}

describe('ContactHistoryDrawer', () => {
  beforeEach(() => vi.resetAllMocks())

  it('carrega o histórico ao abrir e mostra o mais recente primeiro', async () => {
    vi.mocked(contactsApi.history).mockResolvedValue([
      entry('Created', { name: 'Ana Souza', email: 'ana@mail.com', phone: '11912345678', isFavorite: false }, '2026-12-06T12:00:00Z'),
      entry('FavoriteToggled', { isFavorite: true }, '2026-12-06T12:05:00Z'),
    ])

    await open()

    expect(contactsApi.history).toHaveBeenCalledWith('c1')
    const text = bodyText()
    expect(text).toContain('Histórico — Ana Souza')
    expect(text.indexOf('Marcado como favorito')).toBeLessThan(text.indexOf('Contato criado'))
    expect(text).toContain('Telefone: (11) 91234-5678')
  })

  it('sem registros explica que o Worker grava o histórico', async () => {
    vi.mocked(contactsApi.history).mockResolvedValue([])

    await open()

    expect(bodyText()).toContain('O histórico é gravado pelo Worker')
  })

  it('erro do servidor aparece no painel', async () => {
    vi.mocked(contactsApi.history).mockRejectedValue(new ApiError(500, 'Erro interno.', 'Ocorreu um erro inesperado.'))

    await open()

    expect(document.querySelector('[role="alert"]')?.textContent).toContain('Ocorreu um erro inesperado.')
  })

  it('401 não mostra erro (o interceptor já leva ao login)', async () => {
    vi.mocked(contactsApi.history).mockRejectedValue(new ApiError(401, 'Não autenticado.', 'Sessão inválida ou expirada.'))

    await open()

    expect(bodyText()).toContain('Histórico — Ana Souza')
    expect(bodyText()).not.toContain('Sessão inválida')
    expect(document.querySelector('[role="alert"]')).toBeNull()
  })
})
