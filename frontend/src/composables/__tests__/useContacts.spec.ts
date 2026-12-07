import { beforeEach, describe, expect, it, vi } from 'vitest'
import { nextTick, ref } from 'vue'
import { useContacts } from '../useContacts'
import { useDebouncedRef } from '../useDebouncedRef'
import { contactsApi, type Contact, type PagedResult } from '@/api/contacts'
import { ApiError } from '@/api/errors'

vi.mock('@/api/contacts', () => ({
  contactsApi: {
    list: vi.fn<typeof contactsApi.list>(),
    get: vi.fn<typeof contactsApi.get>(),
    create: vi.fn<typeof contactsApi.create>(),
    update: vi.fn<typeof contactsApi.update>(),
    toggleFavorite: vi.fn<typeof contactsApi.toggleFavorite>(),
    remove: vi.fn<typeof contactsApi.remove>(),
    history: vi.fn<typeof contactsApi.history>(),
  },
}))

const list = vi.mocked(contactsApi.list)

function contact(id: string, name = `Contato ${id}`): Contact {
  return {
    id,
    name,
    email: `${id}@mail.com`,
    phone: '11912345678',
    phoneFormatted: '(11) 91234-5678',
    isFavorite: false,
    createdAt: '2026-12-06T12:00:00Z',
    updatedAt: '2026-12-06T12:00:00Z',
    version: 1,
  }
}

function page(items: Contact[], totalCount = items.length, pageNumber = 1): PagedResult<Contact> {
  return { items, page: pageNumber, pageSize: 10, totalCount, totalPages: Math.ceil(totalCount / 10) }
}

function lastQuery() {
  return list.mock.lastCall![0]
}

