<script setup lang="ts">
import { nextTick, ref, watch } from 'vue'
import InputText from 'primevue/inputtext'
import { formatPhone, normalizePhone, onlyDigits, PHONE_MAX_DIGITS } from '@/lib/phone'

/** Telefone com formatação automática; o v-model guarda só os dígitos (sem 55). */
const model = defineModel<string>({ required: true })
defineProps<{ inputId?: string; invalid?: boolean; describedBy?: string }>()

/**
 * Texto exibido. O InputText do PrimeVue guarda o que foi digitado em estado interno;
 * por isso o valor passa primeiro pelo texto cru e depois pelo formatado — assim ele
 * sempre muda e o InputText re-sincroniza (ex.: letra digitada ou 12º dígito somem da tela).
 */
const display = ref(formatPhone(model.value))

watch(model, (digits) => {
  if (normalizePhone(display.value).slice(0, PHONE_MAX_DIGITS) !== digits) display.value = formatPhone(digits)
})

/** Posição no texto formatado logo após o n-ésimo dígito. */
function caretAfterDigits(formatted: string, count: number): number {
  if (count <= 0) return formatted.startsWith('(') ? 1 : 0
  let seen = 0
  for (let i = 0; i < formatted.length; i++) {
    if (/\d/.test(formatted[i]!) && ++seen === count) return i + 1
  }
  return formatted.length
}

async function onInput(event: Event) {
  const input = event.target as HTMLInputElement
  const raw = input.value
  const caret = input.selectionStart ?? raw.length
  const inputType = (event as InputEvent).inputType ?? ''

  let digits = normalizePhone(raw).slice(0, PHONE_MAX_DIGITS)
  // Se o 55 do país foi removido, os dígitos antes do cursor diminuem na mesma medida.
  const stripped = onlyDigits(raw).length - normalizePhone(raw).length
  let digitsBeforeCaret = Math.max(0, onlyDigits(raw.slice(0, caret)).length - stripped)

  // Apagou só um separador ("(", ")", " ", "-"): apaga o dígito vizinho, como o usuário espera.
  if (digits === model.value && raw.length < display.value.length) {
    if (inputType === 'deleteContentBackward' && digitsBeforeCaret > 0) {
      digits = digits.slice(0, digitsBeforeCaret - 1) + digits.slice(digitsBeforeCaret)
      digitsBeforeCaret -= 1
    } else if (inputType === 'deleteContentForward') {
      digits = digits.slice(0, digitsBeforeCaret) + digits.slice(digitsBeforeCaret + 1)
    }
  }

  display.value = raw
  model.value = digits
  await nextTick()
  const formatted = formatPhone(digits)
  display.value = formatted
  await nextTick()

  if (document.activeElement === input) {
    const position = caretAfterDigits(formatted, Math.min(digitsBeforeCaret, digits.length))
    input.setSelectionRange(position, position)
  }
}
</script>

<template>
  <InputText
    :id="inputId"
    :model-value="display"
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
