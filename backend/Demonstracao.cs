using Microsoft.EntityFrameworkCore;
using MongoDB.Bson;
using MongoDB.Driver;

namespace CentralDeReservas;

public static class Demonstracao
{
    public static async Task InicializarAgendaAsync(AgendaDb db)
    {
        await using var transacao = await db.Database.BeginTransactionAsync();
        // Serializa a carga inicial se mais de uma instância iniciar com o banco vazio.
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(78134210)");

        if (!await db.Salas.AnyAsync())
        {
            db.Salas.AddRange(
                new Sala { Id = 1, Nome = "Sala Horizonte", Tipo = "sala", Capacidade = 24, Equipamentos = ["Projetor", "Quadro"] },
                new Sala { Id = 2, Nome = "Laboratório Órbita", Tipo = "laboratorio", Capacidade = 20, Equipamentos = ["Computadores", "Projetor"] },
                new Sala { Id = 3, Nome = "Auditório Atlas", Tipo = "auditorio", Capacidade = 72, Equipamentos = ["Microfone", "Projetor", "Videoconferência"] },
                new Sala { Id = 4, Nome = "Sala Estação", Tipo = "sala", Capacidade = 12, Equipamentos = ["Quadro", "Videoconferência"] },
                new Sala { Id = 5, Nome = "Sala Aurora", Tipo = "sala", Capacidade = 32, Equipamentos = ["Projetor", "Quadro"] });
        }

        if (!await db.Reservas.AnyAsync())
        {
            var hoje = Reservas.Hoje();
            db.Reservas.AddRange(
                Exemplo("RES-101", 1, hoje, 8, "Mariana Castro", "Integração de equipe"),
                Exemplo("RES-102", 2, hoje, 9, "Henrique Alves", "Introdução ao C#"),
                Exemplo("RES-103", 3, hoje, 10, "Lívia Costa", "Apresentação de projetos"),
                Exemplo("RES-104", 1, hoje, 10, "Camila Ribeiro", "Formação de lideranças"),
                Exemplo("RES-105", 4, hoje, 11, "Gustavo Lima", "Planejamento de turma"),
                Exemplo("RES-106", 2, hoje, 14, "Ana Martins", "Oficina de dados"),
                Exemplo("RES-107", 5, hoje, 13, "Rafael Oliveira", "Design de interfaces"),
                Exemplo("RES-108", 1, hoje, 15, "Eduarda Souza", "Dinâmica de atendimento"),
                Exemplo("RES-109", 3, hoje, 16, "Daniel Farias", "Encontro de instrutores"),
                Exemplo("RES-110", 2, hoje.AddDays(-1), 10, "Ana Martins", "Prática de SQL"),
                Exemplo("RES-111", 1, hoje.AddDays(1), 9, "Camila Ribeiro", "Acompanhamento de turma"),
                Exemplo("RES-112", 5, hoje.AddDays(1), 14, "Rafael Oliveira", "Oficina de prototipagem"));
        }

        await db.SaveChangesAsync();
        await transacao.CommitAsync();
    }

    public static async Task InicializarVistoriasAsync(IMongoCollection<Vistoria> vistorias)
    {
        var chaves = Builders<Vistoria>.IndexKeys;
        await vistorias.Indexes.CreateManyAsync(
        [
            new CreateIndexModel<Vistoria>(chaves.Descending(vistoria => vistoria.Data)),
            new CreateIndexModel<Vistoria>(chaves.Ascending(vistoria => vistoria.SalaId).Descending(vistoria => vistoria.Data))
        ]);

        var agora = DateTime.UtcNow;
        await InserirVistoriaInicialAsync(new Vistoria
        {
            Id = ObjectId.Parse("65a000000000000000000001"), SalaId = 2, Data = agora.AddDays(-1),
            Responsavel = "Ana Martins", Condicao = "ok", Observacoes = "Bancadas organizadas para a próxima turma.",
            Respostas = new BsonDocument { ["computadoresFuncionando"] = 20, ["internetFuncionando"] = true }
        });
        await InserirVistoriaInicialAsync(new Vistoria
        {
            Id = ObjectId.Parse("65a000000000000000000002"), SalaId = 3, Data = agora.AddDays(-2),
            Responsavel = "Daniel Farias", Condicao = "atencao", Observacoes = "O microfone de mão precisa de pilhas.",
            Respostas = new BsonDocument { ["microfoneFuncionando"] = false, ["projetorFuncionando"] = true }
        });

        async Task InserirVistoriaInicialAsync(Vistoria vistoria)
        {
            var inicial = new BsonDocument("$setOnInsert", vistoria.ToBsonDocument());
            await vistorias.UpdateOneAsync(item => item.Id == vistoria.Id, inicial, new UpdateOptions { IsUpsert = true });
        }
    }

    private static Reserva Exemplo(string codigo, int salaId, DateOnly data, int hora, string responsavel, string atividade) => new()
    {
        Codigo = codigo, SalaId = salaId, Data = data, Horario = new TimeOnly(hora, 0),
        Responsavel = responsavel, Atividade = atividade
    };
}
