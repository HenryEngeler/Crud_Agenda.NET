<script setup lang="ts">
import { computed } from 'vue'
import { useRouter } from 'vue-router'
import Toolbar from 'primevue/toolbar'
import Button from 'primevue/button'
import Avatar from 'primevue/avatar'
import { useToast } from 'primevue/usetoast'
import { useAuthStore } from '@/stores/auth'
import { useTheme } from '@/composables/useTheme'

const auth = useAuthStore()
const router = useRouter()
const toast = useToast()
const theme = useTheme()

const initials = computed(() =>
  (auth.user?.name ?? '')
    .split(' ')
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part[0]!.toUpperCase())
    .join(''),
)

function logout() {
  auth.logout()
  toast.add({ severity: 'info', summary: 'Sessão encerrada.', life: 3000 })
  void router.push({ name: 'login' })
}
</script>

<template>
  <header>
    <Toolbar class="app-header">
      <template #start>
        <RouterLink :to="{ name: 'contacts' }" class="brand">
          <i class="pi pi-address-book" aria-hidden="true" />
          <span>Agenda de Contatos</span>
        </RouterLink>
      </template>
      <template #end>
        <div class="actions">
          <Button
            :icon="theme.isDark.value ? 'pi pi-sun' : 'pi pi-moon'"
            text
            rounded
            severity="secondary"
            :aria-label="theme.isDark.value ? 'Usar tema claro' : 'Usar tema escuro'"
            v-tooltip.bottom="theme.isDark.value ? 'Tema claro' : 'Tema escuro'"
            @click="theme.toggle()"
          />
          <div class="user" :title="auth.user?.email">
            <Avatar :label="initials" shape="circle" />
            <span class="user-name">{{ auth.user?.name }}</span>
          </div>
          <Button label="Sair" icon="pi pi-sign-out" severity="secondary" text @click="logout" />
        </div>
      </template>
    </Toolbar>
  </header>
</template>

<style scoped>
.app-header {
  border-radius: 0;
  border-width: 0 0 1px;
  padding: 0.5rem 1.5rem;
}

.brand {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  font-size: 1.25rem;
  font-weight: 600;
  color: var(--p-primary-color);
  text-decoration: none;
}

.actions,
.user {
  display: flex;
  align-items: center;
  gap: 0.5rem;
}

@media (max-width: 640px) {
  .user-name,
  .brand span {
    display: none;
  }
}
</style>
