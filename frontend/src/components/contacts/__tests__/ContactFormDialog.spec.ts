import { beforeEach, describe, expect, it, vi } from 'vitest'
import ContactFormDialog from '../ContactFormDialog.vue'
import { contactsApi, type Contact } from '@/api/contacts'
import { ApiError, NETWORK_ERROR_MESSAGE } from '@/api/errors'
import type { ContactInput } from '@/validation/contact'
import { flush, mountWithPlugins } from '@/test/mount'
import { contact } from '@/test/fixtures'
import { $, bodyText, buttonByText, fillInput, submitForm } from '@/test/dom'

vi.mock('@/api/contacts', () => ({ contactsApi: { get: vi.fn<typeof contactsApi.get>() } }))

type Save = (input: ContactInput, current: Contact | null) => Promise<unknown>

async function setup(current: Contact | null = null, save = vi.fn<Save>().mockResolvedValue(undefined)) {
  const mounted = await mountWithPlugins(ContactFormDialog, { props: { visible: true, contact: current, save } })
  await flush()
  return { ...mounted, save }
}

async function submit() {
  submitForm('#contact-form')
  await flush()
}

function fillValid() {
  fillInput('#contact-name', 'Bruno Lima')
  fillInput('#contact-email', 'bruno@mail.com')
  fillInput('#contact-phone', '(21) 3456-7890')
}

const VERSION_CONFLICT = 'O contato foi alterado por outra operação. Recarregue e tente novamente.'

