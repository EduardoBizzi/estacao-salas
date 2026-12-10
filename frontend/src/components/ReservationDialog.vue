<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { AlertCircle, ArrowRight, CalendarDays, Clock3, DoorOpen } from '@lucide/vue'
import { api, ErroApi, mensagemErro } from '../api'
import type { Agenda, Reserva, Sala } from '../api'
import { formatarDia } from '../datas'
import ModalPanel from './ModalPanel.vue'

const props = defineProps<{
  dia: string
  salas: Sala[]
  agenda?: Agenda
  reserva?: Reserva
  salaId?: number
  horario?: string
}>()

const emit = defineEmits<{ fechar: []; salva: [reserva: Reserva, reagendada: boolean] }>()
const data = props.reserva?.data ?? props.dia
const salaId = ref(props.reserva?.salaId ?? props.salaId ?? props.salas[0]?.id)
const horario = ref(props.horario ?? '')
const responsavel = ref(props.reserva?.responsavel ?? '')
const atividade = ref(props.reserva?.atividade ?? '')
const salvando = ref(false)
const carregando = ref(false)
const erro = ref('')
const erroHorarios = ref('')
const agendaDaData = ref(props.agenda?.data === data ? props.agenda : undefined)
const salas = computed(() => agendaDaData.value?.salas ?? props.salas)
const sala = computed(() => salas.value.find(item => item.id === salaId.value))
const opcoes = computed(() =>
  (agendaDaData.value?.horarios ?? []).map(valor => ({
    valor,
    ocupado: agendaDaData.value?.reservas.some(item => item.salaId === salaId.value && item.horario === valor),
    atual: props.reserva?.horario === valor,
  })),
)
const podeRegistrar = computed(() =>
  !salvando.value && !carregando.value && !erroHorarios.value && Boolean(sala.value) &&
  opcoes.value.some(item => item.valor === horario.value && !item.ocupado && !item.atual),
)

let controller: AbortController | undefined

async function carregarHorarios() {
  controller?.abort()
  carregando.value = true
  erroHorarios.value = ''
  const pedido = new AbortController()
  controller = pedido
  try {
    agendaDaData.value = await api.agenda(data, pedido.signal)
  } catch (error) {
    if (!pedido.signal.aborted) erroHorarios.value = mensagemErro(error, 'Não foi possível carregar os horários.')
  } finally {
    if (!pedido.signal.aborted) carregando.value = false
  }
}

watch(() => props.agenda, (agenda) => {
  if (agenda?.data === data) agendaDaData.value = agenda
})

if (!agendaDaData.value) void carregarHorarios()

watch(salaId, () => { horario.value = '' })
watch(horario, () => { erro.value = '' })

async function registrar() {
  if (!salaId.value || !podeRegistrar.value) return
  if (!props.reserva && (!responsavel.value.trim() || !atividade.value.trim())) {
    erro.value = 'Preencha o responsável e a atividade.'
    return
  }
  salvando.value = true
  erro.value = ''
  try {
    const resultado = props.reserva
      ? await api.reagendar(props.reserva.codigo, horario.value)
      : await api.criarReserva({
          salaId: salaId.value, data, horario: horario.value,
          responsavel: responsavel.value.trim(), atividade: atividade.value.trim(),
        })
    emit('salva', resultado, Boolean(props.reserva))
  } catch (error) {
    erro.value = mensagemErro(error, 'Não foi possível salvar a reserva. Tente novamente.')
    if (error instanceof ErroApi && error.status === 409) void carregarHorarios()
  } finally {
    salvando.value = false
  }
}

function fechar() {
  emit('fechar')
}

onBeforeUnmount(() => controller?.abort())
</script>

<template>
  <ModalPanel
    v-slot="{ fechar: fecharPainel }"
    :titulo="reserva ? 'Reserva ' + reserva.codigo : 'Nova reserva'"
    :descricao="reserva ? 'Escolha um novo horário para esta reserva.' : 'Selecione a sala e preencha os dados do atendimento.'"
    :salvando="salvando"
    @fechar="fechar"
  >
    <form class="dialog-form" @submit.prevent="registrar">
      <div v-if="reserva" class="reservation-summary">
        <strong>{{ reserva.atividade }}</strong>
        <p>Responsável: {{ reserva.responsavel }}</p>
        <ul>
          <li><DoorOpen :size="15" aria-hidden="true" /> {{ sala?.nome ?? 'Sala ' + reserva.salaId }}</li>
          <li><CalendarDays :size="15" aria-hidden="true" /> {{ formatarDia(data, { day: 'numeric', month: 'long' }) }}</li>
          <li><Clock3 :size="15" aria-hidden="true" /> Horário atual: {{ reserva.horario }}</li>
        </ul>
      </div>
      <template v-else>
        <p class="date-note"><CalendarDays :size="17" aria-hidden="true" /> {{ formatarDia(data, { weekday: 'long', day: 'numeric', month: 'long' }) }}</p>
        <label class="field">
          <span>Sala</span>
          <select v-model.number="salaId" :disabled="salvando" required>
            <option v-for="item in salas" :key="item.id" :value="item.id">{{ item.nome }} · {{ item.capacidade }} lugares</option>
          </select>
        </label>
        <div class="form-pair">
          <label class="field">
            <span>Responsável</span>
            <input v-model="responsavel" maxlength="100" :disabled="salvando" required autofocus />
          </label>
          <label class="field">
            <span>Atividade</span>
            <input v-model="atividade" maxlength="120" :disabled="salvando" required />
          </label>
        </div>
      </template>

      <label class="field">
        <span>{{ reserva ? 'Novo horário' : 'Horário' }}</span>
        <select v-model="horario" :disabled="carregando || salvando || Boolean(erroHorarios)" :autofocus="Boolean(reserva)" required>
          <option value="" disabled>{{ carregando ? 'Carregando horários…' : 'Selecione um horário' }}</option>
          <option v-for="item in opcoes" :key="item.valor" :disabled="Boolean(item.ocupado) || item.atual" :value="item.valor">
            {{ item.valor }}{{ item.atual ? ' · atual' : item.ocupado ? ' · ocupado' : '' }}
          </option>
        </select>
      </label>

      <p v-if="erro" class="form-error" role="alert"><AlertCircle :size="17" aria-hidden="true" /> {{ erro }}</p>
      <div v-if="erroHorarios" class="form-error" role="alert">
        <span>{{ erroHorarios }}</span>
        <button class="button quiet" type="button" @click="carregarHorarios">Tentar novamente</button>
      </div>
      <div class="dialog-actions">
        <button class="button quiet" type="button" :disabled="salvando" @click="fecharPainel">Cancelar</button>
        <button
          class="button primary"
          type="submit"
          :disabled="!podeRegistrar"
        >
          {{ salvando ? 'Salvando…' : reserva ? 'Confirmar reagendamento' : 'Registrar reserva' }}
          <ArrowRight v-if="!salvando" :size="16" aria-hidden="true" />
        </button>
      </div>
    </form>
  </ModalPanel>
</template>
