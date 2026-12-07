<script setup lang="ts">
import Button from 'primevue/button'

/** Botão de alternância: rótulo fixo (com o nome do contato) + aria-pressed indicando o estado. */
defineProps<{ active: boolean; name: string; loading?: boolean }>()
defineEmits<{ toggle: [] }>()
</script>

<template>
  <Button
    :icon="active ? 'pi pi-star-fill' : 'pi pi-star'"
    :class="['favorite-toggle', { active }]"
    text
    rounded
    severity="secondary"
    :loading="loading"
    :aria-pressed="active"
    :aria-label="`Favorito: ${name}`"
    v-tooltip.top="active ? 'Remover dos favoritos' : 'Marcar como favorito'"
    @click="$emit('toggle')"
  />
</template>

<style scoped>
.favorite-toggle.active :deep(.p-button-icon) {
  color: var(--p-yellow-500);
}
</style>
