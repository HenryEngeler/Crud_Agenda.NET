import { beforeEach, describe, expect, it, vi } from 'vitest'
import ContactsPage from '../ContactsPage.vue'
import { contactsApi } from '@/api/contacts'
import { ApiError } from '@/api/errors'
import { flush, mountWithPlugins } from '@/test/mount'
import { contact, signIn } from '@/test/fixtures'
import { $, bodyText, buttonByText, fillInput, submitForm } from '@/test/dom'

vi.mock('@/api/contacts', () => ({
  contactsApi: {
    list: vi.fn<typeof contactsApi.list>(),
    get: vi.fn<typeof contactsApi.get>(),
    create: vi.fn<typeof contactsApi.create>(),
    update: vi.fn<typeof contactsApi.update>(),
    toggleFavorite: vi.fn<typeof contactsApi.toggleFavorite>(),
    remove: vi.fn<typeof contactsApi.remove>(),
    history: vi.fn<typeof contactsApi.history>(),
  },
}))

const ana = contact()
const bruno = contact({ id: 'c2', name: 'Bruno Lima', email: 'bruno@mail.com' })

async function setup() {
  const mounted = await mountWithPlugins(ContactsPage)
  await flush()
  return mounted
}

describe('ContactsPage', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    localStorage.clear()
    signIn()
    vi.mocked(contactsApi.list).mockResolvedValue({ items: [ana, bruno], page: 1, pageSize: 10, totalCount: 2, totalPages: 1 })
  })

  it('carrega a lista e mostra o total', async () => {
    const { wrapper } = await setup()

    expect(contactsApi.list).toHaveBeenCalledOnce()
    expect(wrapper.text()).toContain('2 contatos')
    expect(wrapper.text()).toContain('Bruno Lima')
  })

  it('criar pelo diálogo chama a API, avisa e recarrega', async () => {
    vi.mocked(contactsApi.create).mockResolvedValue(contact({ id: 'c3', name: 'Carla Dias' }))
    const { wrapper, toast } = await setup()

    await wrapper.findAll('button').find((b) => b.text().includes('Novo contato'))!.trigger('click')
    await flush()
    fillInput('#contact-name', 'Carla Dias')
    fillInput('#contact-email', 'carla@mail.com')
    fillInput('#contact-phone', '11987654321')
    submitForm('#contact-form')
    await flush()

    expect(contactsApi.create).toHaveBeenCalledWith({
      name: 'Carla Dias',
      email: 'carla@mail.com',
      phone: '11987654321',
      isFavorite: false,
    })
    expect(toast.add).toHaveBeenCalledWith(expect.objectContaining({ summary: 'Contato criado.' }))
    expect(contactsApi.list).toHaveBeenCalledTimes(2)
  })

  it('editar envia a versão do contato', async () => {
    vi.mocked(contactsApi.update).mockResolvedValue(ana)
    const { wrapper } = await setup()

    await wrapper.get('button[aria-label="Editar Ana Souza"]').trigger('click')
    await flush()
    submitForm('#contact-form')
    await flush()

    expect(contactsApi.update).toHaveBeenCalledWith('c1', expect.objectContaining({ version: 1 }))
  })

  it('excluir só acontece depois de confirmar', async () => {
    vi.mocked(contactsApi.remove).mockResolvedValue()
    const { wrapper, toast } = await setup()

    await wrapper.get('button[aria-label="Excluir Ana Souza"]').trigger('click')
    await flush()
    expect(bodyText()).toContain('Excluir "Ana Souza"? Esta ação não pode ser desfeita.')
    expect(contactsApi.remove).not.toHaveBeenCalled()

    buttonByText('Excluir', $('[role="alertdialog"]')).click()
    await flush()

    expect(contactsApi.remove).toHaveBeenCalledWith('c1')
    expect(toast.add).toHaveBeenCalledWith(expect.objectContaining({ summary: 'Contato excluído.' }))
  })

  it('favoritar um contato que sumiu avisa e recarrega', async () => {
    vi.mocked(contactsApi.toggleFavorite).mockRejectedValue(
      new ApiError(404, 'Recurso não encontrado.', 'Contato não encontrado.'),
    )
    const { wrapper, toast } = await setup()

    await wrapper.get('button[aria-label="Favorito: Ana Souza"]').trigger('click')
    await flush()

    expect(toast.add).toHaveBeenCalledWith(expect.objectContaining({ summary: 'Este contato não existe mais.' }))
    expect(contactsApi.list).toHaveBeenCalledTimes(2)
  })

  it('erro ao carregar mostra toast', async () => {
    vi.mocked(contactsApi.list).mockRejectedValue(new ApiError(500, 'Erro interno.', 'Ocorreu um erro inesperado.'))
    const { toast } = await setup()

    expect(toast.add).toHaveBeenCalledWith(
      expect.objectContaining({ summary: 'Erro ao carregar contatos', detail: 'Ocorreu um erro inesperado.' }),
    )
  })
})
