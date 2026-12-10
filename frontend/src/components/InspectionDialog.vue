<script setup lang="ts">
import { computed, ref } from 'vue'
import { AlertCircle } from '@lucide/vue'
import { api, mensagemErro } from '../api'
import type { Condicao, Respostas, Sala } from '../api'
import ModalPanel from './ModalPanel.vue'

const props = defineProps<{ salas: Sala[]; salaId: number }>()
const emit = defineEmits<{ fechar: []; salva: [] }>()
const salaId = ref(props.salaId || props.salas[0]?.id)
const sala = computed(() => props.salas.find(item => item.id === salaId.value))
const responsavel = ref('')
const condicao = ref<Condicao>('ok')
const observacoes = ref('')
const computadores = ref<number | ''>('')
const internet = ref(true)
const microfone = ref(true)
const projetor = ref(true)
const quadro = ref(true)
const climatizacao = ref(true)
const salvando = ref(false)
const erro = ref('')

function obterRespostas(): Respostas | undefined {
  if (sala.value?.tipo === 'laboratorio') {
    return computadores.value === '' ? undefined : {
      computadoresFuncionando: computadores.value,
      internetFuncionando: internet.value,
    }
  }
  if (sala.value?.tipo === 'auditorio') {
    return { microfoneFuncionando: microfone.value, projetorFuncionando: projetor.value }
  }
  return { quadroEmCondicoes: quadro.value, climatizacaoFuncionando: climatizacao.value }
}

async function salvar() {
  if (!salaId.value || salvando.value) return
  const respostas = obterRespostas()
  if (!responsavel.value.trim() || !respostas) {
    erro.value = 'Preencha o responsável e os campos da vistoria.'
    return
  }
  erro.value = ''
  salvando.value = true
  try {
    await api.criarVistoria({
      salaId: salaId.value,
      responsavel: responsavel.value.trim(),
      condicao: condicao.value,
      observacoes: observacoes.value.trim(),
      respostas,
    })
    emit('salva')
  } catch (error) {
    erro.value = mensagemErro(error, 'Não foi possível salvar a vistoria.')
  } finally {
    salvando.value = false
  }
}
</script>

<template>
  <ModalPanel v-slot="{ fechar }" titulo="Nova vistoria" :salvando="salvando" @fechar="emit('fechar')">
    <form class="dialog-form" @submit.prevent="salvar">
      <fieldset :disabled="salvando" class="inspection-form-fields">
        <label class="field">
          <span>Sala</span>
          <select v-model.number="salaId" required autofocus>
            <option v-for="item in salas" :key="item.id" :value="item.id">{{ item.nome }}</option>
          </select>
        </label>
        <div class="form-pair">
          <label class="field">
            <span>Responsável</span>
            <input v-model="responsavel" maxlength="100" required />
          </label>
          <label class="field">
            <span>Condição da sala</span>
            <select v-model="condicao">
              <option value="ok">Em ordem</option>
              <option value="atencao">Requer atenção</option>
            </select>
          </label>
        </div>
        <fieldset class="checklist">
          <legend>Itens da vistoria</legend>
          <template v-if="sala?.tipo === 'laboratorio'">
            <label class="field">
              <span>Computadores funcionando</span>
              <input v-model.number="computadores" type="number" min="0" step="1" required />
            </label>
            <label class="check"><input v-model="internet" type="checkbox" /> Internet funcionando</label>
          </template>
          <template v-else-if="sala?.tipo === 'auditorio'">
            <label class="check"><input v-model="microfone" type="checkbox" /> Microfone funcionando</label>
            <label class="check"><input v-model="projetor" type="checkbox" /> Projetor funcionando</label>
          </template>
          <template v-else>
            <label class="check"><input v-model="quadro" type="checkbox" /> Quadro em condições</label>
            <label class="check"><input v-model="climatizacao" type="checkbox" /> Climatização funcionando</label>
          </template>
        </fieldset>
        <label class="field">
          <span>Observações <small>Opcional</small></span>
          <textarea v-model="observacoes" rows="2" maxlength="500"></textarea>
        </label>
      </fieldset>
      <p v-if="erro" class="form-error" role="alert"><AlertCircle :size="17" aria-hidden="true" /> {{ erro }}</p>
      <div class="dialog-actions">
        <button type="button" class="button quiet" :disabled="salvando" @click="fechar">Cancelar</button>
        <button type="submit" class="button primary" :disabled="salvando">
          {{ salvando ? 'Salvando…' : 'Registrar vistoria' }}
        </button>
      </div>
    </form>
  </ModalPanel>
</template>
