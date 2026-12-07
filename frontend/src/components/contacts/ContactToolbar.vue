<script setup lang="ts">
import { ref, watch } from 'vue'
import IconField from 'primevue/iconfield'
import InputIcon from 'primevue/inputicon'
import InputText from 'primevue/inputtext'
import Button from 'primevue/button'
import { useDebouncedRef } from '@/composables/useDebouncedRef'
import { MAX_SEARCH_LENGTH } from '@/composables/useContacts'

const props = defineProps<{ search: string }>()
const emit = defineEmits<{ 'update:search': [value: string]; create: [] }>()

const term = ref(props.search)
const debounced = useDebouncedRef(term, 300)

// Espaços nas pontas não mudam a busca (a API ignora): só emite quando o termo efetivo muda.
watch(debounced, (value) => {
  if (value.trim() !== props.search.trim()) emit('update:search', value)
})
watch(
  () => props.search,
  (value) => {
    if (value !== term.value.trim()) term.value = value
  },
)
</script>

<template>
  <div class="contact-toolbar">
    <IconField class="search">
      <InputIcon class="pi pi-search" />
      <InputText
        v-model="term"
        type="search"
        placeholder="Buscar por nome, e-mail ou telefone"
        aria-label="Buscar contatos"
        :maxlength="MAX_SEARCH_LENGTH"
        fluid
      />
    </IconField>
    <Button label="Novo contato" icon="pi pi-plus" @click="emit('create')" />
  </div>
</template>

<style scoped>
.contact-toolbar {
  display: flex;
  gap: 0.75rem;
  align-items: center;
  flex-wrap: wrap;
}

.search {
  flex: 1 1 18rem;
}
</style>
