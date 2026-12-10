export type TipoSala = 'sala' | 'laboratorio' | 'auditorio'
export type Condicao = 'ok' | 'atencao'
export type Respostas = Record<string, number | boolean>

export interface Sala {
  id: number
  nome: string
  tipo: TipoSala
  capacidade: number
  equipamentos: string[]
}

export interface Reserva {
  codigo: string
  salaId: number
  responsavel: string
  atividade: string
  data: string
  horario: string
}

export interface Agenda {
  data: string
  horarios: string[]
  salas: Sala[]
  reservas: Reserva[]
}

export interface Vistoria {
  id: string
  salaId: number
  data: string
  responsavel: string
  condicao: Condicao
  observacoes: string
  respostas: Respostas
}

export const nomesTipo: Record<TipoSala, string> = {
  sala: 'Sala de treinamento',
  laboratorio: 'Laboratório',
  auditorio: 'Auditório',
}

export class ErroApi extends Error {
  constructor(readonly status: number, message: string) {
    super(message)
  }
}

async function obter<T>(path: string, options?: RequestInit): Promise<T> {
  const response = await fetch('/api' + path, {
    ...options,
    headers: {
      Accept: 'application/json',
      ...(options?.body ? { 'Content-Type': 'application/json' } : {}),
    },
  })
  if (!response.ok) {
    const body = await response.json().catch(() => null)
    throw new ErroApi(response.status, body?.message || 'O serviço não conseguiu concluir a operação.')
  }
  return response.json() as Promise<T>
}

export function mensagemErro(error: unknown, fallback: string) {
  return error instanceof ErroApi ? error.message : fallback
}

export const api = {
  agenda: (data: string, signal?: AbortSignal) =>
    obter<Agenda>('/agenda?' + new URLSearchParams({ data }), { signal }),
  reserva: (codigo: string, signal?: AbortSignal) =>
    obter<Reserva>('/reservas/' + encodeURIComponent(codigo), { signal }),
  criarReserva: (nova: Omit<Reserva, 'codigo'>) =>
    obter<Reserva>('/reservas', { method: 'POST', body: JSON.stringify(nova) }),
  reagendar: (codigo: string, horario: string) =>
    obter<Reserva>('/reservas/' + encodeURIComponent(codigo), {
      method: 'PATCH',
      body: JSON.stringify({ horario }),
    }),
  salas: (filtros: URLSearchParams = new URLSearchParams(), signal?: AbortSignal) =>
    obter<Sala[]>('/salas?' + filtros, { signal }),
  vistorias: (salaId?: number, signal?: AbortSignal) => {
    const query = salaId ? '?' + new URLSearchParams({ salaId: String(salaId) }) : ''
    return obter<Vistoria[]>('/vistorias' + query, { signal })
  },
  criarVistoria: (nova: Omit<Vistoria, 'id' | 'data'>) =>
    obter<Vistoria>('/vistorias', { method: 'POST', body: JSON.stringify(nova) }),
}
