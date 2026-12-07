<script setup lang="ts">
import { computed, reactive, ref, watch } from 'vue'
import Dialog from 'primevue/dialog'
import InputText from 'primevue/inputtext'
import ToggleSwitch from 'primevue/toggleswitch'
import Button from 'primevue/button'
import Message from 'primevue/message'
import { useToast } from 'primevue/usetoast'
import PhoneInput from './PhoneInput.vue'
import { contactsApi, type Contact } from '@/api/contacts'
import { toApiError } from '@/api/errors'
import { contactSchema, type ContactInput } from '@/validation/contact'
import { useFormErrors } from '@/composables/useFormErrors'

const props = defineProps<{
  visible: boolean
  contact: Contact | null
  /** Recebe o contato atual (pode ter sido recarregado no diálogo) para enviar a versão certa. */
  save: (input: ContactInput, current: Contact | null) => Promise<unknown>
}>()

const emit = defineEmits<{ 'update:visible': [value: boolean]; reload: [] }>()

const toast = useToast()
const { errors, formError, validate, applyApiError, reset } = useFormErrors()

const form = reactive({ name: '', email: '', phone: '', isFavorite: false })
const saving = ref(false)
const reloading = ref(false)
const staleVersion = ref(false)
const reloaded = ref(false)
// Cópia local: "Recarregar" troca pelo estado atual do servidor sem depender do pai.
const current = ref<Contact | null>(null)
// Muda a cada abertura: respostas de "Recarregar" de uma abertura anterior são ignoradas.
let session = 0

const isEdit = computed(() => current.value !== null)

function fill(contact: Contact | null) {
  current.value = contact
  form.name = contact?.name ?? ''
  form.email = contact?.email ?? ''
  form.phone = contact?.phone ?? ''
  form.isFavorite = contact?.isFavorite ?? false
}

watch(
  () => props.visible,
  (open) => {
    session++
    reloading.value = false
    if (!open) return
    reset()
    staleVersion.value = false
    reloaded.value = false
    fill(props.contact)
  },
  { immediate: true },
)

function close() {
  emit('update:visible', false)
}

function conflictField(message: string): string | undefined {
  if (message.includes('e-mail')) return 'email'
  if (message.includes('telefone')) return 'phone'
  return undefined
}

async function submit() {
  const data = validate(contactSchema, form)
  if (!data) return

  saving.value = true
  reloaded.value = false
  try {
    await props.save(data, current.value)
    close()
  } catch (error) {
    const apiError = applyApiError(error)
    if (apiError.status === 409) {
      const field = conflictField(apiError.message)
      if (field) {
        formError.value = null
        errors.value = { [field]: apiError.message }
      } else {
        staleVersion.value = true
      }
    } else if (apiError.status === 404) {
      gone()
    } else if (apiError.status === 0 || apiError.status >= 500) {
      formError.value = null
      toast.add({ severity: 'error', summary: 'Erro', detail: apiError.message, life: 5000 })
    } else if (apiError.status === 401) {
      formError.value = null
    }
  } finally {
    saving.value = false
  }
}

function gone() {
  toast.add({ severity: 'warn', summary: 'Este contato não existe mais.', life: 4000 })
  emit('reload')
  close()
}

/** Busca a versão atual do contato e mantém o diálogo aberto para o usuário revisar. */
async function reload() {
  if (!current.value) return
  const opened = session
  reloading.value = true
  try {
    const latest = await contactsApi.get(current.value.id)
    if (opened !== session) return
    reset()
    staleVersion.value = false
    fill(latest)
    reloaded.value = true
    emit('reload')
  } catch (error) {
    if (opened !== session) return
    const apiError = toApiError(error)
    if (apiError.status === 404) gone()
    else if (apiError.status !== 401)
      toast.add({ severity: 'error', summary: 'Erro', detail: apiError.message, life: 5000 })
  } finally {
    if (opened === session) reloading.value = false
  }
}
</script>

<template>
  <Dialog
    :visible="visible"
    modal
    :header="isEdit ? 'Editar contato' : 'Novo contato'"
    :style="{ width: '32rem' }"
    :breakpoints="{ '575px': '94vw' }"
    :closable="!saving && !reloading"
    @update:visible="emit('update:visible', $event)"
  >
    <form id="contact-form" class="contact-form" novalidate @submit.prevent="submit">
      <Message v-if="reloaded" severity="info" :closable="false">
        Os dados foram recarregados. Revise e salve novamente.
      </Message>
      <Message v-if="formError" severity="error" :closable="false">
        {{ formError }}
        <Button
          v-if="staleVersion"
          label="Recarregar"
          icon="pi pi-refresh"
          size="small"
          text
          class="reload"
          :loading="reloading"
          @click="reload"
        />
      </Message>

      <div class="field">
        <label for="contact-name">Nome</label>
        <InputText
          id="contact-name"
          v-model="form.name"
          autocomplete="off"
          :invalid="!!errors.name"
          :aria-describedby="errors.name ? 'contact-name-error' : undefined"
          fluid
          autofocus
        />
        <small v-if="errors.name" id="contact-name-error" class="field-error">{{ errors.name }}</small>
      </div>

      <div class="field">
        <label for="contact-email">E-mail</label>
        <InputText
          id="contact-email"
          v-model="form.email"
          type="email"
          autocomplete="off"
          :invalid="!!errors.email"
          :aria-describedby="errors.email ? 'contact-email-error' : undefined"
          fluid
        />
        <small v-if="errors.email" id="contact-email-error" class="field-error">{{ errors.email }}</small>
      </div>

      <div class="field">
        <label for="contact-phone">Telefone</label>
        <PhoneInput
          v-model="form.phone"
          input-id="contact-phone"
          :invalid="!!errors.phone"
          :described-by="errors.phone ? 'contact-phone-error' : undefined"
        />
        <small v-if="errors.phone" id="contact-phone-error" class="field-error">{{ errors.phone }}</small>
      </div>

      <div v-if="!isEdit" class="favorite">
        <ToggleSwitch v-model="form.isFavorite" input-id="contact-favorite" />
        <label for="contact-favorite">Marcar como favorito</label>
      </div>
    </form>

    <template #footer>
      <Button label="Cancelar" severity="secondary" text :disabled="saving || reloading" @click="close" />
      <Button
        type="submit"
        form="contact-form"
        :label="isEdit ? 'Salvar' : 'Criar contato'"
        icon="pi pi-check"
        :loading="saving"
        :disabled="reloading"
      />
    </template>
  </Dialog>
</template>

<style scoped>
.contact-form {
  display: flex;
  flex-direction: column;
  gap: 1rem;
}

.favorite {
  display: flex;
  align-items: center;
  gap: 0.5rem;
}

.reload {
  margin-left: 0.25rem;
}
</style>
