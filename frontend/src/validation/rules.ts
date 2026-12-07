import { z } from 'zod'

/**
 * Regras espelhadas do backend (value objects PersonName/EmailAddress e RegisterUserValidator),
 * com as mesmas mensagens. Cada regra reporta só o primeiro problema, como o backend.
 */
export const NAME_MIN = 3
export const NAME_MAX = 100
export const EMAIL_MAX = 150
export const PASSWORD_MIN = 8

const NAME_PATTERN = /^\p{L}[\p{L} '-]*$/u
const EMAIL_PATTERN = /^[a-z0-9_%+-]+(\.[a-z0-9_%+-]+)*@([a-z0-9]([a-z0-9-]*[a-z0-9])?\.)+[a-z]{2,}$/

/** NFC, espaços colapsados e apóstrofos tipográficos (’ ʼ) trocados por ' — igual ao backend. */
export function normalizeName(raw: string): string {
  return raw.normalize('NFC').trim().replace(/\s+/g, ' ').replace(/[’ʼ]/g, "'")
}

export function normalizeEmail(raw: string): string {
  return raw.trim().toLowerCase()
}

function requiredString(message: string) {
  return z.string({ error: message })
}

export const nameRule = requiredString('O nome é obrigatório.')
  .transform(normalizeName)
  .superRefine((value, ctx) => {
    if (!value) ctx.addIssue({ code: 'custom', message: 'O nome é obrigatório.' })
    else if (value.length < NAME_MIN || value.length > NAME_MAX)
      ctx.addIssue({ code: 'custom', message: `O nome deve ter entre ${NAME_MIN} e ${NAME_MAX} caracteres.` })
    else if (!NAME_PATTERN.test(value))
      ctx.addIssue({ code: 'custom', message: 'O nome deve conter apenas letras, espaços, apóstrofo ou hífen.' })
  })

export const emailRule = requiredString('O e-mail é obrigatório.')
  .transform(normalizeEmail)
  .superRefine((value, ctx) => {
    if (!value) ctx.addIssue({ code: 'custom', message: 'O e-mail é obrigatório.' })
    else if (value.length > EMAIL_MAX)
      ctx.addIssue({ code: 'custom', message: `O e-mail deve ter no máximo ${EMAIL_MAX} caracteres.` })
    else if (!EMAIL_PATTERN.test(value)) ctx.addIssue({ code: 'custom', message: 'O e-mail informado é inválido.' })
  })

export const passwordRule = requiredString('A senha é obrigatória.').superRefine((value, ctx) => {
  // Como o NotEmpty do backend: só espaços conta como vazio.
  if (!value.trim()) ctx.addIssue({ code: 'custom', message: 'A senha é obrigatória.' })
  else if (value.length < PASSWORD_MIN)
    ctx.addIssue({ code: 'custom', message: `A senha deve ter no mínimo ${PASSWORD_MIN} caracteres.` })
  else if (!/[A-Z]/.test(value))
    ctx.addIssue({ code: 'custom', message: 'A senha deve conter ao menos uma letra maiúscula.' })
  else if (!/[a-z]/.test(value))
    ctx.addIssue({ code: 'custom', message: 'A senha deve conter ao menos uma letra minúscula.' })
  else if (!/\d/.test(value)) ctx.addIssue({ code: 'custom', message: 'A senha deve conter ao menos um número.' })
})

/** Campo obrigatório simples (sem outras regras). */
export function required(message: string) {
  return requiredString(message).refine((value) => value.trim().length > 0, { message })
}

/** Primeira mensagem de erro por campo (chave = primeiro segmento do caminho). */
export function fieldErrors(error: z.ZodError): Record<string, string> {
  const result: Record<string, string> = {}
  for (const issue of error.issues) {
    const key = String(issue.path[0] ?? '_form')
    result[key] ??= issue.message
  }
  return result
}
