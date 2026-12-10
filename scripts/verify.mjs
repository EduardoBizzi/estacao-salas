import assert from 'node:assert/strict'
import { randomInt, randomUUID } from 'node:crypto'

const baseUrl = process.argv[2] ?? process.env.SMOKE_BASE_URL ?? 'http://127.0.0.1:18120'
const testId = randomUUID().slice(0, 8)
const timePattern = /^(?:[01]\d|2[0-3]):[0-5]\d$/

async function request(path, { method = 'GET', body } = {}) {
  const response = await fetch(new URL(path, baseUrl), {
    method,
    headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
    signal: AbortSignal.timeout(10_000),
  })
  const content = await response.text()
  const data = response.headers.get('content-type')?.includes('json') ? JSON.parse(content) : content
  return { status: response.status, ok: response.ok, data, headers: response.headers }
}

function succeeded(response, operation) {
  assert.ok(response.ok, `${operation} retornou HTTP ${response.status}: ${JSON.stringify(response.data)}`)
  return response.data
}

function futureDate() {
  const nextDate = new Date(Date.now() + randomInt(2, 90) * 86_400_000)
  const formatter = new Intl.DateTimeFormat('en-CA', {
    timeZone: 'America/Sao_Paulo',
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
  })
  return formatter.format(nextDate)
}

