import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import { nextTick } from 'vue'
import PrimeVue from 'primevue/config'
import PhoneInput from '../PhoneInput.vue'

async function setup(initial = '') {
  const wrapper = mount(PhoneInput, {
    props: {
      modelValue: initial,
      'onUpdate:modelValue': (value: string) => wrapper.setProps({ modelValue: value }),
    },
    global: { plugins: [PrimeVue] },
    attachTo: document.body,
  })
  await nextTick()
  return { wrapper, input: wrapper.find('input').element as HTMLInputElement }
}

async function type(input: HTMLInputElement, value: string, caret = value.length, inputType = 'insertText') {
  input.focus()
  input.value = value
  input.setSelectionRange(caret, caret)
  input.dispatchEvent(new InputEvent('input', { inputType, bubbles: true }))
  await nextTick()
  await nextTick()
  await nextTick()
}

describe('PhoneInput', () => {
  it('formata o valor inicial', async () => {
    const { input } = await setup('11912345678')
    expect(input.value).toBe('(11) 91234-5678')
  })

  it('colar com +55 formata e emite só os dígitos', async () => {
    const { wrapper, input } = await setup()
    await type(input, '+55 (11) 91234-5678')

    expect(input.value).toBe('(11) 91234-5678')
    expect(wrapper.props('modelValue')).toBe('11912345678')
  })

  it('letra digitada não fica na tela', async () => {
    const { wrapper, input } = await setup('119')
    await type(input, '(11) 9a')

    expect(input.value).toBe('(11) 9')
    expect(wrapper.props('modelValue')).toBe('119')
  })

  it('12º dígito é descartado também na tela', async () => {
    const { wrapper, input } = await setup('11912345678')
    await type(input, '(11) 91234-56789')

    expect(input.value).toBe('(11) 91234-5678')
    expect(wrapper.props('modelValue')).toBe('11912345678')
  })

  it('apagar o hífen apaga o dígito anterior', async () => {
    const { wrapper, input } = await setup('11912345678')
    // "(11) 91234-5678": cursor logo após o "-" (posição 11); backspace remove o "-".
    await type(input, '(11) 912345678', 10, 'deleteContentBackward')

    expect(wrapper.props('modelValue')).toBe('1191235678')
    expect(input.value).toBe('(11) 9123-5678')
    expect(input.selectionStart).toBe(9) // logo após "(11) 9123", onde estava o dígito apagado
  })

  it('editar no meio mantém o cursor depois do dígito digitado', async () => {
    const { wrapper, input } = await setup('1134567890')
    // "(11) 3456-7890": insere "9" logo após "(11) " (posição 5 → 6).
    await type(input, '(11) 93456-7890', 6)

    expect(wrapper.props('modelValue')).toBe('11934567890')
    expect(input.value).toBe('(11) 93456-7890')
    expect(input.selectionStart).toBe(6)
  })
})
