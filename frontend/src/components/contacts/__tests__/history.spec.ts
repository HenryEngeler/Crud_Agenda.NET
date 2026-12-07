import { describe, expect, it } from 'vitest'
import { describeHistoryEntry } from '../history'
import type { ContactHistoryEntry } from '@/api/contacts'

function entry(action: string, payload: unknown): ContactHistoryEntry {
  return {
    id: '1',
    action,
    payload: typeof payload === 'string' ? payload : JSON.stringify(payload),
    occurredAt: '2026-12-06T12:00:00Z',
  }
}

describe('describeHistoryEntry', () => {
  it('Created lista os dados iniciais com telefone formatado', () => {
    const result = describeHistoryEntry(
      entry('Created', { name: 'Ana Souza', email: 'ana@mail.com', phone: '11912345678', isFavorite: true }),
    )

    expect(result).toEqual({
      label: 'Contato criado',
      icon: 'pi pi-plus',
      severity: 'success',
      details: ['Nome: Ana Souza', 'E-mail: ana@mail.com', 'Telefone: (11) 91234-5678', 'Favorito: sim'],
    })
  })

  it('Updated lista os novos dados', () => {
    const result = describeHistoryEntry(
      entry('Updated', { name: 'Ana Lima', email: 'ana@mail.com', phone: '1134567890' }),
    )

    expect(result.label).toBe('Dados atualizados')
    expect(result.severity).toBe('info')
    expect(result.details).toEqual(['Nome: Ana Lima', 'E-mail: ana@mail.com', 'Telefone: (11) 3456-7890'])
  })

  it.each([
    [true, 'Marcado como favorito'],
    [false, 'Removido dos favoritos'],
  ])('FavoriteToggled isFavorite=%s', (isFavorite, label) => {
    const result = describeHistoryEntry(entry('FavoriteToggled', { isFavorite }))

    expect(result.label).toBe(label)
    expect(result.icon).toBe(isFavorite ? 'pi pi-star-fill' : 'pi pi-star')
    expect(result.details).toEqual([])
  })

  it('Deleted', () => {
    expect(describeHistoryEntry(entry('Deleted', {}))).toMatchObject({
      label: 'Contato excluído',
      severity: 'danger',
      details: [],
    })
  })

  it('payload inválido não lança', () => {
    expect(describeHistoryEntry(entry('Updated', '{inválido')).details).toEqual([])
  })

  it('ação desconhecida usa o próprio nome', () => {
    expect(describeHistoryEntry(entry('Outro', {}))).toMatchObject({ label: 'Outro', details: [] })
  })
})
