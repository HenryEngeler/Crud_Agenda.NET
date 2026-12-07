import { afterEach, describe, expect, it, vi } from 'vitest'
import { useTheme } from '../useTheme'

describe('useTheme', () => {
  afterEach(() => {
    vi.restoreAllMocks()
    localStorage.clear()
    document.documentElement.classList.remove('app-dark')
  })

  it('alterna a classe app-dark e salva a escolha', () => {
    const theme = useTheme()
    localStorage.setItem('agenda.theme', 'light')
    theme.init()
    expect(document.documentElement.classList.contains('app-dark')).toBe(false)

    theme.toggle()

    expect(document.documentElement.classList.contains('app-dark')).toBe(true)
    expect(localStorage.getItem('agenda.theme')).toBe('dark')
  })

  it('não quebra com armazenamento bloqueado', () => {
    const denied = () => {
      throw new DOMException('Acesso negado', 'SecurityError')
    }
    vi.spyOn(Storage.prototype, 'getItem').mockImplementation(denied)
    vi.spyOn(Storage.prototype, 'setItem').mockImplementation(denied)
    const theme = useTheme()

    expect(() => theme.init()).not.toThrow()
    expect(() => theme.toggle()).not.toThrow()
  })
})
