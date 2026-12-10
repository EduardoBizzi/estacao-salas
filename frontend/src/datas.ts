const timeZone = 'America/Sao_Paulo'

export function hojeEmSaoPaulo() {
  return new Intl.DateTimeFormat('sv-SE', {
    timeZone,
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
  }).format(new Date())
}

// A agenda representa dias civis, sem conversão para o fuso do navegador.
function diaUtc(data: string) {
  return new Date(data + 'T00:00:00Z')
}

export function somarDias(data: string, quantidade: number) {
  const dia = diaUtc(data)
  dia.setUTCDate(dia.getUTCDate() + quantidade)
  return dia.toISOString().slice(0, 10)
}

export function inicioDaSemana(data: string) {
  return somarDias(data, -((diaUtc(data).getUTCDay() + 6) % 7))
}

export function formatarDia(data: string, options: Intl.DateTimeFormatOptions) {
  return new Intl.DateTimeFormat('pt-BR', { ...options, timeZone: 'UTC' }).format(diaUtc(data))
}

export function formatarSemana(inicio: string) {
  return new Intl.DateTimeFormat('pt-BR', {
    day: 'numeric',
    month: 'short',
    year: 'numeric',
    timeZone: 'UTC',
  }).formatRange(diaUtc(inicio), diaUtc(somarDias(inicio, 6)))
}

export function formatarVistoria(data: string) {
  return new Intl.DateTimeFormat('pt-BR', { dateStyle: 'short', timeStyle: 'short', timeZone }).format(new Date(data))
}
