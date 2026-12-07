<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import Drawer from 'primevue/drawer'
import Timeline from 'primevue/timeline'
import Skeleton from 'primevue/skeleton'
import Message from 'primevue/message'
import Button from 'primevue/button'
import { contactsApi, type Contact, type ContactHistoryEntry } from '@/api/contacts'
import { toApiError } from '@/api/errors'
import { formatDateTime } from '@/lib/date'
import { describeHistoryEntry } from './history'

const props = defineProps<{ visible: boolean; contact: Contact | null }>()
const emit = defineEmits<{ 'update:visible': [value: boolean] }>()

const entries = ref<ContactHistoryEntry[]>([])
const loading = ref(false)
const error = ref<string | null>(null)
let requestId = 0

const events = computed(() =>
  [...entries.value].reverse().map((entry) => ({
    ...describeHistoryEntry(entry),
    id: entry.id,
    when: formatDateTime(entry.occurredAt),
  })),
)

async function load() {
  if (!props.contact) return
  const id = ++requestId
  loading.value = true
  error.value = null
  try {
    const result = await contactsApi.history(props.contact.id)
    if (id === requestId) entries.value = result
  } catch (e) {
    const apiError = toApiError(e)
    if (id === requestId && apiError.status !== 401) error.value = apiError.message
  } finally {
    if (id === requestId) loading.value = false
  }
}

watch(
  () => [props.visible, props.contact?.id] as const,
  ([open]) => {
    if (open) {
      entries.value = []
      void load()
    }
  },
  { immediate: true },
)
</script>

<template>
  <Drawer
    :visible="visible"
    position="right"
    :header="contact ? `Histórico — ${contact.name}` : 'Histórico'"
    class="history-drawer"
    @update:visible="emit('update:visible', $event)"
  >
    <div v-if="loading && entries.length === 0" class="loading" aria-busy="true">
      <Skeleton v-for="n in 3" :key="n" height="4rem" />
    </div>

    <Message v-else-if="error" severity="error" :closable="false">{{ error }}</Message>

    <div v-else-if="events.length === 0" class="empty">
      <i class="pi pi-clock" aria-hidden="true" />
      <p>Nenhum registro ainda. O histórico é gravado pelo Worker e pode levar alguns segundos.</p>
      <Button label="Atualizar" icon="pi pi-refresh" text size="small" :loading="loading" @click="load" />
    </div>

    <template v-else>
      <div class="toolbar">
        <Button label="Atualizar" icon="pi pi-refresh" text size="small" :loading="loading" @click="load" />
      </div>
      <Timeline :value="events" class="timeline">
        <template #marker="{ item }">
          <span :class="['marker', `marker-${item.severity}`]">
            <i :class="item.icon" aria-hidden="true" />
          </span>
        </template>
        <template #content="{ item }">
          <div class="event">
            <strong>{{ item.label }}</strong>
            <small class="when">{{ item.when }}</small>
            <ul v-if="item.details.length" class="details">
              <li v-for="detail in item.details" :key="detail">{{ detail }}</li>
            </ul>
          </div>
        </template>
      </Timeline>
    </template>
  </Drawer>
</template>

<style scoped>
.loading {
  display: flex;
  flex-direction: column;
  gap: 0.75rem;
}

.empty {
  display: flex;
  flex-direction: column;
  align-items: center;
  text-align: center;
  color: var(--p-text-muted-color);
  padding: 2rem 0.5rem;
}

.empty .pi {
  font-size: 2rem;
}

.toolbar {
  display: flex;
  justify-content: flex-end;
  margin-bottom: 0.5rem;
}

.timeline :deep(.p-timeline-event-opposite) {
  display: none;
}

.marker {
  display: flex;
  align-items: center;
  justify-content: center;
  width: 2rem;
  height: 2rem;
  border-radius: 50%;
  color: #fff;
  background: var(--p-surface-500);
}

.marker-success {
  background: var(--p-green-500);
}

.marker-info {
  background: var(--p-blue-500);
}

.marker-warn {
  background: var(--p-yellow-500);
}

.marker-danger {
  background: var(--p-red-500);
}

.event {
  display: flex;
  flex-direction: column;
  gap: 0.125rem;
  padding-bottom: 1rem;
}

.when {
  color: var(--p-text-muted-color);
}

.details {
  margin: 0.25rem 0 0;
  padding-left: 1rem;
}
</style>

<style>
.history-drawer.p-drawer {
  width: min(28rem, 100vw);
}
</style>
