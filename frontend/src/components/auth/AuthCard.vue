<script setup lang="ts">
import Card from 'primevue/card'

defineProps<{ title: string; subtitle: string }>()
</script>

<template>
  <main class="auth-page">
    <div class="brand">
      <i class="pi pi-address-book" aria-hidden="true" />
      <span>Agenda de Contatos</span>
    </div>
    <Card class="auth-card">
      <template #title>{{ title }}</template>
      <template #subtitle>{{ subtitle }}</template>
      <template #content>
        <slot />
      </template>
      <template #footer>
        <div class="auth-footer">
          <slot name="footer" />
        </div>
      </template>
    </Card>
  </main>
</template>

<style scoped>
.auth-page {
  min-height: 100vh;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 1.5rem;
  padding: 2rem 1rem;
}

.brand {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  font-size: 1.5rem;
  font-weight: 600;
  color: var(--p-primary-color);
}

.brand .pi {
  font-size: 1.75rem;
}

.auth-card {
  width: 100%;
  max-width: 26rem;
}

.auth-footer {
  text-align: center;
  color: var(--p-text-muted-color);
}
</style>
