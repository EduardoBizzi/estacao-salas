<script setup lang="ts">
import { computed } from 'vue'
import { Plus } from '@lucide/vue'
import type { Reserva, Sala } from '../api'

const props = defineProps<{ sala: Sala; horario: string; reserva?: Reserva; compacto?: boolean }>()
const emit = defineEmits<{ criar: [salaId: number, horario: string]; abrir: [reserva: Reserva] }>()

const rotulo = computed(() => {
  const { sala, horario, reserva, compacto } = props
  const inicio = compacto ? horario + ' ' : ''
  const local = compacto ? sala.nome : sala.nome + ' às ' + horario

  return reserva
    ? `${inicio}${reserva.atividade}, ${reserva.responsavel}. Abrir reserva ${reserva.codigo}, ${local}.`
    : `${inicio}Livre. Reservar ${local}.`
})
</script>

<template>
  <button
    type="button"
    class="slot"
    :class="{ booked: reserva, available: !reserva }"
    :title="reserva ? 'Código ' + reserva.codigo : undefined"
    :aria-label="rotulo"
    @click="reserva ? emit('abrir', reserva) : emit('criar', sala.id, horario)"
  >
    <time v-if="compacto" :datetime="horario">{{ horario }}</time>
    <template v-if="reserva">
      <strong>{{ reserva.atividade }}</strong>
      <span v-if="!compacto">{{ reserva.responsavel }}</span>
    </template>
    <template v-else-if="compacto"><span>Livre</span></template>
    <template v-else><Plus :size="15" aria-hidden="true" /> Livre</template>
  </button>
</template>
