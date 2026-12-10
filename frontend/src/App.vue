<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref, watch } from 'vue'
import {
  CalendarClock, CalendarDays, CheckCircle2, ChevronRight,
  ClipboardCheck, DoorOpen, Plus, Search, X,
} from '@lucide/vue'
import { api, mensagemErro } from './api'
import type { Agenda, Reserva, Sala } from './api'
import { formatarDia, hojeEmSaoPaulo } from './datas'
import AgendaView from './components/AgendaView.vue'
import RoomsView from './components/RoomsView.vue'
import InspectionsView from './components/InspectionsView.vue'
import ReservationDialog from './components/ReservationDialog.vue'
import ThemeToggle from './components/ThemeToggle.vue'

const areas = [
  { id: 'agenda', label: 'Agenda', icon: CalendarDays },
  { id: 'salas', label: 'Salas', icon: DoorOpen },
  { id: 'vistorias', label: 'Vistorias', icon: ClipboardCheck },
] as const

type Area = typeof areas[number]['id']
type ModalReserva = { reserva?: Reserva; salaId?: number; horario?: string; buscarParaReagendar?: boolean }

function areaAtual(): Area {
  return areas.find(({ id }) => '#' + id === location.hash)?.id ?? 'agenda'
}

const area = ref<Area>(areaAtual())
const nomeArea = computed(() => areas.find(({ id }) => id === area.value)?.label)
const conteudo = ref<HTMLElement>()
const dia = ref(hojeEmSaoPaulo())
const agenda = ref<Agenda>()
const listaSalas = ref<Sala[]>([])
const salas = computed(() => agenda.value?.salas ?? listaSalas.value)
const carregando = ref(true)
const erroAgenda = ref('')
const salaDaAgenda = ref(0)
const salaDasVistorias = ref(0)
const modal = ref<ModalReserva>()
const campoBusca = ref<HTMLInputElement>()
const codigo = ref('')
const buscando = ref(false)
const erroBusca = ref('')
const toast = ref('')
let timerToast: number | undefined
let agendaController: AbortController | undefined
let buscaController: AbortController | undefined

function mudarArea() {
  area.value = areaAtual()
}

function abrirArea(destino: Area) {
  if (area.value !== destino) {
    location.hash = destino
    area.value = destino
  }
}

watch(area, () => {
  window.scrollTo({ top: 0 })
  conteudo.value?.focus({ preventScroll: true })
}, { flush: 'post' })

async function carregarAgenda() {
  agendaController?.abort()
  const controller = new AbortController()
  agendaController = controller
  carregando.value = true
  erroAgenda.value = ''
  try {
    const resultado = await api.agenda(dia.value, controller.signal)
    if (!controller.signal.aborted) agenda.value = resultado
  } catch (error) {
    if (!controller.signal.aborted) {
      erroAgenda.value = mensagemErro(error, 'Não foi possível carregar a agenda.')
    }
  } finally {
    if (!controller.signal.aborted) carregando.value = false
  }
}

watch(dia, carregarAgenda, { immediate: true })
watch(codigo, () => {
  erroBusca.value = ''
  buscaController?.abort()
  buscando.value = false
})

async function buscarReserva() {
  const valor = codigo.value.trim().toUpperCase()
  if (!valor || buscando.value) return
  erroBusca.value = ''
  buscando.value = true
  const controller = new AbortController()
  buscaController = controller
  try {
    const reserva = await api.reserva(valor, controller.signal)
    if (!controller.signal.aborted && !modal.value) modal.value = { reserva }
  } catch (error) {
    if (!controller.signal.aborted) {
      erroBusca.value = mensagemErro(error, 'Não foi possível buscar a reserva. Tente novamente.')
    }
  } finally {
    if (!controller.signal.aborted) buscando.value = false
  }
}

function atalhoBusca(event: KeyboardEvent) {
  const elemento = event.target
  if (event.key === '/' && !modal.value && !document.querySelector('dialog[open]') &&
      !(elemento instanceof HTMLElement && elemento.closest('input, textarea, select, [contenteditable]'))) {
    event.preventDefault()
    campoBusca.value?.focus()
  }
}

function notificar(texto: string) {
  toast.value = texto
  window.clearTimeout(timerToast)
  timerToast = window.setTimeout(() => { toast.value = '' }, 5500)
}

function reservaSalva(reserva: Reserva, reagendada: boolean) {
  modal.value = undefined
  if (!reagendada) {
    notificar('Reserva ' + reserva.codigo + ' registrada para ' + reserva.horario + '.')
    if (reserva.data === dia.value) void carregarAgenda()
    return
  }

  const sala = salas.value.find(item => item.id === reserva.salaId)?.nome ?? 'Sala ' + reserva.salaId
  const data = formatarDia(reserva.data, { dateStyle: 'short' })
  notificar(`Reserva ${reserva.codigo} reagendada para ${sala} em ${data} às ${reserva.horario}.`)

  if (area.value === 'agenda') {
    if (salaDaAgenda.value) salaDaAgenda.value = reserva.salaId
    if (reserva.data !== dia.value) {
      dia.value = reserva.data
      return
    }
  }
  void carregarAgenda()
}

function verAgenda(salaId: number) {
  salaDaAgenda.value = salaId
  abrirArea('agenda')
}

