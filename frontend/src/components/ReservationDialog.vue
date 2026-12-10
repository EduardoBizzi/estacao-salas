<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, ref, useId, watch } from 'vue'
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
  buscarParaReagendar?: boolean
  salaId?: number
  horario?: string
}>()

const emit = defineEmits<{ fechar: []; salva: [reserva: Reserva, reagendada: boolean] }>()
const reagendando = Boolean(props.reserva || props.buscarParaReagendar)
const reservaAtual = ref(props.reserva)
const precisaBuscar = computed(() => reagendando && !reservaAtual.value)
const codigo = ref('')
const buscando = ref(false)
const data = ref(props.reserva?.data ?? (reagendando ? '' : props.dia))
const salaId = ref(props.reserva?.salaId ?? props.salaId ?? props.salas[0]?.id)
const horario = ref(props.reserva?.horario ?? props.horario ?? '')
const responsavel = ref('')
const atividade = ref('')
const salvando = ref(false)
const carregando = ref(false)
const erro = ref('')
const erroHorarios = ref('')
const campoData = ref<HTMLInputElement>()
const seletorHorario = ref<HTMLSelectElement>()
const ajudaHorarioId = useId()
const agendaDaData = ref<Agenda>()
const salas = computed(() => agendaDaData.value?.salas ?? props.salas)
const sala = computed(() => salas.value.find(item => item.id === salaId.value))
const salaAtual = computed(() => salas.value.find(item => item.id === reservaAtual.value?.salaId))
const mesmoDiaESala = computed(() =>
  reservaAtual.value?.data === data.value && reservaAtual.value?.salaId === salaId.value,
)
const opcoes = computed(() =>
  (agendaDaData.value?.horarios ?? []).map(valor => ({
    valor,
    ocupado: agendaDaData.value?.reservas.some(item =>
      item.salaId === salaId.value && item.horario === valor && item.codigo !== reservaAtual.value?.codigo,
    ),
    atual: mesmoDiaESala.value && reservaAtual.value?.horario === valor,
  })),
)
const horariosLivres = computed(() => opcoes.value.filter(item => !item.ocupado && !item.atual))
const semHorarios = computed(() =>
  Boolean(agendaDaData.value && sala.value) && !carregando.value &&
  !erroHorarios.value && horariosLivres.value.length === 0,
)
const podeRegistrar = computed(() =>
  !salvando.value && !carregando.value && !erroHorarios.value && Boolean(data.value && sala.value) &&
  horariosLivres.value.some(item => item.valor === horario.value),
)

let controller: AbortController | undefined
let buscaController: AbortController | undefined

async function carregarHorarios(usarAgendaAberta = false) {
  controller?.abort()
  const dataDestino = data.value
  erroHorarios.value = ''
  agendaDaData.value = usarAgendaAberta && props.agenda?.data === dataDestino ? props.agenda : undefined
  carregando.value = Boolean(dataDestino && !agendaDaData.value)
  if (!carregando.value) return

  const pedido = new AbortController()
  controller = pedido
  try {
    const agenda = await api.agenda(dataDestino, pedido.signal)
    if (!pedido.signal.aborted) agendaDaData.value = agenda
  } catch (error) {
    if (!pedido.signal.aborted) erroHorarios.value = mensagemErro(error, 'Não foi possível carregar os horários.')
  } finally {
    if (!pedido.signal.aborted) carregando.value = false
  }
}

watch(() => props.agenda, (agenda) => {
  if (agenda?.data === data.value && !agendaDaData.value && !salvando.value) void carregarHorarios(true)
})

watch(data, () => {
  erro.value = ''
  void carregarHorarios(true)
}, { immediate: true })

watch(salaId, () => {
  if (!reagendando) horario.value = ''
  erro.value = ''
})
watch(horario, () => { erro.value = '' }, { flush: 'sync' })

async function buscarReserva() {
  const valor = codigo.value.trim().toUpperCase()
  if (!valor || buscando.value) return

  const pedido = new AbortController()
  buscaController = pedido
  buscando.value = true
  erro.value = ''
  try {
    const reserva = await api.reserva(valor, pedido.signal)
    if (pedido.signal.aborted) return
    reservaAtual.value = reserva
    data.value = reserva.data
    salaId.value = reserva.salaId
    horario.value = reserva.horario
    await nextTick()
    campoData.value?.focus()
  } catch (error) {
    if (!pedido.signal.aborted) erro.value = mensagemErro(error, 'Não foi possível buscar a reserva. Tente novamente.')
  } finally {
    if (!pedido.signal.aborted) buscando.value = false
  }
}

async function registrar() {
  if (!salaId.value || !podeRegistrar.value) return
  if (!reagendando && (!responsavel.value.trim() || !atividade.value.trim())) {
    erro.value = 'Preencha o responsável e a atividade.'
    return
  }
  salvando.value = true
  erro.value = ''
  let conflito = false
  try {
    const destino = { salaId: salaId.value, data: data.value, horario: horario.value }
    const resultado = reservaAtual.value
      ? await api.reagendar(reservaAtual.value.codigo, destino)
      : await api.criarReserva({
          ...destino,
          responsavel: responsavel.value.trim(), atividade: atividade.value.trim(),
        })
    emit('salva', resultado, reagendando)
  } catch (error) {
    conflito = error instanceof ErroApi && error.status === 409
    if (conflito) horario.value = ''
    erro.value = mensagemErro(error, 'Não foi possível salvar a reserva. Tente novamente.')
    if (conflito) await carregarHorarios()
  } finally {
    salvando.value = false
    if (conflito) {
      await nextTick()
      if (seletorHorario.value && !seletorHorario.value.disabled) seletorHorario.value.focus()
    }
  }
}

