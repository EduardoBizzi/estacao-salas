using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;

namespace CentralDeReservas;

public static class Vistorias
{
    public static async Task<IResult> ListarAsync(string? salaId, bool? somenteUltimas,
        IMongoCollection<Vistoria> vistorias, CancellationToken cancelamento)
    {
        var filtro = Builders<Vistoria>.Filter.Empty;
        if (salaId is not null)
        {
            if (!int.TryParse(salaId, NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id <= 0)
                return Results.BadRequest(new { message = "Informe um código de sala válido." });
            filtro = Builders<Vistoria>.Filter.Eq(vistoria => vistoria.SalaId, id);
        }

        var ordem = Builders<Vistoria>.Sort.Descending(vistoria => vistoria.Data)
            .Descending(vistoria => vistoria.Id);
        if (somenteUltimas == true && salaId is null)
        {
            var porSala = await vistorias.Aggregate().Sort(ordem)
                .Group(vistoria => vistoria.SalaId, grupo => new { Ultima = grupo.First() })
                .ToListAsync(cancelamento);

            return Results.Ok(porSala.OrderByDescending(item => item.Ultima.Data)
                .ThenByDescending(item => item.Ultima.Id).Select(item => Representar(item.Ultima)));
        }

        var resultados = await vistorias.Find(filtro).Sort(ordem)
            .Limit(somenteUltimas == true ? 1 : 100).ToListAsync(cancelamento);
        return Results.Ok(resultados.Select(Representar));
    }

    public static async Task<IResult> RegistrarAsync(NovaVistoria pedido, AgendaDb db,
        IMongoCollection<Vistoria> vistorias, CancellationToken cancelamento)
    {
        var responsavel = pedido.Responsavel?.Trim();
        var observacoes = pedido.Observacoes?.Trim() ?? "";
        if (responsavel is not { Length: > 0 and <= 100 } || observacoes.Length > 600)
            return Results.BadRequest(new { message = "Informe o responsável (até 100 caracteres) e observações de até 600." });
        if (pedido.Condicao is not ("ok" or "atencao"))
            return Results.BadRequest(new { message = "Informe a condição da sala." });

        var sala = await db.Salas.AsNoTracking().SingleOrDefaultAsync(item => item.Id == pedido.SalaId, cancelamento);
        if (sala is null)
            return Results.NotFound(new { message = "Sala não encontrada." });

        var respostas = LerRespostas(sala, pedido.Respostas);
        if (respostas is null)
            return Results.BadRequest(new { message = "Confira as respostas exigidas para este tipo de sala." });

        var vistoria = new Vistoria
        {
            Id = ObjectId.GenerateNewId(),
            SalaId = sala.Id,
            Data = DateTime.UtcNow,
            Responsavel = responsavel,
            Condicao = pedido.Condicao,
            Observacoes = observacoes,
            Respostas = respostas
        };
        await vistorias.InsertOneAsync(vistoria, cancellationToken: cancelamento);
        return Results.Json(Representar(vistoria), statusCode: StatusCodes.Status201Created);
    }

    private static object Representar(Vistoria vistoria) => new
    {
        Id = vistoria.Id.ToString(),
        vistoria.SalaId,
        vistoria.Data,
        vistoria.Responsavel,
        vistoria.Condicao,
        vistoria.Observacoes,
        Respostas = vistoria.Respostas.Elements.ToDictionary(campo => campo.Name, campo => BsonTypeMapper.MapToDotNetValue(campo.Value))
    };

    private static BsonDocument? LerRespostas(Sala sala, Dictionary<string, JsonElement>? valores)
    {
        if (valores is null) return null;

        if (sala.Tipo == "laboratorio")
        {
            if (!valores.TryGetValue("computadoresFuncionando", out var computadores) ||
                computadores.ValueKind != JsonValueKind.Number || !computadores.TryGetInt32(out var quantidade) ||
                quantidade < 0 || quantidade > sala.Capacidade ||
                !LerBooleano(valores, "internetFuncionando", out var internet))
                return null;

            return new BsonDocument { ["computadoresFuncionando"] = quantidade, ["internetFuncionando"] = internet };
        }

        var (primeira, segunda) = sala.Tipo == "auditorio"
            ? ("microfoneFuncionando", "projetorFuncionando")
            : ("quadroEmCondicoes", "climatizacaoFuncionando");

        return LerBooleano(valores, primeira, out var a) && LerBooleano(valores, segunda, out var b)
            ? new BsonDocument { [primeira] = a, [segunda] = b }
            : null;
    }

    private static bool LerBooleano(Dictionary<string, JsonElement> valores, string campo, out bool resultado)
    {
        resultado = false;
        if (!valores.TryGetValue(campo, out var elemento) || elemento.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            return false;

        resultado = elemento.GetBoolean();
        return true;
    }
}

public sealed record NovaVistoria(int SalaId, string? Responsavel, string? Condicao, string? Observacoes,
    Dictionary<string, JsonElement>? Respostas);

public sealed class Vistoria
{
    [BsonId]
    public ObjectId Id { get; init; }
    [BsonElement("salaId")]
    public int SalaId { get; init; }
    [BsonElement("data")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime Data { get; init; }
    [BsonElement("responsavel")]
    public required string Responsavel { get; init; }
    [BsonElement("condicao")]
    public required string Condicao { get; init; }
    [BsonElement("observacoes")]
    public required string Observacoes { get; init; }
    [BsonElement("respostas")]
    public required BsonDocument Respostas { get; init; }
}
