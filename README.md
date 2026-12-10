# Estação Salas

Central de reservas e vistorias para a recepção de um centro de treinamento. Consulte a agenda do dia, encontre uma reserva pelo código, responsável ou atividade e registre a troca de horário.

## Rodar localmente

Na pasta do projeto, execute com o Docker Desktop aberto.

```sh
docker compose up --build --wait
```

Acesse [Estação Salas](http://localhost:18120) e busque pela reserva de demonstração `RES-104`. Para trocar a porta, copie `.env.example` para `.env` e ajuste `APP_PORT`.

Para encerrar e manter os dados nos volumes, execute `docker compose down`.

Para editar o frontend e ver as mudanças sem reconstruir a imagem, mantenha o Compose em execução e rode `npm ci` e `npm run dev` na pasta `frontend`, com Node.js 24. O Vite usa o gateway local na porta `18120`. Se você alterar essa porta, configure `VITE_API_PROXY` com o endereço do gateway.

## O que cada tecnologia faz

| Tecnologia | Onde estudar no projeto |
| --- | --- |
| Vue 3 e TypeScript | `frontend/src` tem a interface, o estado da agenda, os formulários e as chamadas à API. |
| ASP.NET Core e C# | `backend` reúne as rotas HTTP e as regras de reserva, reagendamento e vistoria. |
| PostgreSQL e EF Core | Salas e reservas têm dados relacionais. Um índice único garante que sala, data e horário identifiquem uma única reserva, inclusive com gravações simultâneas. |
| MongoDB | Cada vistoria guarda o responsável, a condição e as respostas de um tipo de sala. Laboratório, auditório e sala comum usam campos diferentes. |
| Redis | A pesquisa filtrada de salas reutiliza resultados por tempo limitado. A API pode consultar o PostgreSQL quando o cache estiver indisponível. |
| Docker Compose e Nginx | O Compose sobe os serviços e os volumes. O Nginx serve o Vue e encaminha as chamadas da interface à API. |

```mermaid
flowchart LR
    Pessoa["Recepção"] --> Web["Vue e Nginx"]
    Web --> API["API ASP.NET Core"]
    API --> PG["PostgreSQL · salas e reservas"]
    API --> Mongo["MongoDB · vistorias"]
    API --> Redis["Redis · cache de busca"]
```

## Experimentos para aprender

1. **Vue e .NET**. Abra a aba Rede do navegador, busque `RES-104` e acompanhe a resposta de `GET /api/reservas?termo=RES-104`. Localize no Vue onde a resposta passa a preencher a interface.
2. **PostgreSQL**. Em duas abas, escolha o mesmo horário livre para duas reservas da mesma sala. A primeira troca deve liberar o horário original. A segunda deve manter o horário original e mostrar o conflito.
3. **MongoDB**. Registre uma vistoria com problema e outra com a correção na mesma sala. Confira a última em **Condição atual** e as duas em **Histórico**.
4. **Redis**. Na seção Salas, repita a mesma busca dentro do prazo do cache. Na aba Rede, observe o cabeçalho de resposta `X-Salas-Cache`. `MISS` indica que a API consultou o banco e `HIT` que usou o resultado armazenado.

## API

| Operação | Método e URL |
| --- | --- |
| Consultar agenda | `GET /api/agenda?data=YYYY-MM-DD` |
| Pesquisar reservas | `GET /api/reservas?termo=Camila` |
| Consultar reserva pelo código | `GET /api/reservas/{codigo}` |
| Criar reserva | `POST /api/reservas` |
| Reagendar | `PATCH /api/reservas/{codigo}` |
| Filtrar salas | `GET /api/salas?capacidade=20&equipamento=Projetor` |
| Listar vistorias | `GET /api/vistorias?salaId=1` |
| Consultar a última vistoria de cada sala | `GET /api/vistorias?somenteUltimas=true` |
| Registrar vistoria | `POST /api/vistorias` |
| Verificar disponibilidade da API | `GET /health` |

Use a busca do cabeçalho ou **Reagendar reserva** para localizar a reserva pelo código, responsável ou atividade. A busca aceita termos parciais e ignora acentos e diferenças entre maiúsculas e minúsculas. Depois de localizar a reserva, você pode escolher outra sala, data ou horário. O código, o responsável e a atividade são preservados. Se o destino estiver ocupado no momento da gravação, a API devolve HTTP `409` e a reserva permanece no local, data e horário anteriores.

No `PATCH /api/reservas/{codigo}`, envie `horario` e, para alterar o local ou o dia, inclua também `salaId` e `data` no formato `AAAA-MM-DD`.

## Verificação automatizada

O roteiro usa Node.js 24 e cria reservas e vistorias de teste. Execute em um projeto Compose separado. No PowerShell, inicie a instância de teste com outra porta.

```powershell
$env:APP_PORT = '18121'
docker compose -p estacao-salas-teste up --build --wait
node scripts/verify.mjs http://127.0.0.1:18121
docker compose -p estacao-salas-teste down --volumes
Remove-Item Env:APP_PORT
```

A verificação exercita busca, criação concorrente, conflito e sucesso no reagendamento, liberação do horário anterior, cache e persistência de uma vistoria. O comando `down --volumes` do exemplo remove os dados da instância de teste.

A aplicação é uma demonstração local com dados fictícios. O Compose abre a interface em `127.0.0.1` e mantém os bancos na rede interna do projeto.
