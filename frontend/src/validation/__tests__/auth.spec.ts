import { describe, expect, it } from 'vitest'
import { fieldErrors, loginSchema, registerSchema } from '../auth'

const valid = {
  name: 'Ana Souza',
  email: 'ana@mail.com',
  password: 'Senha123',
  confirmPassword: 'Senha123',
}

function errorsOf(schema: typeof registerSchema | typeof loginSchema, values: unknown) {
  const result = schema.safeParse(values)
  return result.success ? {} : fieldErrors(result.error)
}

describe('registerSchema', () => {
  it('aceita dados válidos e normaliza nome e e-mail', () => {
    const result = registerSchema.safeParse({ ...valid, name: '  Ana   D’Ávila-Souza ', email: ' ANA@Mail.com ' })
    expect(result.success).toBe(true)
    expect(result.data).toMatchObject({ name: "Ana D'Ávila-Souza", email: 'ana@mail.com' })
  })

  it.each([
    ['', 'O nome é obrigatório.'],
    ['Jo', 'O nome deve ter entre 3 e 100 caracteres.'],
    ['A'.repeat(101), 'O nome deve ter entre 3 e 100 caracteres.'],
    ['Ana3', 'O nome deve conter apenas letras, espaços, apóstrofo ou hífen.'],
    ["'Ana", 'O nome deve conter apenas letras, espaços, apóstrofo ou hífen.'],
  ])('rejeita o nome %j', (name, message) => {
    expect(errorsOf(registerSchema, { ...valid, name }).name).toBe(message)
  })

  it.each([
    ['', 'O e-mail é obrigatório.'],
    ['ana@', 'O e-mail informado é inválido.'],
    ['ana..souza@mail.com', 'O e-mail informado é inválido.'],
    [`${'a'.repeat(141)}@mail.com.br`, 'O e-mail deve ter no máximo 150 caracteres.'],
  ])('rejeita o e-mail %j', (email, message) => {
    expect(errorsOf(registerSchema, { ...valid, email }).email).toBe(message)
  })

  it.each([
    ['', 'A senha é obrigatória.'],
    ['        ', 'A senha é obrigatória.'],
    ['Se1', 'A senha deve ter no mínimo 8 caracteres.'],
    ['senha123', 'A senha deve conter ao menos uma letra maiúscula.'],
    ['SENHA123', 'A senha deve conter ao menos uma letra minúscula.'],
    ['Senhaabc', 'A senha deve conter ao menos um número.'],
  ])('rejeita a senha %j', (password, message) => {
    expect(errorsOf(registerSchema, { ...valid, password, confirmPassword: password }).password).toBe(message)
  })

  it('exige que a confirmação seja igual à senha', () => {
    expect(errorsOf(registerSchema, { ...valid, confirmPassword: 'Senha124' }).confirmPassword).toBe(
      'As senhas não conferem.',
    )
  })
})

describe('loginSchema', () => {
  it('exige e-mail e senha', () => {
    expect(errorsOf(loginSchema, { email: ' ', password: '' })).toEqual({
      email: 'O e-mail é obrigatório.',
      password: 'A senha é obrigatória.',
    })
  })

  it('não aplica regras de força da senha', () => {
    expect(loginSchema.safeParse({ email: 'ana@mail.com', password: 'x' }).success).toBe(true)
  })
})
