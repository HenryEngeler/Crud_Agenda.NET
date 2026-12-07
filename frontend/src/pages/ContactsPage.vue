<script setup lang="ts">
import { computed, onMounted, reactive, ref, watch } from 'vue'
import Card from 'primevue/card'
import { useToast } from 'primevue/usetoast'
import ContactToolbar from '@/components/contacts/ContactToolbar.vue'
import ContactTable from '@/components/contacts/ContactTable.vue'
import ContactFormDialog from '@/components/contacts/ContactFormDialog.vue'
import ContactHistoryDrawer from '@/components/contacts/ContactHistoryDrawer.vue'
import ConfirmDelete, { useConfirmDelete } from '@/components/contacts/ConfirmDelete.vue'
import { useContacts } from '@/composables/useContacts'
import { toApiError } from '@/api/errors'
import type { Contact } from '@/api/contacts'
import type { ContactInput } from '@/validation/contact'

const toast = useToast()
const confirmDelete = useConfirmDelete()
const contacts = useContacts()
const { items, totalCount, loading, lastError, query } = contacts

const busyIds = reactive(new Set<string>())
const formVisible = ref(false)
const editing = ref<Contact | null>(null)
const historyVisible = ref(false)
const historyContact = ref<Contact | null>(null)

const summary = computed(() => {
  const total = totalCount.value
  if (query.search) return `${total} resultado(s) para "${query.search}"`
  return total === 1 ? '1 contato' : `${total} contatos`
})

watch(lastError, (error) => {
  if (error) toast.add({ severity: 'error', summary: 'Erro ao carregar contatos', detail: error.message, life: 5000 })
})

onMounted(() => void contacts.load())

/** Erro em ação de linha (favoritar/excluir): 404 = sumiu em outra aba; 401 o interceptor já tratou. */
function handleRowError(error: unknown) {
  const apiError = toApiError(error)
  if (apiError.status === 401) return
  if (apiError.status === 404) {
    toast.add({ severity: 'warn', summary: 'Este contato não existe mais.', life: 4000 })
    void contacts.load()
    return
  }
  toast.add({ severity: 'error', summary: 'Erro', detail: apiError.message, life: 5000 })
}

async function withBusy(contact: Contact, action: () => Promise<void>) {
  if (busyIds.has(contact.id)) return
  busyIds.add(contact.id)
  try {
    await action()
  } catch (error) {
    handleRowError(error)
  } finally {
    busyIds.delete(contact.id)
  }
}

function openCreate() {
  editing.value = null
  formVisible.value = true
}

function openEdit(contact: Contact) {
  editing.value = contact
  formVisible.value = true
}

function openHistory(contact: Contact) {
  historyContact.value = contact
  historyVisible.value = true
}

async function save(input: ContactInput, current: Contact | null) {
  if (current) {
    await contacts.update(current, input)
    toast.add({ severity: 'success', summary: 'Contato atualizado.', life: 3000 })
  } else {
    await contacts.create(input)
    toast.add({ severity: 'success', summary: 'Contato criado.', life: 3000 })
  }
}

function toggleFavorite(contact: Contact) {
  void withBusy(contact, async () => {
    const updated = await contacts.toggleFavorite(contact)
    toast.add({
      severity: 'success',
      summary: updated.isFavorite ? 'Adicionado aos favoritos.' : 'Removido dos favoritos.',
      life: 2500,
    })
  })
}

function remove(contact: Contact) {
  confirmDelete(contact, () =>
    withBusy(contact, async () => {
      await contacts.remove(contact)
      toast.add({ severity: 'success', summary: 'Contato excluído.', life: 3000 })
    }),
  )
}
</script>

<template>
  <section class="contacts-page">
    <header class="page-header">
      <div>
        <h1>Meus contatos</h1>
        <p class="summary">{{ summary }}</p>
      </div>
    </header>

    <Card>
      <template #content>
        <div class="content">
          <ContactToolbar :search="query.search" @update:search="contacts.setSearch" @create="openCreate" />
          <ContactTable
            :items="items"
            :total-count="totalCount"
            :loading="loading"
            :page="query.page"
            :page-size="query.pageSize"
            :sort-by="query.sortBy"
            :descending="query.descending"
            :busy-ids="busyIds"
            @page="contacts.setPage"
            @sort="contacts.setSort"
            @toggle-favorite="toggleFavorite"
            @edit="openEdit"
            @history="openHistory"
            @delete="remove"
          />
        </div>
      </template>
    </Card>

    <ContactFormDialog v-model:visible="formVisible" :contact="editing" :save="save" @reload="contacts.load" />
    <ContactHistoryDrawer v-model:visible="historyVisible" :contact="historyContact" />
    <ConfirmDelete />
  </section>
</template>

<style scoped>
.page-header h1 {
  margin: 0;
  font-size: 1.75rem;
}

.summary {
  margin: 0.25rem 0 1rem;
  color: var(--p-text-muted-color);
}

.content {
  display: flex;
  flex-direction: column;
  gap: 1rem;
}
</style>
