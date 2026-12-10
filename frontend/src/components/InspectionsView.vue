<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { AlertCircle, CheckCircle2, ClipboardCheck, Plus, TriangleAlert } from '@lucide/vue'
import { api, mensagemErro } from '../api'
import type { Sala, Vistoria } from '../api'
import { formatarVistoria } from '../datas'
import InspectionDialog from './InspectionDialog.vue'

const props = defineProps<{ salas: Sala[] }>()
const salaId = defineModel<number>('salaId', { required: true })
const emit = defineEmits<{ salva: [mensagem: string] }>()
const vistorias = ref<Vistoria[]>([])
const carregando = ref(true)
const erro = ref('')
const modal = ref(false)
const versao = ref(0)

const rotulos: Record<string, string> = {
  computadoresFuncionando: 'Computadores funcionando',
  internetFuncionando: 'Internet funcionando',
  microfoneFuncionando: 'Microfone funcionando',
  projetorFuncionando: 'Projetor funcionando',
  quadroEmCondicoes: 'Quadro em condições',
  climatizacaoFuncionando: 'Climatização funcionando',
}
const salasPorId = computed(() => new Map(props.salas.map(sala => [sala.id, sala.nome])))

watch([salaId, versao], async ([id], _, onCleanup) => {
  const pedido = new AbortController()
  onCleanup(() => pedido.abort())
  carregando.value = true
  erro.value = ''
  try {
    vistorias.value = await api.vistorias(id || undefined, pedido.signal)
  } catch (error) {
    if (!pedido.signal.aborted) erro.value = mensagemErro(error, 'Não foi possível carregar as vistorias.')
  } finally {
    if (!pedido.signal.aborted) carregando.value = false
  }
}, { immediate: true })

function salva() {
  modal.value = false
  versao.value++
  emit('salva', 'Vistoria registrada.')
}
</script>

<template>
  <div class="page-heading">
    <div>
      <h1>Vistorias</h1>
      <p>Registre as condições das salas e acompanhe o histórico.</p>
    </div>
    <button class="button primary" type="button" :disabled="!salas.length" @click="modal = true">
      <Plus :size="18" aria-hidden="true" /> Nova vistoria
    </button>
  </div>
  <section class="panel inspection-panel" aria-labelledby="historico-title">
    <header class="inspection-toolbar">
      <div class="day-heading">
        <span class="section-icon"><ClipboardCheck :size="20" aria-hidden="true" /></span>
        <h2 id="historico-title">Histórico de vistorias</h2>
      </div>
      <label v-if="salas.length">
        <span class="visually-hidden">Filtrar vistorias por sala</span>
        <select v-model.number="salaId">
          <option :value="0">Todas as salas</option>
          <option v-for="sala in salas" :key="sala.id" :value="sala.id">{{ sala.nome }}</option>
        </select>
      </label>
    </header>
    <div v-if="erro" class="state" role="alert">
      <AlertCircle :size="25" aria-hidden="true" />
      <p>{{ erro }}</p>
      <button class="button quiet" type="button" @click="versao++">Tentar novamente</button>
    </div>
    <div v-else-if="carregando" class="state" role="status">
      <span class="spinner" aria-hidden="true"></span> Carregando vistorias…
    </div>
    <div v-else-if="vistorias.length === 0" class="state">
      <ClipboardCheck :size="28" aria-hidden="true" />
      <p>Nenhuma vistoria registrada para este filtro.</p>
    </div>
    <article v-for="vistoria in vistorias" v-else :key="vistoria.id" class="inspection">
      <header>
        <div>
          <h3>{{ salasPorId.get(vistoria.salaId) ?? 'Sala ' + vistoria.salaId }}</h3>
          <p>{{ vistoria.responsavel }} · {{ formatarVistoria(vistoria.data) }}</p>
        </div>
        <span class="badge" :class="vistoria.condicao">
          <CheckCircle2 v-if="vistoria.condicao === 'ok'" :size="15" aria-hidden="true" />
          <TriangleAlert v-else :size="15" aria-hidden="true" />
          {{ vistoria.condicao === 'ok' ? 'Em ordem' : 'Requer atenção' }}
        </span>
      </header>
      <dl class="inspection-answers">
        <template v-for="(valor, chave) in vistoria.respostas" :key="chave">
          <div>
            <dt>{{ rotulos[chave] ?? chave }}</dt>
            <dd>{{ typeof valor === 'boolean' ? (valor ? 'Sim' : 'Não') : valor }}</dd>
          </div>
        </template>
      </dl>
      <p v-if="vistoria.observacoes" class="inspection-note">{{ vistoria.observacoes }}</p>
    </article>
  </section>

  <InspectionDialog
    v-if="modal"
    :sala-id="salaId"
    :salas="salas"
    @fechar="modal = false"
    @salva="salva"
  />
</template>
