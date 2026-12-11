// Aplica a preferência antes de montar a interface.
(() => {
  let tema
  try {
    tema = localStorage.getItem('estacao-salas:tema')
  } catch {
    // A aparência do sistema serve de padrão quando o armazenamento está bloqueado.
  }

  if (tema !== 'claro' && tema !== 'escuro') {
    tema = matchMedia('(prefers-color-scheme: dark)').matches ? 'escuro' : 'claro'
  }

  document.documentElement.dataset.tema = tema
  document.querySelector('meta[name="theme-color"]')
    ?.setAttribute('content', tema === 'escuro' ? '#10131a' : '#e9eef5')
})()
