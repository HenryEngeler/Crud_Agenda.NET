import { describe, expect, it } from 'vitest'
import { z } from 'zod'
import { useFormErrors } from '../useFormErrors'
import { ApiError } from '@/api/errors'

const schema = z.object({
  name: z.string().min(3, 'Nome curto.'),
  email: z.string().min(1, 'E-mail obrigatório.'),
})

describe('useFormErrors', () => {
  it('validate devolve os dados quando válidos e limpa erros anteriores', () => {
    const form = useFormErrors()
    form.validate(schema, { name: 'A', email: '' })

    const data = form.validate(schema, { name: 'Ana', email: 'a@b.com' })

    expect(data).toEqual({ name: 'Ana', email: 'a@b.com' })
    expect(form.errors.value).toEqual({})
  })

  it('validate devolve null e preenche erros por campo', () => {
    const form = useFormErrors()

    expect(form.validate(schema, { name: 'A', email: '' })).toBeNull()
    expect(form.errors.value).toEqual({ name: 'Nome curto.', email: 'E-mail obrigatório.' })
  })

  it('erros por campo da API vão para os campos', () => {
    const form = useFormErrors()

    form.applyApiError(new ApiError(400, 'Dados inválidos.', 'Dados inválidos.', { email: 'Inválido.' }))

    expect(form.errors.value).toEqual({ email: 'Inválido.' })
    expect(form.formError.value).toBeNull()
  })

  it('409 vai para o campo indicado', () => {
    const form = useFormErrors()

    form.applyApiError(new ApiError(409, 'Conflito.', 'Já existe uma conta com este e-mail.'), 'email')

    expect(form.errors.value).toEqual({ email: 'Já existe uma conta com este e-mail.' })
  })

  it('demais erros viram mensagem do formulário', () => {
    const form = useFormErrors()

    form.applyApiError(new ApiError(401, 'Não autenticado.', 'E-mail ou senha inválidos.'), 'email')

    expect(form.formError.value).toBe('E-mail ou senha inválidos.')
    expect(form.errors.value).toEqual({})
  })

  it('applyApiError devolve o ApiError traduzido', () => {
    const form = useFormErrors()

    expect(form.applyApiError(new Error('boom')).status).toBe(0)
  })
})