async function verify() {
  console.log(`Verificando ${baseUrl}. Este teste grava dados de demonstração.`)
  succeeded(await request('/health'), 'A verificação de saúde')
  console.log('✓ Aplicação disponível')

  const date = futureDate()
  const agendaPath = `/api/agenda?data=${date}`
  const agenda = succeeded(await request(agendaPath), 'A agenda')
  assert.equal(agenda.data, date)
  assert.ok(Array.isArray(agenda.horarios) && agenda.horarios.length >= 3)
  assert.ok(agenda.horarios.every(horario => timePattern.test(horario)))
  assert.ok(Array.isArray(agenda.salas) && agenda.salas.length > 0)
  assert.ok(Array.isArray(agenda.reservas))
  const room = agenda.salas.find(sala => sala.tipo === 'laboratorio')
  assert.ok(room, 'A agenda deve incluir o laboratório de demonstração')
  assert.ok(Number.isInteger(room.id) && room.id > 0)
  assert.ok(Number.isInteger(room.capacidade) && room.capacidade > 0)
  assert.ok(room.equipamentos.includes('Computadores'))
  const demo = succeeded(await request('/api/reservas/RES-104'), 'A reserva de demonstração')
  assert.equal(demo.codigo, 'RES-104')
  assert.match(demo.horario, timePattern)
  const search = async termo => succeeded(
    await request('/api/reservas?' + new URLSearchParams({ termo })), 'A busca de reservas',
  )
  assert.deepEqual((await search('  res-104  ')).reservas, [demo])
  assert.ok((await search('104')).reservas.some(item => item.codigo === demo.codigo))
  assert.deepEqual(
    (await search('cAMila')).reservas.map(item => item.codigo).sort(),
    ['RES-104', 'RES-111'],
  )
  assert.ok((await search('livia')).reservas.some(item => item.codigo === 'RES-103'))
  assert.deepEqual((await search('formacao de liderancas')).reservas, [demo])
  assert.deepEqual(await search('%%'), { reservas: [], temMais: false })
  assert.equal((await request('/api/reservas?termo=+++')).status, 400)
  console.log('✓ Agenda e busca por código, responsável e atividade')

  const taken = new Set(agenda.reservas.filter(item => item.salaId === room.id).map(item => item.horario))
  const [first, second, third] = agenda.horarios.filter(horario => !taken.has(horario))
  assert.ok(third, `O laboratório deve ter três horários livres em ${date}`)
  const create = horario => request('/api/reservas', {
    method: 'POST',
    body: {
      salaId: room.id,
      responsavel: `Teste ${testId}`,
      atividade: 'Verificação automatizada',
      data: date,
      horario,
    },
  })
  const attempts = await Promise.all([create(first), create(first)])
  const conflicts = attempts.filter(result => result.status === 409)
  const successful = attempts.filter(result => result.ok)
  assert.equal(successful.length, 1, 'Uma reserva deve ser criada para o horário compartilhado')
  assert.equal(conflicts.length, 1, 'A outra tentativa simultânea deve retornar HTTP 409')
  assert.ok(conflicts[0].data.message, 'O conflito deve explicar o motivo')
  const booked = successful[0].data
  assert.equal(booked.horario, first)
  const original = succeeded(await create(second), 'A segunda reserva')
  assert.match(original.codigo, /^RES-/)
  console.log('✓ PostgreSQL impede duas reservas simultâneas')

  const reservationPath = `/api/reservas/${original.codigo}`
  const reschedule = destino => request(reservationPath, { method: 'PATCH', body: destino })
  const rejected = await reschedule({ horario: first })
  assert.equal(rejected.status, 409, 'O horário ocupado deve impedir o reagendamento')
  assert.ok(rejected.data.message)
  const unchanged = succeeded(await request(reservationPath), 'A consulta após conflito')
  assert.equal(unchanged.horario, second)

  const moved = succeeded(await reschedule({ horario: third }), 'O reagendamento')
  assert.equal(moved.horario, third)
  for (const field of ['codigo', 'salaId', 'responsavel', 'atividade', 'data']) {
    assert.equal(moved[field], original[field], `O reagendamento deve preservar ${field}`)
  }
  const downloaded = succeeded(await request(reservationPath), 'A consulta após reagendar')
  assert.equal(downloaded.horario, third)
  const updatedAgenda = succeeded(await request(agendaPath), 'A agenda atualizada')
  const updatedRoom = updatedAgenda.reservas.filter(item => item.salaId === room.id)
  assert.ok(updatedRoom.some(item => item.codigo === booked.codigo && item.horario === first))
  assert.ok(updatedRoom.some(item => item.codigo === original.codigo && item.horario === third))
  assert.ok(!updatedRoom.some(item => item.horario === second), 'O horário anterior deve ficar livre')
  console.log('✓ Reagendamento de horário mantém compatibilidade e libera a vaga anterior')

  const nextDay = new Date(`${date}T00:00:00Z`)
  nextDay.setUTCDate(nextDay.getUTCDate() + 1)
  const targetDate = nextDay.toISOString().slice(0, 10)
  const targetRoom = agenda.salas.find(item => item.id !== room.id)
  assert.ok(targetRoom, 'O reagendamento deve ter outra sala disponível')
  const targetAgendaPath = `/api/agenda?data=${targetDate}`
  const targetAgenda = succeeded(await request(targetAgendaPath), 'A agenda de destino')
  const takenTarget = new Set(targetAgenda.reservas.filter(item => item.salaId === targetRoom.id).map(item => item.horario))
  const [blockedTime, targetTime] = targetAgenda.horarios.filter(h => h !== third && !takenTarget.has(h))
  assert.ok(targetTime, 'Selecione dois horários livres no destino de teste')
  succeeded(await request('/api/reservas', {
    method: 'POST',
    body: {
      salaId: targetRoom.id, data: targetDate, horario: blockedTime,
      responsavel: `Teste ${testId}`, atividade: 'Ocupação do destino de teste',
    },
  }), 'A reserva no horário de destino')
  const destination = { salaId: targetRoom.id, data: targetDate, horario: targetTime }
  const rejectedMove = await reschedule({ ...destination, horario: blockedTime })
  assert.equal(rejectedMove.status, 409, 'Um destino ocupado deve rejeitar a troca de sala, data e horário')
  assert.equal((await reschedule({ ...destination, data: '2026-02-30' })).status, 400)
  const missingRoomId = Math.max(...agenda.salas.map(item => item.id)) + 1
  assert.equal((await reschedule({ ...destination, salaId: missingRoomId })).status, 404)
  assert.deepEqual(succeeded(await request(reservationPath), 'A reserva após rejeitar o destino'), moved)
  const expected = { ...moved, ...destination }
  assert.deepEqual(succeeded(await reschedule(destination), 'O reagendamento completo'), expected)
  assert.deepEqual(succeeded(await request(reservationPath), 'A reserva no destino'), expected)
  const sourceSlots = succeeded(await request(agendaPath), 'A agenda de origem após a troca').reservas
  const destinationSlots = succeeded(await request(targetAgendaPath), 'A agenda de destino após a troca').reservas
  assert.ok(!sourceSlots.some(item => item.salaId === room.id && item.horario === third))
  assert.deepEqual(destinationSlots.find(item => item.codigo === original.codigo), expected)
  console.log('✓ Troca de sala, data e horário em uma operação, com conflito sem alteração parcial')

  const filters = new URLSearchParams({
    capacidade: String(room.capacidade),
    equipamento: 'Computadores',
  })
  const filtered = await request(`/api/salas?${filters}`)
  const rooms = succeeded(filtered, 'A busca de salas')
  assert.ok(rooms.some(item => item.id === room.id))
  assert.ok(rooms.every(item => item.capacidade >= room.capacidade && item.equipamentos.includes('Computadores')))
  const repeated = await request(`/api/salas?${filters}`)
  assert.deepEqual(succeeded(repeated, 'A busca repetida'), rooms)
  const cache = repeated.headers.get('X-Salas-Cache')
  if (cache !== null) {
    assert.equal(cache.toUpperCase(), 'HIT', 'A busca repetida deve usar o Redis')
  }
  console.log(cache === null ? '✓ Busca de salas com filtros' : '✓ Busca de salas com filtros e Redis')

  const registrarVistoria = async (condicao, respostas) => succeeded(await request('/api/vistorias', {
    method: 'POST',
    body: {
      salaId: room.id,
      responsavel: `Teste ${testId}`,
      condicao,
      observacoes: 'Verificação automatizada em ambiente de teste',
      respostas,
    },
  }), 'O registro da vistoria')
  const anterior = await registrarVistoria('atencao', { computadoresFuncionando: 1, internetFuncionando: false })
  const answers = { computadoresFuncionando: 1, internetFuncionando: true }
  const inspection = await registrarVistoria('ok', answers)
  assert.ok(inspection.id)
  const history = succeeded(await request(`/api/vistorias?salaId=${room.id}`), 'O histórico de vistorias')
  assert.ok(history.every(item => item.salaId === room.id))
  const persisted = history.find(item => item.id === inspection.id)
  assert.ok(persisted, 'A vistoria criada deve aparecer no histórico')
  assert.equal(persisted.condicao, 'ok')
  assert.equal(persisted.responsavel, `Teste ${testId}`)
  assert.deepEqual(persisted.respostas, answers)
  assert.equal(history.find(item => item.id === anterior.id)?.condicao, 'atencao')

  const atuais = succeeded(await request('/api/vistorias?somenteUltimas=true'), 'A condição atual das salas')
  assert.equal(new Set(atuais.map(item => item.salaId)).size, atuais.length, 'Uma vistoria por sala')
  assert.deepEqual(atuais.filter(item => item.salaId === room.id).map(item => item.id), [inspection.id])
  const atualDaSala = succeeded(await request(
    `/api/vistorias?salaId=${room.id}&somenteUltimas=true`,
  ), 'A última vistoria da sala')
  assert.deepEqual(atualDaSala.map(item => item.id), [inspection.id])
  console.log('✓ Vistoria atual por sala e registros anteriores no MongoDB')
}

verify().catch(error => {
  console.error(`Falha na verificação de ponta a ponta. ${error.message}`)
  process.exitCode = 1
})
