<script setup lang="ts">
import InputText from 'primevue/inputtext'
import { formatPhone, normalizePhone, PHONE_MAX_DIGITS } from '@/lib/phone'

/** Telefone com formatação automática; o v-model guarda só os dígitos (sem 55). */
const model = defineModel<string>({ required: true })
defineProps<{ inputId?: string; invalid?: boolean; describedBy?: string }>()

function onInput(event: Event) {
  const input = event.target as HTMLInputElement
  const digits = normalizePhone(input.value).slice(0, PHONE_MAX_DIGITS)
  model.value = digits
  // Reaplica a máscara mesmo quando os dígitos não mudaram (ex.: digitou uma letra).
  input.value = formatPhone(digits)
}
</script>

<template>
  <InputText
    :id="inputId"
    :model-value="formatPhone(model)"
    type="tel"
    inputmode="tel"
    autocomplete="tel"
    placeholder="(11) 91234-5678"
    :invalid="invalid"
    :aria-invalid="invalid || undefined"
    :aria-describedby="describedBy"
    fluid
    @input="onInput"
  />
</template>
