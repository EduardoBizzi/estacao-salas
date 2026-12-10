<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref } from 'vue'
import { X } from '@lucide/vue'

const props = defineProps<{ titulo: string; descricao?: string; salvando?: boolean }>()
const emit = defineEmits<{ fechar: [] }>()
const dialog = ref<HTMLDialogElement>()

function fechar() {
  if (!props.salvando) dialog.value?.close()
}

function cancelar(event: Event) {
  if (props.salvando) event.preventDefault()
}

onMounted(() => dialog.value?.showModal())
onBeforeUnmount(() => dialog.value?.close())
</script>

<template>
  <dialog ref="dialog" class="dialog" aria-labelledby="dialog-title" @cancel="cancelar" @close="emit('fechar')">
    <div class="dialog-heading">
      <div>
        <h2 id="dialog-title">{{ titulo }}</h2>
        <p v-if="descricao">{{ descricao }}</p>
      </div>
      <button type="button" class="icon-button" aria-label="Fechar janela" :disabled="salvando" @click="fechar">
        <X :size="20" aria-hidden="true" />
      </button>
    </div>
    <slot :fechar="fechar" />
  </dialog>
</template>
