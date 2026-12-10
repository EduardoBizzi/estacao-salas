<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, useId, watch } from 'vue'
import { AlertCircle, ArrowLeft, ArrowRight, CalendarDays, ChevronRight, Clock3, DoorOpen } from '@lucide/vue'
import { api, ErroApi, mensagemErro } from '../api'
import type { Agenda, Reserva, ResultadoBuscaReservas, Sala } from '../api'
import { formatarDia } from '../datas'
import ModalPanel from './ModalPanel.vue'

const props = defineProps<{
  dia: string
  salas: Sala[]
  agenda?: Agenda
  reserva?: Reserva
  buscarParaReagendar?: boolean
  buscaInicial?: string
  salaId?: number
  horario?: string
}>()

const emit = defineEmits<{ fechar: []; salva: [reserva: Reserva, reagendada: boolean] }>()
const reagendando = Boolean(props.reserva || props.buscarParaReagendar)
const reservaAtual = ref(props.reserva)
const precisaBuscar = computed(() => reagendando && !reservaAtual.value)
const termoBusca = ref(props.buscaInicial ?? '')
const resultadoBusca = ref<ResultadoBuscaReservas>()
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
const campoBusca = ref<HTMLInputElement>()
const listaResultados = ref<HTMLUListElement>()
const seletorHorario = ref<HTMLSelectElement>()
const ajudaHorarioId = useId()
const agendaDaData = ref<Agenda>()
const salas = computed(() => agendaDaData.value?.salas ?? props.salas)
const sala = computed(() => salas.value.find(item => item.id === salaId.value))
const nomesDasSalas = computed(() => new Map(salas.value.map(item => [item.id, item.nome])))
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

async function escolherReserva(reserva: Reserva) {
  reservaAtual.value = reserva
  data.value = reserva.data
  salaId.value = reserva.salaId
  horario.value = reserva.horario
  erro.value = ''
  await nextTick()
  campoData.value?.focus()
}

async function focarResultado() {
  await nextTick()
  const alvo = listaResultados.value?.querySelector('button') ?? campoBusca.value
  alvo?.focus()
}

async function voltarAosResultados() {
  reservaAtual.value = undefined
  data.value = ''
  erro.value = ''
  await focarResultado()
}

function limparBusca() {
  resultadoBusca.value = undefined
  erro.value = ''
}

async function buscarReserva() {
  const termo = termoBusca.value.trim()
  if (!termo || buscando.value) return

  const pedido = new AbortController()
  buscaController = pedido
  buscando.value = true
  limparBusca()
  try {
    const resultado = await api.pesquisarReservas(termo, pedido.signal)
    if (pedido.signal.aborted) return

    resultadoBusca.value = resultado
    const exata = resultado.reservas.find(item => item.codigo === termo.toUpperCase())
    const reserva = exata ?? (resultado.reservas.length === 1 ? resultado.reservas[0] : undefined)
    if (reserva) await escolherReserva(reserva)
    else await focarResultado()
  } catch (error) {
    if (!pedido.signal.aborted) {
      erro.value = mensagemErro(error, 'Não foi possível buscar as reservas. Tente novamente.')
      campoBusca.value?.focus()
    }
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

onMounted(() => {
  if (props.buscaInicial) void buscarReserva()
})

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
        <span>Código, responsável ou atividade</span>
        <input
          ref="campoBusca"
          v-model="termoBusca"
          type="search"
          placeholder="RES-104, Camila ou lideranças"
          maxlength="140"
          autocomplete="off"
          autocapitalize="none"
          enterkeyhint="search"
          spellcheck="false"
          :readonly="buscando"
          :aria-invalid="Boolean(erro)"
          required
          autofocus
          @input="limparBusca"
        />
      </label>
      <p v-if="erro" class="form-error" role="alert"><AlertCircle :size="17" aria-hidden="true" /> {{ erro }}</p>
      <div v-if="resultadoBusca" class="search-results">
        <template v-if="resultadoBusca.reservas.length">
          <p role="status">Selecione uma reserva</p>
          <ul ref="listaResultados" role="list" aria-label="Reservas encontradas">
            <li v-for="reserva in resultadoBusca.reservas" :key="reserva.codigo">
              <button type="button" class="reservation-result" @click="escolherReserva(reserva)">
                <span>
                  <strong>{{ reserva.atividade }}</strong>
                  <span>{{ reserva.responsavel }} · {{ reserva.codigo }}</span>
                  <span>
                    {{ nomesDasSalas.get(reserva.salaId) ?? 'Sala ' + reserva.salaId }}
                    · {{ formatarDia(reserva.data, { dateStyle: 'short' }) }} às {{ reserva.horario }}
                  </span>
                </span>
                <ChevronRight :size="17" aria-hidden="true" />
              </button>
            </li>
          </ul>
          <p v-if="resultadoBusca.temMais">Refine a busca para encontrar outras reservas.</p>
        </template>
        <p v-else role="status">Nenhuma reserva encontrada.</p>
      </div>
      <div class="dialog-actions">
        <button class="button quiet" type="button" @click="fecharPainel">Cancelar</button>
        <button class="button primary" type="submit" :disabled="buscando || !termoBusca.trim()">
          {{ buscando ? 'Buscando…' : 'Buscar' }}
        </button>
      </div>
    </form>

    <form v-else class="dialog-form" @submit.prevent="registrar">
      <button
        v-if="resultadoBusca && resultadoBusca.reservas.length > 1"
        type="button"
        class="button quiet search-back"
        :disabled="salvando"
        @click="voltarAosResultados"
      >
        <ArrowLeft :size="16" aria-hidden="true" /> Voltar aos resultados
      </button>
      <div v-if="reservaAtual" class="reservation-summary">
        <strong>{{ reservaAtual.atividade }}</strong>
        <p>Responsável: {{ reservaAtual.responsavel }}</p>
        <ul>
          <li><DoorOpen :size="15" aria-hidden="true" /> {{ nomesDasSalas.get(reservaAtual.salaId) ?? 'Sala ' + reservaAtual.salaId }}</li>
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
.search-results { display: grid; gap: 8px; color: var(--muted); font-size: 13px; }
.search-results ul {
  display: grid;
  gap: 6px;
  max-height: min(42dvh, 340px);
  overflow: auto;
  list-style: none;
  padding: 3px;
  margin: -3px;
}
.reservation-result {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 10px;
  width: 100%;
  padding: 9px 11px;
  border: 1px solid var(--line-control);
  border-radius: 8px;
  background: var(--surface);
  color: var(--muted);
  text-align: left;
  overflow-wrap: anywhere;
}
.reservation-result:hover { background: var(--mint); color: var(--green-ink); }
.reservation-result > span { display: grid; gap: 3px; }
.reservation-result strong { color: var(--ink); font-size: 14px; }
.reservation-result:hover strong { color: inherit; }
.reservation-result svg { flex: none; }
.search-back { justify-self: start; }
</style>