describe('useContacts', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    list.mockResolvedValue(page([contact('1')]))
  })

  it('load envia a consulta padrão e preenche itens e total', async () => {
    list.mockResolvedValue(page([contact('1'), contact('2')], 12))
    const contacts = useContacts()

    await contacts.load()

    expect(lastQuery()).toEqual({ page: 1, pageSize: 10, search: '', sortBy: 'name', descending: false })
    expect(contacts.items.value).toHaveLength(2)
    expect(contacts.totalCount.value).toBe(12)
    expect(contacts.loading.value).toBe(false)
  })

  it('setSearch aplica trim, limita a 100 caracteres e volta à página 1', async () => {
    const contacts = useContacts()
    await contacts.setPage(3, 10)

    await contacts.setSearch('  ana  ')
    expect(lastQuery()).toMatchObject({ page: 1, search: 'ana' })

    await contacts.setSearch('a'.repeat(150))
    expect(lastQuery().search).toHaveLength(100)
  })

  it('resposta atrasada de uma busca antiga é descartada', async () => {
    let resolveSlow!: (value: PagedResult<Contact>) => void
    list
      .mockImplementationOnce(() => new Promise((resolve) => (resolveSlow = resolve)))
      .mockResolvedValueOnce(page([contact('nova', 'Resultado novo')]))
    const contacts = useContacts()

    const slow = contacts.setSearch('an')
    await contacts.setSearch('ana')
    resolveSlow(page([contact('velha', 'Resultado antigo')]))
    await slow

    expect(contacts.items.value.map((c) => c.name)).toEqual(['Resultado novo'])
    expect(contacts.loading.value).toBe(false)
  })

  it('a requisição anterior é cancelada', async () => {
    const signals: (AbortSignal | undefined)[] = []
    list.mockImplementation(async (_query, signal) => {
      signals.push(signal)
      return page([])
    })
    const contacts = useContacts()

    const first = contacts.load()
    await contacts.load()
    await first

    expect(signals[0]?.aborted).toBe(true)
    expect(signals[1]?.aborted).toBe(false)
  })

  it('setSort volta à página 1 com o campo e a direção', async () => {
    const contacts = useContacts()
    await contacts.setPage(2, 20)

    await contacts.setSort('email', true)

    expect(lastQuery()).toMatchObject({ page: 1, pageSize: 20, sortBy: 'email', descending: true })
  })

  it('excluir o único item da página 2 volta para a página 1', async () => {
    list.mockResolvedValue(page([contact('11')], 11, 2))
    const contacts = useContacts()
    await contacts.setPage(2, 10)
    vi.mocked(contactsApi.remove).mockResolvedValue()

    await contacts.remove(contact('11'))

    expect(contactsApi.remove).toHaveBeenCalledWith('11')
    expect(lastQuery().page).toBe(1)
  })

  it.each([
    [12, 2],
    [0, 1],
  ])('lista vazia na página 3 com total %i volta para a página %i', async (total, expectedPage) => {
    const contacts = useContacts()
    list
      .mockResolvedValueOnce({ items: [], page: 3, pageSize: 10, totalCount: total, totalPages: Math.ceil(total / 10) })
      .mockResolvedValueOnce(page([contact('1')], total, expectedPage))

    await contacts.setPage(3, 10)

    expect(list).toHaveBeenCalledTimes(2)
    expect(lastQuery().page).toBe(expectedPage)
    expect(contacts.query.page).toBe(expectedPage)
  })

  it('create rejeitado propaga o ApiError e não recarrega', async () => {
    const contacts = useContacts()
    const conflict = new ApiError(409, 'Conflito.', 'Você já possui um contato com este e-mail.')
    vi.mocked(contactsApi.create).mockRejectedValue(conflict)

    await expect(
      contacts.create({ name: 'Ana Souza', email: 'ana@mail.com', phone: '11912345678', isFavorite: false }),
    ).rejects.toBe(conflict)
    expect(list).not.toHaveBeenCalled()
  })

  it('update envia a versão do contato e recarrega', async () => {
    const contacts = useContacts()
    const current = { ...contact('1'), version: 7 }
    vi.mocked(contactsApi.update).mockResolvedValue(current)

    await contacts.update(current, { name: 'Ana Lima', email: 'ana@mail.com', phone: '11912345678', isFavorite: true })

    expect(contactsApi.update).toHaveBeenCalledWith('1', {
      name: 'Ana Lima',
      email: 'ana@mail.com',
      phone: '11912345678',
      version: 7,
    })
    expect(list).toHaveBeenCalledOnce()
  })

  it('toggleFavorite recarrega a lista e devolve o contato atualizado', async () => {
    const contacts = useContacts()
    vi.mocked(contactsApi.toggleFavorite).mockResolvedValue({ ...contact('1'), isFavorite: true })

    const updated = await contacts.toggleFavorite(contact('1'))

    expect(updated.isFavorite).toBe(true)
    expect(list).toHaveBeenCalledOnce()
  })

  it('erro no load preenche lastError, exceto 401', async () => {
    const contacts = useContacts()

    list.mockRejectedValueOnce(new ApiError(500, 'Erro interno.', 'Ocorreu um erro inesperado.'))
    await contacts.load()
    expect(contacts.lastError.value?.status).toBe(500)

    list.mockRejectedValueOnce(new ApiError(401, 'Não autenticado.', 'Sessão inválida ou expirada.'))
    await contacts.load()
    expect(contacts.lastError.value).toBeNull()
  })
})

describe('useDebouncedRef', () => {
  it('só atualiza depois de 300 ms sem mudanças', async () => {
    vi.useFakeTimers()
    try {
      const source = ref('')
      const debounced = useDebouncedRef(source, 300)

      source.value = 'a'
      await nextTick()
      vi.advanceTimersByTime(200)
      source.value = 'an'
      await nextTick()
      vi.advanceTimersByTime(200)
      expect(debounced.value).toBe('')

      vi.advanceTimersByTime(100)
      expect(debounced.value).toBe('an')
    } finally {
      vi.useRealTimers()
    }
  })
})
