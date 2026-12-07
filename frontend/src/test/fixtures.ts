import type { AuthResponse } from '@/api/auth'
import type { Contact } from '@/api/contacts'
import { AUTH_STORAGE_KEY } from '@/stores/auth'

export function session(name = 'Ana Souza'): AuthResponse {
  return {
    accessToken: 'token-abc',
    expiresAt: new Date(Date.now() + 60 * 60_000).toISOString(),
    user: { id: 'u1', name, email: 'ana@mail.com' },
  }
}

/** Salva uma sessão válida antes de montar (o store lê o localStorage ao ser criado). */
export function signIn(name?: string): AuthResponse {
  const value = session(name)
  localStorage.setItem(AUTH_STORAGE_KEY, JSON.stringify(value))
  return value
}

export function contact(overrides: Partial<Contact> = {}): Contact {
  return {
    id: 'c1',
    name: 'Ana Souza',
    email: 'ana@mail.com',
    phone: '11912345678',
    phoneFormatted: '(11) 91234-5678',
    isFavorite: false,
    createdAt: '2026-12-06T12:00:00Z',
    updatedAt: '2026-12-06T12:00:00Z',
    version: 1,
    ...overrides,
  }
}