function fechar() {
  emit('fechar')
}

onBeforeUnmount(() => {
  controller?.abort()
  buscaController?.abort()
})
</script>

<template>
  <ModalPanel
    v-slot="{ fechar: fecharPainel }"
    :titulo="reservaAtual ? 'Reagendar ' + reservaAtual.codigo : reagendando ? 'Reagendar reserva' : 'Nova reserva'"
    :descricao="reservaAtual ? 'Altere a sala, a data ou o horário da reserva.' : undefined"
    :salvando="salvando"
    @fechar="fechar"
  >
    <form v-if="precisaBuscar" class="dialog-form" @submit.prevent="buscarReserva">
      <label class="field">
        <span>Código da reserva</span>
        <input
          v-model="codigo"
          placeholder="RES-104"
          maxlength="24"
          autocomplete="off"
          autocapitalize="characters"
          spellcheck="false"
          :disabled="buscando"
          :aria-invalid="Boolean(erro)"
          required
          autofocus
          @input="erro = ''"
        />
      </label>
      <p v-if="erro" class="form-error" role="alert"><AlertCircle :size="17" aria-hidden="true" /> {{ erro }}</p>
      <div class="dialog-actions">
        <button class="button quiet" type="button" @click="fecharPainel">Cancelar</button>
        <button class="button primary" type="submit" :disabled="buscando || !codigo.trim()">
          {{ buscando ? 'Buscando…' : 'Buscar reserva' }}
        </button>
      </div>
    </form>

    <form v-else class="dialog-form" @submit.prevent="registrar">
      <div v-if="reservaAtual" class="reservation-summary">
        <strong>{{ reservaAtual.atividade }}</strong>
        <p>Responsável: {{ reservaAtual.responsavel }}</p>
        <ul>
          <li><DoorOpen :size="15" aria-hidden="true" /> {{ salaAtual?.nome ?? 'Sala ' + reservaAtual.salaId }}</li>
          <li><CalendarDays :size="15" aria-hidden="true" /> {{ formatarDia(reservaAtual.data, { dateStyle: 'short' }) }}</li>
          <li><Clock3 :size="15" aria-hidden="true" /> Horário atual: {{ reservaAtual.horario }}</li>
        </ul>
      </div>
      <p v-else class="date-note">
        <CalendarDays :size="17" aria-hidden="true" /> {{ formatarDia(data, { weekday: 'long', day: 'numeric', month: 'long' }) }}
      </p>
      <div :class="{ 'form-pair': reagendando }">
        <label v-if="reagendando" class="field">
          <span>Data de destino</span>
          <input
            ref="campoData"
            v-model="data"
            type="date"
            min="0001-01-01"
            max="9999-12-31"
            :disabled="salvando"
            required
            autofocus
          />
        </label>
        <label class="field">
          <span>{{ reagendando ? 'Sala de destino' : 'Sala' }}</span>
          <select v-model.number="salaId" :disabled="salvando" required>
            <option v-for="item in salas" :key="item.id" :value="item.id">{{ item.nome }} · {{ item.capacidade }} lugares</option>
          </select>
        </label>
      </div>
      <div v-if="!reagendando" class="form-pair">
        <label class="field">
          <span>Responsável</span>
          <input v-model="responsavel" maxlength="100" :disabled="salvando" required autofocus />
        </label>
        <label class="field">
          <span>Atividade</span>
          <input v-model="atividade" maxlength="140" :disabled="salvando" required />
        </label>
      </div>

      <label class="field">
        <span>{{ reagendando ? 'Horário de destino' : 'Horário' }}</span>
        <select
          ref="seletorHorario"
          v-model="horario"
          :disabled="!data || carregando || salvando || Boolean(erroHorarios) || semHorarios"
          :aria-describedby="semHorarios ? ajudaHorarioId : undefined"
          required
        >
          <option value="" disabled>{{ carregando ? 'Carregando horários…' : 'Selecione um horário' }}</option>
          <option v-for="item in opcoes" :key="item.valor" :disabled="Boolean(item.ocupado) || item.atual" :value="item.valor">
            {{ item.valor }}{{ item.atual ? ' · atual' : item.ocupado ? ' · ocupado' : '' }}
          </option>
        </select>
      </label>
      <p v-if="semHorarios" :id="ajudaHorarioId" class="availability-note" role="status">
        {{ reagendando ? 'Nenhuma opção de horário nesta sala e data. Escolha outro dia ou sala.' : 'Sem horários livres. Escolha outra sala ou volte à agenda e altere a data.' }}
      </p>

      <p v-if="erro" class="form-error" role="alert"><AlertCircle :size="17" aria-hidden="true" /> {{ erro }}</p>
      <div v-if="erroHorarios" class="form-error" role="alert">
        <span>{{ erroHorarios }}</span>
        <button class="button quiet" type="button" @click="carregarHorarios()">Tentar novamente</button>
      </div>
      <div class="dialog-actions">
        <button class="button quiet" type="button" :disabled="salvando" @click="fecharPainel">Cancelar</button>
        <button
          class="button primary"
          type="submit"
          :disabled="!podeRegistrar"
        >
          {{ salvando ? 'Salvando…' : reagendando ? 'Confirmar reagendamento' : 'Registrar reserva' }}
          <ArrowRight v-if="!salvando" :size="16" aria-hidden="true" />
        </button>
      </div>
    </form>
  </ModalPanel>
</template>

<style scoped>
.availability-note { color: var(--muted); font-size: 13px; line-height: 1.4; }
</style>
