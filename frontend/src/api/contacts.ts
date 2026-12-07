import { http } from './http'
import type { ContactInput } from '@/validation/contact'

export interface Contact {
  id: string
  name: string
  email: string
  phone: string
  phoneFormatted: string
  isFavorite: boolean
  createdAt: string
  updatedAt: string
  version: number
}

export interface PagedResult<T> {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

export type HistoryAction = 'Created' | 'Updated' | 'FavoriteToggled' | 'Deleted'

export interface ContactHistoryEntry {
  id: string
  action: HistoryAction | string
  /** JSON do evento (camelCase). */
  payload: string
  occurredAt: string
}

export type SortField = 'name' | 'email' | 'createdAt'

export interface ContactQuery {
  page: number
  pageSize: number
  search: string
  sortBy: SortField
  descending: boolean
}

export type UpdateContactInput = Omit<ContactInput, 'isFavorite'> & { version: number }

export const contactsApi = {
  async list(query: ContactQuery, signal?: AbortSignal): Promise<PagedResult<Contact>> {
    const params = { ...query, search: query.search || undefined }
    return (await http.get<PagedResult<Contact>>('/contacts', { params, signal })).data
  },

  async get(id: string): Promise<Contact> {
    return (await http.get<Contact>(`/contacts/${id}`)).data
  },

  async create(input: ContactInput): Promise<Contact> {
    return (await http.post<Contact>('/contacts', input)).data
  },

  async update(id: string, input: UpdateContactInput): Promise<Contact> {
    return (await http.put<Contact>(`/contacts/${id}`, input)).data
  },

  async toggleFavorite(id: string): Promise<Contact> {
    return (await http.patch<Contact>(`/contacts/${id}/favorite`)).data
  },

  async remove(id: string): Promise<void> {
    await http.delete(`/contacts/${id}`)
  },

  async history(id: string): Promise<ContactHistoryEntry[]> {
    return (await http.get<ContactHistoryEntry[]>(`/contacts/${id}/history`)).data
  },
}
