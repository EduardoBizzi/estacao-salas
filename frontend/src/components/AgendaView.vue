<script setup lang="ts">
import { computed, nextTick, onMounted, onUnmounted, ref } from 'vue'
import {
  AlertCircle, CalendarDays, ChevronLeft, ChevronRight, Clock3,
  DoorOpen, UsersRound,
} from '@lucide/vue'
import type { Agenda, Reserva } from '../api'
import { formatarDia, formatarSemana, hojeEmSaoPaulo, inicioDaSemana, somarDias } from '../datas'
import AgendaSlot from './AgendaSlot.vue'

const props = defineProps<{
  agenda?: Agenda
  carregando: boolean
  erro: string
}>()

const dia = defineModel<string>('dia', { required: true })
const salaId = defineModel<number>('salaId', { required: true })
const emit = defineEmits<{
  recarregar: []
  criar: [salaId: number, horario: string]
  abrir: [reserva: Reserva]
}>()

const hoje = ref(hojeEmSaoPaulo())
const faixaDias = ref<HTMLDivElement>()
let timerHoje: number
const formatoCompleto = { weekday: 'long', day: 'numeric', month: 'long' } as const
const agendaDoDia = computed(() => props.agenda?.data === dia.value ? props.agenda : undefined)
const salas = computed(() => props.agenda?.salas ?? [])
const horarios = computed(() => agendaDoDia.value?.horarios ?? [])
const reservas = computed(() => agendaDoDia.value?.reservas ?? [])
const salasVisiveis = computed(() => salaId.value === 0 ? salas.value : salas.value.filter(sala => sala.id === salaId.value))
const reservasPorHorario = computed(() =>
  new Map(reservas.value.map(reserva => [reserva.salaId + ':' + reserva.horario, reserva])),
)

const indicadores = computed(() => [
  { nome: 'Reservas no dia', valor: reservas.value.length, icon: CalendarDays, cor: 'jade' },
  { nome: 'Horários livres', valor: salas.value.length * horarios.value.length - reservas.value.length, icon: Clock3, cor: 'blue' },
  {
    nome: 'Salas com vagas',
    valor: salas.value.filter(sala => horarios.value.some(horario => !reservasPorHorario.value.has(sala.id + ':' + horario))).length,
    icon: DoorOpen,
    cor: 'sand',
  },
])

const primeiroDiaDaSemana = computed(() => inicioDaSemana(dia.value))
const periodoDaSemana = computed(() => formatarSemana(primeiroDiaDaSemana.value))
const semana = computed(() =>
  Array.from({ length: 7 }, (_, index) => {
    const data = somarDias(primeiroDiaDaSemana.value, index)
    return {
      data,
      dia: Number(data.slice(-2)),
      semana: formatarDia(data, { weekday: 'short' }).replace('.', ''),
    }
  }),
)

function atualizarHoje() {
  hoje.value = hojeEmSaoPaulo()
}

async function voltarParaHoje() {
  atualizarHoje()
  dia.value = hoje.value
  await nextTick()
  faixaDias.value?.querySelector<HTMLButtonElement>('[aria-current="date"]')?.focus({ preventScroll: true })
}

onMounted(() => {
  timerHoje = window.setInterval(atualizarHoje, 60_000)
})

onUnmounted(() => window.clearInterval(timerHoje))

function reservaDoHorario(id: number, horario: string) {
  return reservasPorHorario.value.get(id + ':' + horario)
}
</script>

