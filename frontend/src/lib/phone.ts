/** Telefone brasileiro — espelha o value object PhoneNumber do backend. */
const COUNTRY_CODE = '55'
export const PHONE_MAX_DIGITS = 11

export function onlyDigits(value: string): string {
  return value.replace(/\D/g, '')
}

/** Só dígitos; remove o código do país (55) quando sobram 10 ou 11 dígitos, como o backend. */
export function normalizePhone(value: string): string {
  const digits = onlyDigits(value)
  if ((digits.length === 12 || digits.length === 13) && digits.startsWith(COUNTRY_CODE))
    return digits.slice(COUNTRY_CODE.length)
  return digits
}

/**
 * Formata para exibição, inclusive parcialmente durante a digitação:
 * (11) 3456-7890 (fixo, 10 dígitos) ou (11) 91234-5678 (celular, 11 dígitos).
 */
export function formatPhone(value: string): string {
  const digits = normalizePhone(value).slice(0, PHONE_MAX_DIGITS)
  if (digits.length === 0) return ''
  if (digits.length <= 2) return `(${digits}`

  const ddd = digits.slice(0, 2)
  const number = digits.slice(2)
  if (number.length <= 4) return `(${ddd}) ${number}`

  const split = number.length === 9 ? 5 : 4
  return `(${ddd}) ${number.slice(0, split)}-${number.slice(split)}`
}
