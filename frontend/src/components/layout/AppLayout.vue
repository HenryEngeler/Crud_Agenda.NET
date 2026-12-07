<script setup lang="ts">
import AppHeader from './AppHeader.vue'
</script>

<template>
  <div class="app-layout">
    <AppHeader />
    <main class="app-content">
      <RouterView />
    </main>
  </div>
</template>

<style scoped>
.app-content {
  max-width: 72rem;
  margin: 0 auto;
  padding: 1.5rem 1rem;
}
</style>
