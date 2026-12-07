<script lang="ts">
import { useConfirm } from 'primevue/useconfirm'
import type { Contact } from '@/api/contacts'

export const DELETE_GROUP = 'delete'

/** Pede confirmação antes de excluir (renderizada pelo <ConfirmDelete/> da página). */
export function useConfirmDelete() {
  const confirm = useConfirm()

  return (contact: Contact, onAccept: () => void) =>
    confirm.require({
      group: DELETE_GROUP,
      header: 'Excluir contato',
      message: `Excluir "${contact.name}"? Esta ação não pode ser desfeita.`,
      icon: 'pi pi-exclamation-triangle',
      rejectProps: { label: 'Cancelar', severity: 'secondary', outlined: true },
      acceptProps: { label: 'Excluir', severity: 'danger', icon: 'pi pi-trash' },
      defaultFocus: 'reject',
      accept: onAccept,
    })
}
</script>

<script setup lang="ts">
import ConfirmDialog from 'primevue/confirmdialog'
</script>

<template>
  <ConfirmDialog :group="DELETE_GROUP" :style="{ width: '28rem' }" :breakpoints="{ '575px': '92vw' }" />
</template>