function verVistorias(salaId: number) {
  salaDasVistorias.value = salaId
  abrirArea('vistorias')
}

onMounted(() => {
  window.addEventListener('hashchange', mudarArea)
  window.addEventListener('keydown', atalhoBusca)
  void api.salas().then(resultado => { listaSalas.value = resultado }).catch(() => {})
})

onUnmounted(() => {
  window.removeEventListener('hashchange', mudarArea)
  window.removeEventListener('keydown', atalhoBusca)
  window.clearTimeout(timerToast)
  agendaController?.abort()
  buscaController?.abort()
})
</script>

<template>
  <a class="skip-link" href="#conteudo" @click.prevent="conteudo?.focus()">Ir para o conteúdo</a>
  <aside class="sidebar">
    <a class="brand" href="#agenda">
      <img class="brand-mark" src="/estacao-salas.png" width="40" height="40" alt="" />
      <span>Estação<span class="brand-accent"> Salas</span></span>
    </a>
    <nav class="navigation" aria-label="Navegação principal">
      <span class="nav-caption">Operação</span>
      <a
        v-for="item in areas"
        :key="item.id"
        :href="'#' + item.id"
        class="nav-link"
        :class="{ current: area === item.id }"
        :aria-current="area === item.id ? 'page' : undefined"
      >
        <component :is="item.icon" :size="18" aria-hidden="true" />
        {{ item.label }}
      </a>
    </nav>
  </aside>
  <div class="workspace">
    <header class="topbar">
      <div class="breadcrumb" aria-label="Localização na aplicação">
        <span>Recepção</span><ChevronRight :size="14" aria-hidden="true" /><strong>{{ nomeArea }}</strong>
      </div>
      <div class="topbar-actions">
        <form class="lookup" role="search" aria-label="Buscar reserva por código" @submit.prevent="buscarReserva">
          <label class="visually-hidden" for="busca-codigo">Código da reserva</label>
          <div class="lookup-field">
            <Search :size="17" aria-hidden="true" />
            <input
              id="busca-codigo"
              ref="campoBusca"
              v-model="codigo"
              type="search"
              placeholder="Código da reserva"
              maxlength="24"
              autocomplete="off"
              autocapitalize="characters"
              enterkeyhint="search"
              spellcheck="false"
              :aria-invalid="Boolean(erroBusca)"
              :aria-describedby="erroBusca ? 'erro-busca' : undefined"
              required
            />
            <kbd v-if="!codigo" aria-hidden="true">/</kbd>
            <button v-else type="submit" class="lookup-submit" :disabled="buscando">
              {{ buscando ? 'Buscando…' : 'Buscar' }}
            </button>
          </div>
          <p v-if="erroBusca" id="erro-busca" class="lookup-error" role="alert">{{ erroBusca }}</p>
        </form>
        <ThemeToggle />
      </div>
    </header>

    <main id="conteudo" ref="conteudo" class="content" tabindex="-1">
      <template v-if="area === 'agenda'">
        <div class="page-heading">
          <h1>Agenda de salas</h1>
          <div class="agenda-actions">
            <button
              type="button"
              class="button quiet"
              @click="modal = { buscarParaReagendar: true }"
            >
              <CalendarClock :size="18" aria-hidden="true" /> Reagendar reserva
            </button>
            <button
              type="button"
              class="button primary"
              :disabled="!salas.length"
              @click="modal = { salaId: salaDaAgenda || undefined }"
            >
              <Plus :size="18" aria-hidden="true" /> Nova reserva
            </button>
          </div>
        </div>
        <AgendaView
          v-model:dia="dia"
          v-model:sala-id="salaDaAgenda"
          :agenda="agenda"
          :carregando="carregando"
          :erro="erroAgenda"
          @recarregar="carregarAgenda"
          @criar="(salaId, horario) => modal = { salaId, horario }"
          @abrir="reserva => modal = { reserva }"
        />
      </template>
      <RoomsView v-else-if="area === 'salas'" @agenda="verAgenda" @vistorias="verVistorias" />
      <InspectionsView
        v-else
        v-model:sala-id="salaDasVistorias"
        :salas="salas"
        @salva="notificar"
      />
    </main>
  </div>

  <ReservationDialog
    v-if="modal"
    :dia="dia"
    :salas="salas"
    :agenda="agenda"
    v-bind="modal"
    @fechar="modal = undefined"
    @salva="reservaSalva"
  />

  <div class="announcer" aria-live="polite" aria-atomic="true">
    <div v-if="toast" class="toast">
      <CheckCircle2 :size="20" aria-hidden="true" />
      <span>{{ toast }}</span>
      <button class="icon-button" type="button" aria-label="Dispensar confirmação" @click="toast = ''">
        <X :size="16" aria-hidden="true" />
      </button>
    </div>
  </div>
</template>

<style scoped>
.brand-mark {
  flex: none;
  object-fit: contain;
  background: transparent;
  box-shadow: none;
}

.topbar-actions {
  display: flex;
  flex: 1;
  align-items: center;
  justify-content: flex-end;
  min-width: 0;
  gap: 10px;
}

.lookup-field { min-height: 44px; }

.agenda-actions {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
}

@media (max-width: 530px) {
  .topbar-actions { gap: 8px; }
  .topbar-actions .lookup { flex: 1; min-width: 0; }
  .lookup-field kbd { display: none; }
}
</style>