<template>
  <div class="stats" aria-label="Resumo do dia">
    <article v-for="item in indicadores" :key="item.nome" class="stat">
      <span class="stat-icon" :class="item.cor"><component :is="item.icon" :size="20" aria-hidden="true" /></span>
      <div>
        <p>{{ item.nome }}</p>
        <strong>{{ agendaDoDia ? item.valor : '—' }}</strong>
      </div>
    </article>
  </div>

  <section class="panel agenda-panel" aria-labelledby="titulo-dia">
    <div class="agenda-toolbar">
      <div class="day-heading">
        <span class="section-icon"><CalendarDays :size="19" aria-hidden="true" /></span>
        <h2 id="titulo-dia">{{ formatarDia(dia, formatoCompleto) }}</h2>
      </div>
      <div class="calendar-actions">
        <div class="week-navigation" role="group" aria-label="Navegação semanal">
          <button
            class="icon-button"
            type="button"
            aria-label="Semana anterior"
            title="Semana anterior"
            @click="dia = somarDias(dia, -7)"
          >
            <ChevronLeft :size="18" aria-hidden="true" />
          </button>
          <p class="week-range" aria-live="polite" aria-atomic="true">{{ periodoDaSemana }}</p>
          <button
            class="icon-button"
            type="button"
            aria-label="Próxima semana"
            title="Próxima semana"
            @click="dia = somarDias(dia, 7)"
          >
            <ChevronRight :size="18" aria-hidden="true" />
          </button>
        </div>
        <button v-if="dia !== hoje" class="button quiet return-today" type="button" @click="voltarParaHoje">
          Voltar para hoje
        </button>
      </div>
    </div>

    <div ref="faixaDias" class="week" role="group" aria-label="Dias da semana">
      <button
        v-for="item in semana"
        :key="item.data"
        type="button"
        :class="{ selected: item.data === dia, today: item.data === hoje }"
        :aria-label="formatarDia(item.data, formatoCompleto)"
        :aria-pressed="item.data === dia"
        :aria-current="item.data === hoje ? 'date' : undefined"
        @click="dia = item.data"
      >
        <span>{{ item.semana }}</span>
        <strong>{{ item.dia }}</strong>
      </button>
    </div>

    <div class="schedule-controls">
      <div class="legend">
        <span><i class="legend-dot open"></i> Livre</span>
        <span><i class="legend-dot occupied"></i> Reservado</span>
      </div>
      <label v-if="salas.length" class="filter-room">
        <span class="visually-hidden">Filtrar agenda por sala</span>
        <select v-model.number="salaId">
          <option :value="0">Todas as salas</option>
          <option v-for="sala in salas" :key="sala.id" :value="sala.id">{{ sala.nome }}</option>
        </select>
      </label>
    </div>

    <div v-if="erro" class="state">
      <AlertCircle :size="25" aria-hidden="true" />
      <p role="alert">{{ erro }}</p>
      <button class="button quiet" type="button" @click="emit('recarregar')">Tentar novamente</button>
    </div>
    <div v-else-if="carregando && !agendaDoDia" class="state" role="status">
      <span class="spinner" aria-hidden="true"></span> Carregando horários…
    </div>
    <p v-else-if="salasVisiveis.length === 0" class="state">Nenhuma sala para o filtro selecionado.</p>
    <template v-else>
      <div class="schedule-scroll" role="region" aria-label="Horários da agenda" tabindex="0" :aria-busy="carregando">
        <table class="schedule">
          <caption class="visually-hidden">Horários para {{ formatarDia(dia, formatoCompleto) }}</caption>
          <thead>
            <tr>
              <th scope="col" class="time-heading">Horário</th>
              <th v-for="sala in salasVisiveis" :key="sala.id" scope="col">
                <span class="schedule-room">{{ sala.nome }}</span>
                <span class="capacity"><UsersRound :size="13" aria-hidden="true" /> {{ sala.capacidade }} lugares</span>
              </th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="horario in horarios" :key="horario">
              <th scope="row">{{ horario }}</th>
              <td v-for="sala in salasVisiveis" :key="sala.id">
                <AgendaSlot
                  :sala="sala"
                  :horario="horario"
                  :reserva="reservaDoHorario(sala.id, horario)"
                  @criar="(id, hora) => emit('criar', id, hora)"
                  @abrir="emit('abrir', $event)"
                />
              </td>
            </tr>
          </tbody>
        </table>
      </div>
      <div class="schedule-cards" :aria-busy="carregando">
        <section v-for="sala in salasVisiveis" :key="sala.id" class="schedule-card" :aria-labelledby="'agenda-sala-' + sala.id">
          <header>
            <h3 :id="'agenda-sala-' + sala.id">{{ sala.nome }}</h3>
            <span class="capacity"><UsersRound :size="14" aria-hidden="true" /> {{ sala.capacidade }} lugares</span>
          </header>
          <ul class="schedule-slots" role="list">
            <li v-for="horario in horarios" :key="horario">
              <AgendaSlot
                :sala="sala"
                :horario="horario"
                :reserva="reservaDoHorario(sala.id, horario)"
                compacto
                @criar="(id, hora) => emit('criar', id, hora)"
                @abrir="emit('abrir', $event)"
              />
            </li>
          </ul>
        </section>
      </div>
    </template>
  </section>
</template>

<style scoped>
.schedule-cards { display: none; }

@media (max-width: 720px) {
  .schedule-scroll { display: none; }
  .schedule-cards { display: grid; }
  .schedule-card { padding: 12px; border-top: 1px solid var(--line); }
  .schedule-card header { display: flex; flex-wrap: wrap; align-items: baseline; justify-content: space-between; gap: 2px 10px; margin-bottom: 8px; }
  .schedule-card h3 { font-size: 14px; line-height: 1.4; }
  .schedule-slots { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 6px; margin: 0; padding: 0; list-style: none; }
  .schedule-slots .slot { height: 100%; min-height: 50px; flex-direction: column; align-items: flex-start; justify-content: center; gap: 2px; padding: 6px 8px; }
  .schedule-slots .slot :deep(time) { font-size: 12px; font-weight: 740; font-variant-numeric: tabular-nums; }
  .schedule-slots .slot.booked :deep(strong) {
    display: -webkit-box;
    -webkit-box-orient: vertical;
    -webkit-line-clamp: 2;
    overflow-wrap: anywhere;
    white-space: normal;
  }
}

@media (max-width: 530px) {
  .stat-icon { display: none; }
  .filter-room select { max-width: 168px; }
}

@media (max-width: 350px) {
  .schedule-slots { grid-template-columns: repeat(2, minmax(0, 1fr)); }
}
</style>
