<script setup lang="ts">
import { computed } from 'vue'
import DataTable, { type DataTablePageEvent, type DataTableSortEvent } from 'primevue/datatable'
import Column from 'primevue/column'
import Button from 'primevue/button'
import FavoriteToggle from './FavoriteToggle.vue'
import type { Contact, SortField } from '@/api/contacts'
import { formatDateTime } from '@/lib/date'

const props = defineProps<{
  items: Contact[]
  totalCount: number
  loading: boolean
  page: number
  pageSize: number
  sortBy: SortField
  descending: boolean
  busyIds: ReadonlySet<string>
}>()

const emit = defineEmits<{
  page: [page: number, pageSize: number]
  sort: [field: SortField, descending: boolean]
  'toggle-favorite': [contact: Contact]
  edit: [contact: Contact]
  history: [contact: Contact]
  delete: [contact: Contact]
}>()

const SORTABLE: readonly SortField[] = ['name', 'email', 'createdAt']

const first = computed(() => (props.page - 1) * props.pageSize)

function onPage(event: DataTablePageEvent) {
  emit('page', event.page + 1, event.rows)
}

function onSort(event: DataTableSortEvent) {
  const field = event.sortField as SortField
  if (SORTABLE.includes(field)) emit('sort', field, event.sortOrder === -1)
}
</script>

<template>
  <DataTable
    :value="items"
    data-key="id"
    lazy
    paginator
    :rows="pageSize"
    :first="first"
    :total-records="totalCount"
    :rows-per-page-options="[10, 20, 50]"
    :loading="loading"
    :sort-field="sortBy"
    :sort-order="descending ? -1 : 1"
    paginator-template="FirstPageLink PrevPageLink PageLinks NextPageLink LastPageLink RowsPerPageDropdown CurrentPageReport"
    current-page-report-template="{first}–{last} de {totalRecords}"
    scrollable
    striped-rows
    class="contact-table"
    @page="onPage"
    @sort="onSort"
  >
    <template #empty>
      <div class="empty">
        <i class="pi pi-users" aria-hidden="true" />
        <span>Nenhum contato encontrado.</span>
      </div>
    </template>

    <Column header-class="col-favorite" body-class="col-favorite">
      <template #header>
        <span class="sr-only">Favorito</span>
      </template>
      <template #body="{ data }">
        <FavoriteToggle
          :active="data.isFavorite"
          :name="data.name"
          :loading="busyIds.has(data.id)"
          @toggle="emit('toggle-favorite', data)"
        />
      </template>
    </Column>

    <Column field="name" header="Nome" sortable>
      <template #body="{ data }">
        <span class="name">{{ data.name }}</span>
        <small class="name-phone">{{ data.phoneFormatted }}</small>
      </template>
    </Column>

    <Column field="email" header="E-mail" sortable header-class="col-email" body-class="col-email">
      <template #body="{ data }">
        <a :href="`mailto:${data.email}`">{{ data.email }}</a>
      </template>
    </Column>

    <Column field="phone" header="Telefone" header-class="col-phone" body-class="col-phone">
      <template #body="{ data }">
        <a :href="`tel:+55${data.phone}`" class="phone">{{ data.phoneFormatted }}</a>
      </template>
    </Column>

    <Column field="createdAt" header="Criado em" sortable header-class="col-created" body-class="col-created">
      <template #body="{ data }">{{ formatDateTime(data.createdAt) }}</template>
    </Column>

    <Column header="Ações" header-class="col-actions" body-class="col-actions">
      <template #body="{ data }">
        <div class="actions">
          <Button
            icon="pi pi-pencil"
            text
            rounded
            severity="secondary"
            :disabled="busyIds.has(data.id)"
            :aria-label="`Editar ${data.name}`"
            v-tooltip.top="'Editar'"
            @click="emit('edit', data)"
          />
          <Button
            icon="pi pi-history"
            text
            rounded
            severity="secondary"
            :aria-label="`Histórico de ${data.name}`"
            v-tooltip.top="'Histórico'"
            @click="emit('history', data)"
          />
          <Button
            icon="pi pi-trash"
            text
            rounded
            severity="danger"
            :disabled="busyIds.has(data.id)"
            :aria-label="`Excluir ${data.name}`"
            v-tooltip.top="'Excluir'"
            @click="emit('delete', data)"
          />
        </div>
      </template>
    </Column>
  </DataTable>
</template>

<style scoped>
.empty {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 0.5rem;
  padding: 2rem 0;
  color: var(--p-text-muted-color);
}

.empty .pi {
  font-size: 2rem;
}

.name {
  font-weight: 500;
}

.name-phone {
  display: none;
  color: var(--p-text-muted-color);
}

.phone {
  white-space: nowrap;
}

.actions {
  display: flex;
  gap: 0.125rem;
  justify-content: flex-end;
}

:deep(.col-favorite) {
  width: 3.5rem;
}

:deep(.col-actions) {
  width: 9.5rem;
  text-align: right;
}

@media (max-width: 960px) {
  :deep(.col-created) {
    display: none;
  }
}

@media (max-width: 640px) {
  :deep(.col-email),
  :deep(.col-phone) {
    display: none;
  }

  .name-phone {
    display: block;
  }

  :deep(.col-actions) {
    width: auto;
  }
}
</style>
