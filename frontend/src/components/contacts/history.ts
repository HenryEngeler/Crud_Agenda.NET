import type { ContactHistoryEntry } from '@/api/contacts'
import { formatPhone } from '@/lib/phone'

export interface HistoryDescription {
  label: string
  icon: string
  severity: 'success' | 'info' | 'warn' | 'danger' | 'secondary'
  details: string[]
}

type Payload = Partial<{ name: string; email: string; phone: string; isFavorite: boolean }>

function parse(payload: string): Payload {
  try {
    const value: unknown = JSON.parse(payload)
    return typeof value === 'object' && value !== null ? (value as Payload) : {}
  } catch {
    return {}
  }
}

function contactDetails(data: Payload): string[] {
  const details: string[] = []
  if (data.name) details.push(`Nome: ${data.name}`)
  if (data.email) details.push(`E-mail: ${data.email}`)
  if (data.phone) details.push(`Telefone: ${formatPhone(data.phone)}`)
  return details
}

/** Texto, ícone e detalhes de uma entrada de auditoria (payload = JSON do evento de domínio). */
export function describeHistoryEntry(entry: ContactHistoryEntry): HistoryDescription {
  const data = parse(entry.payload)

  switch (entry.action) {
    case 'Created': {
      const details = contactDetails(data)
      if (typeof data.isFavorite === 'boolean') details.push(`Favorito: ${data.isFavorite ? 'sim' : 'não'}`)
      return { label: 'Contato criado', icon: 'pi pi-plus', severity: 'success', details }
    }
    case 'Updated':
      return { label: 'Dados atualizados', icon: 'pi pi-pencil', severity: 'info', details: contactDetails(data) }
    case 'FavoriteToggled':
      return data.isFavorite
        ? { label: 'Marcado como favorito', icon: 'pi pi-star-fill', severity: 'warn', details: [] }
        : { label: 'Removido dos favoritos', icon: 'pi pi-star', severity: 'secondary', details: [] }
    case 'Deleted':
      return { label: 'Contato excluído', icon: 'pi pi-trash', severity: 'danger', details: [] }
    default:
      return { label: entry.action, icon: 'pi pi-circle', severity: 'secondary', details: [] }
  }
}
