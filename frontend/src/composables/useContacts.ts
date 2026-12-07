import { reactive, ref } from 'vue'
import { contactsApi, type Contact, type ContactQuery, type SortField } from '@/api/contacts'
import { toApiError, type ApiError } from '@/api/errors'
import type { ContactInput } from '@/validation/contact'

export const MAX_SEARCH_LENGTH = 100
export const DEFAULT_PAGE_SIZE = 10

/**
 * Estado da listagem de contatos (paginação no servidor, busca, ordenação) e as ações de escrita.
 * Cada nova consulta cancela a anterior e respostas atrasadas são descartadas.
 */
export function useContacts() {
  const items = ref<Contact[]>([])
  const totalCount = ref(0)
  const loading = ref(false)
  const lastError = ref<ApiError | null>(null)
  const query = reactive<ContactQuery>({
    page: 1,
    pageSize: DEFAULT_PAGE_SIZE,
    search: '',
    sortBy: 'name',
    descending: false,
  })

  let requestId = 0
  let controller: AbortController | null = null

  async function load(): Promise<void> {
    const id = ++requestId
    controller?.abort()
    controller = new AbortController()
    loading.value = true
    try {
      const result = await contactsApi.list({ ...query }, controller.signal)
      if (id !== requestId) return
      // Página além da última (ex.: contatos excluídos em outra aba): vai para a última que existe.
      const lastPage = Math.max(1, Math.ceil(result.totalCount / query.pageSize))
      if (result.items.length === 0 && query.page > lastPage) {
        query.page = lastPage
        await load()
        return
      }
      items.value = result.items
      totalCount.value = result.totalCount
      lastError.value = null
    } catch (error) {
      if (id !== requestId) return
      const apiError = toApiError(error)
      // 401 já é tratado pelo interceptor (volta ao login).
      lastError.value = apiError.status === 401 ? null : apiError
    } finally {
      if (id === requestId) loading.value = false
    }
  }

  function setSearch(term: string) {
    query.search = term.trim().slice(0, MAX_SEARCH_LENGTH)
    query.page = 1
    return load()
  }

  function setPage(page: number, pageSize: number) {
    query.page = page
    query.pageSize = pageSize
    return load()
  }

  function setSort(field: SortField, descending: boolean) {
    query.sortBy = field
    query.descending = descending
    query.page = 1
    return load()
  }

  async function create(input: ContactInput): Promise<Contact> {
    const created = await contactsApi.create(input)
    await load()
    return created
  }

  async function update(contact: Contact, input: ContactInput): Promise<Contact> {
    const updated = await contactsApi.update(contact.id, {
      name: input.name,
      email: input.email,
      phone: input.phone,
      version: contact.version,
    })
    await load()
    return updated
  }

  async function toggleFavorite(contact: Contact): Promise<Contact> {
    const updated = await contactsApi.toggleFavorite(contact.id)
    await load()
    return updated
  }

  async function remove(contact: Contact): Promise<void> {
    await contactsApi.remove(contact.id)
    // Era o último da página: volta uma página em vez de mostrar uma página vazia.
    if (items.value.length === 1 && query.page > 1) query.page -= 1
    await load()
  }

  return { items, totalCount, loading, lastError, query, load, setSearch, setPage, setSort, create, update, toggleFavorite, remove }
}
