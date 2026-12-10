<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref } from 'vue'
import { AlertCircle, ArrowRight, Building2, ClipboardCheck, DoorOpen, Filter, Monitor, UsersRound } from '@lucide/vue'
import { api, mensagemErro, nomesTipo } from '../api'
import type { Sala } from '../api'

const emit = defineEmits<{ agenda: [salaId: number]; vistorias: [salaId: number] }>()
const equipamentos = ['Projetor', 'Quadro', 'Microfone', 'Computadores', 'Videoconferência']
const iconTipo = { sala: DoorOpen, laboratorio: Monitor, auditorio: Building2 }
const capacidade = ref<number | ''>('')
const equipamento = ref('')
const salas = ref<Sala[]>([])
const carregando = ref(true)
const erro = ref('')
let active: AbortController | undefined

async function buscar() {
  active?.abort()
  const pedido = new AbortController()
  active = pedido
  carregando.value = true
  erro.value = ''
  const query = new URLSearchParams()
  if (capacidade.value) query.set('capacidade', String(capacidade.value))
  if (equipamento.value) query.set('equipamento', equipamento.value)

  try {
    salas.value = await api.salas(query, pedido.signal)
  } catch (error) {
    if (!pedido.signal.aborted) erro.value = mensagemErro(error, 'Não foi possível carregar as salas.')
  } finally {
    if (!pedido.signal.aborted) carregando.value = false
  }
}

function limpar() {
  capacidade.value = ''
  equipamento.value = ''
  void buscar()
}

onMounted(buscar)
onBeforeUnmount(() => active?.abort())
</script>

<template>
  <div class="page-heading">
    <div>
      <h1>Salas</h1>
      <p>Encontre a sala com o espaço e os recursos necessários.</p>
    </div>
  </div>
  <form class="panel filters" @submit.prevent="buscar">
    <label class="field">
      <span>Capacidade mínima</span>
      <input v-model.number="capacidade" type="number" min="1" step="1" placeholder="Ex.: 20 lugares" />
    </label>
    <label class="field">
      <span>Equipamento</span>
      <select v-model="equipamento">
        <option value="">Todos os equipamentos</option>
        <option v-for="item in equipamentos" :key="item" :value="item">{{ item }}</option>
      </select>
    </label>
    <div class="filter-actions">
      <button type="submit" class="button primary"><Filter :size="16" aria-hidden="true" /> Filtrar</button>
      <button v-if="capacidade || equipamento" type="button" class="button quiet" @click="limpar">Limpar</button>
    </div>
  </form>

  <div v-if="erro" class="panel state" role="alert">
    <AlertCircle :size="25" aria-hidden="true" />
    <p>{{ erro }}</p>
    <button class="button quiet" type="button" @click="buscar">Tentar novamente</button>
  </div>
  <div v-else-if="carregando" class="panel state" role="status">
    <span class="spinner" aria-hidden="true"></span> Carregando salas…
  </div>
  <p v-else-if="!salas.length" class="panel state">Nenhuma sala atende a esses filtros.</p>
  <div v-else class="room-grid">
    <article v-for="sala in salas" :key="sala.id" class="panel room-card">
      <header>
        <span class="section-icon"><component :is="iconTipo[sala.tipo]" :size="23" aria-hidden="true" /></span>
        <span class="capacity"><UsersRound :size="15" aria-hidden="true" /> {{ sala.capacidade }} lugares</span>
      </header>
      <h2>{{ sala.nome }}</h2>
      <p>{{ nomesTipo[sala.tipo] }}</p>
      <ul class="chips" aria-label="Equipamentos">
        <li v-for="item in sala.equipamentos" :key="item">{{ item }}</li>
      </ul>
      <div class="card-actions">
        <button type="button" class="button quiet" @click="emit('vistorias', sala.id)">
          <ClipboardCheck :size="16" aria-hidden="true" /> Vistorias
        </button>
        <button type="button" class="button soft" @click="emit('agenda', sala.id)">
          Ver agenda <ArrowRight :size="15" aria-hidden="true" />
        </button>
      </div>
    </article>
  </div>
</template>
