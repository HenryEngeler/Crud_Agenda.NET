import { describe, expect, it } from 'vitest'
import { contactSchema } from '../contact'
import { fieldErrors } from '../rules'

const valid = { name: 'Ana Souza', email: 'ana@mail.com', phone: '(11) 91234-5678', isFavorite: false }

function phoneError(phone: string) {
  const result = contactSchema.safeParse({ ...valid, phone })
  return result.success ? undefined : fieldErrors(result.error).phone
}

describe('contactSchema', () => {
  it('aceita dados válidos e normaliza o telefone para dígitos', () => {
    const result = contactSchema.safeParse({ ...valid, phone: '+55 11 91234-5678', email: ' ANA@mail.com' })

    expect(result.success).toBe(true)
    expect(result.data).toEqual({ ...valid, phone: '11912345678', email: 'ana@mail.com' })
  })

  it('aceita fixo de 10 dígitos', () => {
    expect(phoneError('(11) 9123-4567')).toBeUndefined()
    expect(phoneError('1134567890')).toBeUndefined()
  })

  it.each([
    ['', 'O telefone é obrigatório.'],
    ['   ', 'O telefone é obrigatório.'],
    ['119123456', 'O telefone deve ter DDD + 8 dígitos (fixo) ou DDD + 9 dígitos (celular).'],
    ['(10) 91234-5678', 'O DDD informado é inválido.'],
    ['(20) 8123-4567', 'O DDD informado é inválido.'],
    ['(09) 8123-4567', 'O DDD informado é inválido.'],
    ['(11) 81234-5678', 'Celular deve começar com 9 após o DDD.'],
  ])('rejeita o telefone %j', (phone, message) => {
    expect(phoneError(phone)).toBe(message)
  })

  it('reusa as regras de nome e e-mail', () => {
    const result = contactSchema.safeParse({ ...valid, name: 'Jo', email: 'x@' })

    expect(result.success).toBe(false)
    expect(fieldErrors(result.error!)).toEqual({
      name: 'O nome deve ter entre 3 e 100 caracteres.',
      email: 'O e-mail informado é inválido.',
    })
  })
})
