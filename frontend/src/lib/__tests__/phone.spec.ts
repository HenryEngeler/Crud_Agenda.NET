import { describe, expect, it } from 'vitest'
import { formatPhone, normalizePhone, onlyDigits } from '../phone'

describe('onlyDigits', () => {
  it('remove tudo que não é dígito', () => {
    expect(onlyDigits('+55 (11) 9.1234-5678')).toBe('5511912345678')
  })
})

describe('normalizePhone', () => {
  it('remove o código do país quando sobram 10 ou 11 dígitos', () => {
    expect(normalizePhone('+55 (11) 91234-5678')).toBe('11912345678')
    expect(normalizePhone('55 11 3456-7890')).toBe('1134567890')
  })

  it('não remove 55 quando é o DDD', () => {
    expect(normalizePhone('5511')).toBe('5511')
    expect(normalizePhone('(55) 99123-4567')).toBe('55991234567')
  })
})

describe('formatPhone', () => {
  it.each([
    ['', ''],
    ['1', '(1'],
    ['11', '(11'],
    ['119', '(11) 9'],
    ['1191234', '(11) 9123-4'],
    ['1134567890', '(11) 3456-7890'],
    ['11912345678', '(11) 91234-5678'],
    ['+55 (11) 91234-5678', '(11) 91234-5678'],
    ['119123456789999', '(11) 91234-5678'],
  ])('%j → %j', (input, expected) => {
    expect(formatPhone(input)).toBe(expected)
  })
})
