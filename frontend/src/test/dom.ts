/** Helpers para conteúdo teleportado para o body (Dialog, Drawer, ConfirmDialog). */
export function $(selector: string): HTMLElement {
  const element = document.querySelector<HTMLElement>(selector)
  if (!element) throw new Error(`Elemento não encontrado: ${selector}`)
  return element
}

export function fillInput(selector: string, value: string): void {
  const input = $(selector) as HTMLInputElement
  input.value = value
  input.dispatchEvent(new Event('input', { bubbles: true }))
}

export function submitForm(selector: string): void {
  $(selector).dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }))
}

export function buttonByText(text: string, root: ParentNode = document.body): HTMLButtonElement {
  const button = [...root.querySelectorAll('button')].find((b) => b.textContent?.trim() === text)
  if (!button) throw new Error(`Botão não encontrado: ${text}`)
  return button
}

export function bodyText(): string {
  return document.body.textContent ?? ''
}
