import { z } from 'zod'
import { emailRule, nameRule, passwordRule, required } from './rules'

export { fieldErrors } from './rules'

/** Login só exige os campos: as regras de força valem no cadastro. */
export const loginSchema = z.object({
  email: required('O e-mail é obrigatório.').transform((value) => value.trim().toLowerCase()),
  password: required('A senha é obrigatória.'),
})

export const registerSchema = z
  .object({
    name: nameRule,
    email: emailRule,
    password: passwordRule,
    confirmPassword: required('Confirme a senha.'),
  })
  .refine((data) => data.password === data.confirmPassword, {
    message: 'As senhas não conferem.',
    path: ['confirmPassword'],
  })

export type LoginInput = z.infer<typeof loginSchema>
export type RegisterInput = z.infer<typeof registerSchema>
