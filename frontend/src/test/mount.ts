import { defineComponent } from 'vue'
import { vi } from 'vitest'
import { mount, type ComponentMountingOptions } from '@vue/test-utils'
import { createPinia, setActivePinia, type Pinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import PrimeVue from 'primevue/config'
import ConfirmationService from 'primevue/confirmationservice'
import Tooltip from 'primevue/tooltip'
import * as toastModule from 'primevue/usetoast'
import type { ToastMessageOptions } from 'primevue/toast'
import { ptBR } from '@/locale/pt-BR'

// Exportado em tempo de execução pelo PrimeVue, mas ausente dos tipos publicados.
const PrimeVueToastSymbol = (toastModule as unknown as { PrimeVueToastSymbol: symbol }).PrimeVueToastSymbol

const Empty = defineComponent({ template: '<div />' })

type Options<C> = ComponentMountingOptions<C> & { route?: string; pinia?: Pinia }

/**
 * Monta um componente como ele roda no app: PrimeVue (pt-BR), confirmação, tooltip,
 * Pinia ativa e um router em memória com as rotas nomeadas. O serviço de toast é um
 * espião (`toast.add`), para os testes verificarem as mensagens mostradas.
 */
export async function mountWithPlugins<C>(component: C, options: Options<C> = {} as Options<C>) {
  const { route = '/', pinia = createPinia(), global, ...rest } = options
  setActivePinia(pinia)

  const router = createRouter({
    history: createMemoryHistory(),
    routes: [
      { path: '/login', name: 'login', component: Empty },
      { path: '/register', name: 'register', component: Empty },
      { path: '/', name: 'contacts', component: Empty },
      { path: '/:pathMatch(.*)*', name: 'not-found', component: Empty },
    ],
  })
  await router.push(route)
  await router.isReady()

  const toast = {
    add: vi.fn<(message: ToastMessageOptions) => void>(),
    remove: vi.fn<(message: ToastMessageOptions) => void>(),
    removeGroup: vi.fn<(group: string) => void>(),
    removeAllGroups: vi.fn<() => void>(),
  }

  const wrapper = mount(component, {
    attachTo: document.body,
    ...rest,
    global: {
      ...global,
      plugins: [[PrimeVue, { locale: ptBR }], ConfirmationService, router, pinia, ...(global?.plugins ?? [])],
      directives: { tooltip: Tooltip, ...global?.directives },
      provide: { [PrimeVueToastSymbol]: toast, ...global?.provide },
    },
  } as ComponentMountingOptions<C>)

  return { wrapper, router, toast }
}

/** Espera promessas pendentes e re-renderizações (respostas mockadas da API). */
export async function flush(): Promise<void> {
  for (let i = 0; i < 5; i++) await new Promise((resolve) => setTimeout(resolve, 0))
}
