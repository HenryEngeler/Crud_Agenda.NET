import { onScopeDispose, ref, watch, type Ref } from 'vue'

/** Cópia de `source` que só acompanha as mudanças depois de `delayMs` sem novas alterações. */
export function useDebouncedRef<T>(source: Ref<T>, delayMs: number): Ref<T> {
  const debounced = ref(source.value) as Ref<T>
  let timer: ReturnType<typeof setTimeout> | undefined

  watch(source, (value) => {
    clearTimeout(timer)
    timer = setTimeout(() => (debounced.value = value), delayMs)
  })

  onScopeDispose(() => clearTimeout(timer))
  return debounced
}
