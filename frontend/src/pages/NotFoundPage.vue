<script setup lang="ts">
import Button from 'primevue/button'
</script>

<template>
  <main class="not-found">
    <h1>Página não encontrada</h1>
    <p>O endereço acessado não existe.</p>
    <RouterLink to="/" custom v-slot="{ navigate }">
      <Button label="Voltar ao início" icon="pi pi-home" @click="navigate" />
    </RouterLink>
  </main>
</template>

<style scoped>
.not-found {
  display: grid;
  place-items: center;
  gap: 0.5rem;
  padding: 4rem 1rem;
  text-align: center;
}
</style>
