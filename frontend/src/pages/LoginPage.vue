<script setup lang="ts">
import { computed } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import Message from 'primevue/message'
import { useToast } from 'primevue/usetoast'
import AuthCard from '@/components/auth/AuthCard.vue'
import LoginForm from '@/components/auth/LoginForm.vue'
import { useAuthStore } from '@/stores/auth'
import { safeRedirect } from '@/router/guard'

const route = useRoute()
const router = useRouter()
const toast = useToast()
const auth = useAuthStore()

const sessionExpired = computed(() => route.query.expired === '1')

function onSuccess() {
  toast.add({ severity: 'success', summary: `Bem-vindo(a), ${auth.user?.name}!`, life: 3000 })
  void router.replace(safeRedirect(route.query.redirect))
}
</script>

<template>
  <AuthCard title="Entrar" subtitle="Acesse sua agenda de contatos.">
    <Message v-if="sessionExpired" severity="warn" :closable="false" class="expired">
      Sua sessão expirou. Entre novamente.
    </Message>
    <LoginForm @success="onSuccess" />
    <template #footer>
      Não tem conta?
      <RouterLink :to="{ name: 'register', query: route.query.redirect ? { redirect: route.query.redirect } : {} }">
        Criar conta
      </RouterLink>
    </template>
  </AuthCard>
</template>

<style scoped>
.expired {
  margin-bottom: 1rem;
}
</style>
