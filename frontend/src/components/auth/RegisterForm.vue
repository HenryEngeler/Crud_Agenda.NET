<script setup lang="ts">
import { reactive, ref } from 'vue'
import InputText from 'primevue/inputtext'
import Password from 'primevue/password'
import Button from 'primevue/button'
import Message from 'primevue/message'
import { useToast } from 'primevue/usetoast'
import { registerSchema } from '@/validation/auth'
import { useFormErrors } from '@/composables/useFormErrors'
import { useAuthStore } from '@/stores/auth'

const emit = defineEmits<{ success: [] }>()

const auth = useAuthStore()
const toast = useToast()
const { errors, formError, validate, applyApiError } = useFormErrors()

const form = reactive({ name: '', email: '', password: '', confirmPassword: '' })
const loading = ref(false)

async function submit() {
  const data = validate(registerSchema, form)
  if (!data) return

  loading.value = true
  try {
    await auth.register(data)
    emit('success')
  } catch (error) {
    // E-mail já cadastrado (409) aparece no próprio campo.
    const apiError = applyApiError(error, 'email')
    if (apiError.status === 0 || apiError.status >= 500)
      toast.add({ severity: 'error', summary: 'Erro', detail: apiError.message, life: 5000 })
  } finally {
    loading.value = false
  }
}
</script>

<template>
  <form class="auth-form" novalidate @submit.prevent="submit">
    <Message v-if="formError" severity="error" :closable="false">{{ formError }}</Message>

    <div class="field">
      <label for="register-name">Nome</label>
      <InputText
        id="register-name"
        v-model="form.name"
        autocomplete="name"
        :invalid="!!errors.name"
        fluid
        autofocus
      />
      <small v-if="errors.name" class="field-error">{{ errors.name }}</small>
    </div>

    <div class="field">
      <label for="register-email">E-mail</label>
      <InputText
        id="register-email"
        v-model="form.email"
        type="email"
        autocomplete="email"
        :invalid="!!errors.email"
        fluid
      />
      <small v-if="errors.email" class="field-error">{{ errors.email }}</small>
    </div>

    <div class="field">
      <label for="register-password">Senha</label>
      <Password
        v-model="form.password"
        input-id="register-password"
        toggle-mask
        autocomplete="new-password"
        :invalid="!!errors.password"
        fluid
      >
        <template #footer>
          <small class="hint">Mínimo de 8 caracteres, com maiúscula, minúscula e número.</small>
        </template>
      </Password>
      <small v-if="errors.password" class="field-error">{{ errors.password }}</small>
    </div>

    <div class="field">
      <label for="register-confirm">Confirmar senha</label>
      <Password
        v-model="form.confirmPassword"
        input-id="register-confirm"
        :feedback="false"
        toggle-mask
        autocomplete="new-password"
        :invalid="!!errors.confirmPassword"
        fluid
      />
      <small v-if="errors.confirmPassword" class="field-error">{{ errors.confirmPassword }}</small>
    </div>

    <Button type="submit" label="Criar conta" icon="pi pi-user-plus" :loading="loading" fluid />
  </form>
</template>

<style scoped>
.auth-form {
  display: flex;
  flex-direction: column;
  gap: 1rem;
}

.hint {
  color: var(--p-text-muted-color);
}
</style>
