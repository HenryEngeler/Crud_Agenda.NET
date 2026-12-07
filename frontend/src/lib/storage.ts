/**
 * Acesso ao localStorage que nunca lança: com armazenamento bloqueado pelo navegador
 * (cookies/dados de site desativados), o app segue funcionando só em memória.
 */
export const safeStorage = {
  get(key: string): string | null {
    try {
      return localStorage.getItem(key)
    } catch {
      return null
    }
  },
  set(key: string, value: string): void {
    try {
      localStorage.setItem(key, value)
    } catch {
      // Sem persistência: a sessão dura até fechar a aba.
    }
  },
  remove(key: string): void {
    try {
      localStorage.removeItem(key)
    } catch {
      // Nada a remover.
    }
  },
}
