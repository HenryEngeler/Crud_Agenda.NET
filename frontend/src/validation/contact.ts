import { z } from 'zod'
import { emailRule, nameRule } from './rules'
import { normalizePhone } from '@/lib/phone'

export const phoneRule = z
  .string({ error: 'O telefone é obrigatório.' })
  .transform(normalizePhone)
  .superRefine((digits, ctx) => {
    if (!digits) ctx.addIssue({ code: 'custom', message: 'O telefone é obrigatório.' })
    else if (digits.length !== 10 && digits.length !== 11)
      ctx.addIssue({
        code: 'custom',
        message: 'O telefone deve ter DDD + 8 dígitos (fixo) ou DDD + 9 dígitos (celular).',
      })
    else if (Number(digits.slice(0, 2)) < 11 || digits[1] === '0')
      ctx.addIssue({ code: 'custom', message: 'O DDD informado é inválido.' })
    else if (digits.length === 11 && digits[2] !== '9')
      ctx.addIssue({ code: 'custom', message: 'Celular deve começar com 9 após o DDD.' })
  })

export const contactSchema = z.object({
  name: nameRule,
  email: emailRule,
  phone: phoneRule,
  isFavorite: z.boolean(),
})

export type ContactInput = z.output<typeof contactSchema>
