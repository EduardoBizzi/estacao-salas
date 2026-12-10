<script setup lang="ts">
import { computed } from 'vue'
import {
  AlertCircle, CalendarDays, ChevronLeft, ChevronRight, Clock3,
  DoorOpen, Plus, UsersRound,
} from '@lucide/vue'
import type { Agenda, Reserva } from '../api'
import { formatarDia, hojeEmSaoPaulo, inicioDaSemana, somarDias } from '../datas'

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

const hoje = hojeEmSaoPaulo()
const formatoCompleto = { weekday: 'long', day: 'numeric', month: 'long' } as const
const agendaDoDia = computed(() => props.agenda?.data === dia.value ? props.agenda : undefined)
const salas = computed(() => agendaDoDia.value?.salas ?? [])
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

const semana = computed(() =>
  Array.from({ length: 7 }, (_, index) => {
    const data = somarDias(inicioDaSemana(dia.value), index)
    return {
      data,
      dia: Number(data.slice(-2)),
      semana: formatarDia(data, { weekday: 'short' }).replace('.', ''),
    }
  }),
)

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
        <div>
          <h2 id="titulo-dia">{{ formatarDia(dia, formatoCompleto) }}</h2>
          <p>{{ formatarDia(dia, { month: 'long', year: 'numeric' }) }}</p>
        </div>
      </div>
      <div class="date-actions">
        <button class="button quiet" type="button" @click="dia = hoje">Hoje</button>
        <div class="segmented">
          <button class="icon-button" type="button" aria-label="Semana anterior" @click="dia = somarDias(dia, -7)">
            <ChevronLeft :size="18" aria-hidden="true" />
          </button>
          <button class="icon-button" type="button" aria-label="Próxima semana" @click="dia = somarDias(dia, 7)">
            <ChevronRight :size="18" aria-hidden="true" />
          </button>
        </div>
      </div>
    </div>

    <div class="week" aria-label="Dias da semana">
      <button
        v-for="item in semana"
        :key="item.data"
        type="button"
        :class="{ selected: item.data === dia, today: item.data === hoje }"
        :aria-label="formatarDia(item.data, formatoCompleto)"
        :aria-pressed="item.data === dia"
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
    <div v-else class="schedule-scroll" role="region" aria-label="Horários da agenda" tabindex="0" :aria-busy="carregando">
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
              <template v-if="reservaDoHorario(sala.id, horario)">
                <button
                  type="button"
                  class="slot booked"
                  :title="'Abrir reserva ' + reservaDoHorario(sala.id, horario)!.codigo"
                  @click="emit('abrir', reservaDoHorario(sala.id, horario)!)"
                >
                  <strong>{{ reservaDoHorario(sala.id, horario)!.atividade }}</strong>
                  <span>{{ reservaDoHorario(sala.id, horario)!.responsavel }}</span>
                </button>
              </template>
              <button
                v-else
                type="button"
                class="slot available"
                :aria-label="'Reservar ' + sala.nome + ' às ' + horario"
                @click="emit('criar', sala.id, horario)"
              >
                <Plus :size="15" aria-hidden="true" /> Livre
              </button>
            </td>
          </tr>
        </tbody>
      </table>
    </div>
  </section>
</template>
