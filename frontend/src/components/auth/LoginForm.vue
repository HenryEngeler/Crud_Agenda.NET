<script setup lang="ts">
import { reactive, ref } from 'vue'
import InputText from 'primevue/inputtext'
import Password from 'primevue/password'
import Button from 'primevue/button'
import Message from 'primevue/message'
import { useToast } from 'primevue/usetoast'
import { loginSchema } from '@/validation/auth'
import { useFormErrors } from '@/composables/useFormErrors'
import { useAuthStore } from '@/stores/auth'

const emit = defineEmits<{ success: [] }>()

const auth = useAuthStore()
const toast = useToast()
const { errors, formError, validate, applyApiError } = useFormErrors()

const form = reactive({ email: '', password: '' })
const loading = ref(false)

async function submit() {
  const data = validate(loginSchema, form)
  if (!data) return

  loading.value = true
  try {
    await auth.login(data)
    emit('success')
  } catch (error) {
    const apiError = applyApiError(error)
    // Falha de conexão/servidor: só o toast (a mensagem não é sobre o formulário).
    if (apiError.status === 0 || apiError.status >= 500) {
      formError.value = null
      toast.add({ severity: 'error', summary: 'Erro', detail: apiError.message, life: 5000 })
    }
  } finally {
    loading.value = false
  }
}
</script>

<template>
  <form class="auth-form" novalidate @submit.prevent="submit">
    <Message v-if="formError" severity="error" :closable="false">{{ formError }}</Message>

    <div class="field">
      <label for="login-email">E-mail</label>
      <InputText
        id="login-email"
        v-model="form.email"
        type="email"
        autocomplete="email"
        :invalid="!!errors.email"
        :aria-describedby="errors.email ? 'login-email-error' : undefined"
        fluid
        autofocus
      />
      <small v-if="errors.email" id="login-email-error" class="field-error">{{ errors.email }}</small>
    </div>

    <div class="field">
      <label for="login-password">Senha</label>
      <Password
        v-model="form.password"
        input-id="login-password"
        :feedback="false"
        toggle-mask
        :input-props="{
          autocomplete: 'current-password',
          'aria-describedby': errors.password ? 'login-password-error' : undefined,
        }"
        :invalid="!!errors.password"
        fluid
      />
      <small v-if="errors.password" id="login-password-error" class="field-error">{{ errors.password }}</small>
    </div>

    <Button type="submit" label="Entrar" icon="pi pi-sign-in" :loading="loading" fluid />
  </form>
</template>

<style scoped>
.auth-form {
  display: flex;
  flex-direction: column;
  gap: 1rem;
}
</style>
