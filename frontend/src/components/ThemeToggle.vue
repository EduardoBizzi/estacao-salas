<script setup lang="ts">
import { onMounted, onUnmounted, ref } from 'vue'
import { Moon, Sun } from '@lucide/vue'

type Tema = 'claro' | 'escuro'

const chaveTema = 'estacao-salas:tema'
const temaDoSistema = window.matchMedia('(prefers-color-scheme: dark)')
const corDoNavegador = document.querySelector<HTMLMetaElement>('meta[name="theme-color"]')
let preferencia = lerPreferencia()
const escuro = ref(preferencia ? preferencia === 'escuro' : temaDoSistema.matches)

function lerPreferencia(): Tema | undefined {
  try {
    const salvo = localStorage.getItem(chaveTema)
    if (salvo === 'claro' || salvo === 'escuro') return salvo
  } catch {
    // O tema continua disponível durante a sessão.
  }
}

function aplicarTema(usarEscuro: boolean) {
  escuro.value = usarEscuro
  document.documentElement.dataset.tema = usarEscuro ? 'escuro' : 'claro'
  if (corDoNavegador) corDoNavegador.content = usarEscuro ? '#101913' : '#f5f6f3'
}

function alternarTema() {
  aplicarTema(!escuro.value)
  preferencia = escuro.value ? 'escuro' : 'claro'
  try {
    localStorage.setItem(chaveTema, preferencia)
  } catch {
    // A escolha já foi aplicada mesmo sem acesso ao armazenamento.
  }
}

function acompanharSistema(evento: MediaQueryListEvent) {
  if (!preferencia) aplicarTema(evento.matches)
}

onMounted(() => {
  aplicarTema(escuro.value)
  temaDoSistema.addEventListener('change', acompanharSistema)
})

onUnmounted(() => temaDoSistema.removeEventListener('change', acompanharSistema))
</script>

<template>
  <button
    type="button"
    class="button quiet theme-toggle"
    aria-label="Modo escuro"
    :aria-pressed="escuro"
    :title="escuro ? 'Ativar modo claro' : 'Ativar modo escuro'"
    @click="alternarTema"
  >
    <Sun v-if="escuro" :size="17" aria-hidden="true" />
    <Moon v-else :size="17" aria-hidden="true" />
    <span>Modo escuro</span>
  </button>
</template>

<style scoped>
.button.quiet.theme-toggle {
  flex: 0 0 auto;
  min-width: 44px;
  min-height: 44px;
  color: var(--green-ink);
  border-color: var(--line-control);
}

.button.quiet.theme-toggle[aria-pressed="true"] {
  background: var(--mint);
}

@media (max-width: 600px) {
  .button.quiet.theme-toggle { padding: 0; }
  .theme-toggle span { display: none; }
}
</style>
