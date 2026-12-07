<script setup lang="ts">
import { useRoute, useRouter } from 'vue-router'
import { useToast } from 'primevue/usetoast'
import AuthCard from '@/components/auth/AuthCard.vue'
import RegisterForm from '@/components/auth/RegisterForm.vue'
import { useAuthStore } from '@/stores/auth'
import { safeRedirect } from '@/router/guard'

const route = useRoute()
const router = useRouter()
const toast = useToast()
const auth = useAuthStore()

function onSuccess() {
  toast.add({ severity: 'success', summary: `Bem-vindo(a), ${auth.user?.name}!`, life: 3000 })
  void router.replace(safeRedirect(route.query.redirect))
}
</script>

<template>
  <AuthCard title="Criar conta" subtitle="Cadastre-se para começar a organizar seus contatos.">
    <RegisterForm @success="onSuccess" />
    <template #footer>
      Já tem conta?
      <RouterLink :to="{ name: 'login', query: route.query.redirect ? { redirect: route.query.redirect } : {} }">
        Entrar
      </RouterLink>
    </template>
  </AuthCard>
</template>