describe('ContactFormDialog', () => {
  beforeEach(() => vi.resetAllMocks())

  it('novo contato abre vazio e com a opção de favorito', async () => {
    await setup()

    expect(bodyText()).toContain('Novo contato')
    expect(($('#contact-name') as HTMLInputElement).value).toBe('')
    expect(document.querySelector('#contact-favorite')).not.toBeNull()
  })

  it('edição abre preenchida e sem a opção de favorito', async () => {
    await setup(contact())

    expect(bodyText()).toContain('Editar contato')
    expect(($('#contact-name') as HTMLInputElement).value).toBe('Ana Souza')
    expect(($('#contact-phone') as HTMLInputElement).value).toBe('(11) 91234-5678')
    expect(document.querySelector('#contact-favorite')).toBeNull()
  })

  it('dados inválidos mostram erros e não salvam', async () => {
    const { save } = await setup()

    await submit()

    expect($('#contact-name-error').textContent).toBe('O nome é obrigatório.')
    expect($('#contact-phone-error').textContent).toBe('O telefone é obrigatório.')
    expect(save).not.toHaveBeenCalled()
  })

  it('dados válidos salvam normalizados e fecham', async () => {
    const { wrapper, save } = await setup()
    fillValid()

    await submit()

    expect(save).toHaveBeenCalledWith(
      { name: 'Bruno Lima', email: 'bruno@mail.com', phone: '2134567890', isFavorite: false },
      null,
    )
    expect(wrapper.emitted('update:visible')).toEqual([[false]])
  })

  it('edição salva com o contato atual', async () => {
    const current = contact({ version: 4 })
    const { save } = await setup(current)

    await submit()

    expect(save).toHaveBeenCalledWith(expect.objectContaining({ name: 'Ana Souza' }), current)
  })

  it.each([
    ['Você já possui um contato com este e-mail.', '#contact-email-error'],
    ['Você já possui um contato com este telefone.', '#contact-phone-error'],
  ])('409 "%s" aparece no campo certo', async (message, selector) => {
    const save = vi.fn<Save>().mockRejectedValue(new ApiError(409, 'Conflito.', message))
    const { wrapper } = await setup(null, save)
    fillValid()

    await submit()

    expect($(selector).textContent).toBe(message)
    expect(wrapper.emitted('update:visible')).toBeUndefined()
  })

  it('409 de versão oferece recarregar; recarregar traz os dados novos e mantém aberto', async () => {
    const current = contact({ version: 1 })
    const latest = contact({ name: 'Ana Souza Lima', version: 2 })
    const save = vi.fn<Save>().mockRejectedValueOnce(new ApiError(409, 'Conflito.', VERSION_CONFLICT))
    vi.mocked(contactsApi.get).mockResolvedValue(latest)
    const { wrapper } = await setup(current, save)

    await submit()
    expect(bodyText()).toContain(VERSION_CONFLICT)

    buttonByText('Recarregar').click()
    await flush()

    expect(contactsApi.get).toHaveBeenCalledWith('c1')
    expect(($('#contact-name') as HTMLInputElement).value).toBe('Ana Souza Lima')
    expect(bodyText()).toContain('Os dados foram recarregados. Revise e salve novamente.')
    expect(bodyText()).not.toContain(VERSION_CONFLICT)
    expect(wrapper.emitted('update:visible')).toBeUndefined()
    expect(wrapper.emitted('reload')).toHaveLength(1)

    save.mockResolvedValue(undefined)
    await submit()
    expect(save).toHaveBeenLastCalledWith(expect.objectContaining({ name: 'Ana Souza Lima' }), latest)
  })

  it('recarregar um contato que foi excluído avisa, fecha e recarrega a lista', async () => {
    const save = vi.fn<Save>().mockRejectedValue(new ApiError(409, 'Conflito.', VERSION_CONFLICT))
    vi.mocked(contactsApi.get).mockRejectedValue(new ApiError(404, 'Recurso não encontrado.', 'Contato não encontrado.'))
    const { wrapper, toast } = await setup(contact(), save)

    await submit()
    buttonByText('Recarregar').click()
    await flush()

    expect(toast.add).toHaveBeenCalledWith(expect.objectContaining({ summary: 'Este contato não existe mais.' }))
    expect(wrapper.emitted('update:visible')).toEqual([[false]])
    expect(wrapper.emitted('reload')).toHaveLength(1)
  })

  it('recarregar que termina depois de fechar e abrir "Novo contato" é ignorado', async () => {
    const save = vi.fn<Save>().mockRejectedValue(new ApiError(409, 'Conflito.', VERSION_CONFLICT))
    let resolveGet!: (value: Contact) => void
    vi.mocked(contactsApi.get).mockReturnValue(new Promise<Contact>((resolve) => (resolveGet = resolve)))
    const { wrapper } = await setup(contact(), save)

    await submit()
    buttonByText('Recarregar').click()
    await flush()
    await wrapper.setProps({ visible: false })
    await wrapper.setProps({ visible: true, contact: null })
    await flush()
    resolveGet(contact({ name: 'Ana Souza Lima', version: 2 }))
    await flush()

    expect(bodyText()).toContain('Novo contato')
    expect(($('#contact-name') as HTMLInputElement).value).toBe('')
  })

  it('enquanto recarrega, salvar e cancelar ficam desabilitados', async () => {
    const save = vi.fn<Save>().mockRejectedValue(new ApiError(409, 'Conflito.', VERSION_CONFLICT))
    vi.mocked(contactsApi.get).mockReturnValue(new Promise<Contact>(() => {}))
    await setup(contact(), save)

    await submit()
    buttonByText('Recarregar').click()
    await flush()

    expect(buttonByText('Salvar').disabled).toBe(true)
    expect(buttonByText('Cancelar').disabled).toBe(true)
  })

  it('recarregar com erro do servidor avisa e mantém aberto', async () => {
    const save = vi.fn<Save>().mockRejectedValue(new ApiError(409, 'Conflito.', VERSION_CONFLICT))
    vi.mocked(contactsApi.get).mockRejectedValue(new ApiError(500, 'Erro interno.', 'Ocorreu um erro inesperado.'))
    const { wrapper, toast } = await setup(contact(), save)

    await submit()
    buttonByText('Recarregar').click()
    await flush()

    expect(toast.add).toHaveBeenCalledWith(expect.objectContaining({ detail: 'Ocorreu um erro inesperado.' }))
    expect(wrapper.emitted('update:visible')).toBeUndefined()
    expect(buttonByText('Recarregar')).toBeDefined()
  })

  it('salvar um contato excluído em outra aba avisa, fecha e recarrega a lista', async () => {
    const save = vi.fn<Save>().mockRejectedValue(new ApiError(404, 'Recurso não encontrado.', 'Contato não encontrado.'))
    const { wrapper, toast } = await setup(contact(), save)

    await submit()

    expect(toast.add).toHaveBeenCalledWith(expect.objectContaining({ summary: 'Este contato não existe mais.' }))
    expect(wrapper.emitted('update:visible')).toEqual([[false]])
    expect(wrapper.emitted('reload')).toHaveLength(1)
  })

  it('erro de rede aparece só no toast e mantém aberto', async () => {
    const save = vi.fn<Save>().mockRejectedValue(new ApiError(0, 'Falha de conexão', NETWORK_ERROR_MESSAGE))
    const { wrapper, toast } = await setup(null, save)
    fillValid()

    await submit()

    expect(toast.add).toHaveBeenCalledWith(expect.objectContaining({ detail: NETWORK_ERROR_MESSAGE }))
    expect(bodyText()).not.toContain(NETWORK_ERROR_MESSAGE)
    expect(wrapper.emitted('update:visible')).toBeUndefined()
  })
})
