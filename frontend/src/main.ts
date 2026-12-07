import 'primeicons/primeicons.css'
import './assets/main.css'

import { createApp } from 'vue'
import { createPinia } from 'pinia'
import PrimeVue from 'primevue/config'
import ToastService from 'primevue/toastservice'
import ConfirmationService from 'primevue/confirmationservice'
import Tooltip from 'primevue/tooltip'
import Aura from '@primeuix/themes/aura'

import App from './App.vue'
import router from './router'
import { ptBR } from './locale/pt-BR'
import { configureHttp } from './api/http'
import { useAuthStore } from './stores/auth'

const app = createApp(App)

app.use(createPinia())
app.use(router)

// Cliente HTTP: token da sessão; 401 em rota protegida → sai e volta ao login, preservando o destino.
const auth = useAuthStore()
configureHttp({
  getToken: () => auth.token,
  onUnauthorized: () => {
    const wasAuthenticated = auth.isAuthenticated
    auth.logout()
    const current = router.currentRoute.value
    if (current.name !== 'login') {
      void router.push({ name: 'login', query: { redirect: current.fullPath, expired: wasAuthenticated ? '1' : undefined } })
    }
  },
})
app.use(PrimeVue, {
  theme: { preset: Aura, options: { darkModeSelector: '.app-dark', cssLayer: false } },
  locale: ptBR,
})
app.use(ToastService)
app.use(ConfirmationService)
app.directive('tooltip', Tooltip)

app.mount('#app')
