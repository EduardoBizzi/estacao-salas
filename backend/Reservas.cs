using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CentralDeReservas;

public static class Reservas
{
    private static readonly TimeOnly[] Horarios =
    [
        new(8, 0), new(9, 0), new(10, 0), new(11, 0), new(13, 0),
        new(14, 0), new(15, 0), new(16, 0), new(17, 0)
    ];

    private static readonly TimeZoneInfo FusoSaoPaulo = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    public static DateOnly Hoje() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, FusoSaoPaulo));

    public static async Task<IResult> ConsultarAgendaAsync(string? data, AgendaDb db, CancellationToken cancelamento)
    {
        var dia = Hoje();
        if (data is not null && !LerData(data, out dia))
            return Results.BadRequest(new { message = "Informe a data no formato AAAA-MM-DD." });

        var salas = await db.Salas.AsNoTracking().OrderBy(sala => sala.Id).ToListAsync(cancelamento);
        var reservas = await db.Reservas.AsNoTracking().Where(reserva => reserva.Data == dia)
            .OrderBy(reserva => reserva.Horario).ThenBy(reserva => reserva.SalaId).ToListAsync(cancelamento);

        return Results.Ok(new
        {
            Data = dia,
            Horarios = Horarios.Select(FormatarHorario),
            Salas = salas,
            Reservas = reservas.Select(Representar)
        });
    }

    public static async Task<IResult> BuscarAsync(string codigo, AgendaDb db, CancellationToken cancelamento)
    {
        var normalizado = codigo.Trim().ToUpperInvariant();
        var reserva = await db.Reservas.AsNoTracking().SingleOrDefaultAsync(item => item.Codigo == normalizado, cancelamento);
        return reserva is null ? NaoEncontrada() : Results.Ok(Representar(reserva));
    }

    public static async Task<IResult> PesquisarAsync(string? termo, AgendaDb db, CancellationToken cancelamento)
    {
        var busca = termo?.Trim();
        if (busca is not { Length: >= 1 and <= 140 })
            return Results.BadRequest(new { message = "Informe um termo de busca com até 140 caracteres." });

        const int limite = 20;
        var codigo = busca.ToUpperInvariant();
        var padrao = "%" + busca.Replace("!", "!!").Replace("%", "!%").Replace("_", "!_") + "%";
        var encontradas = await db.Reservas.AsNoTracking()
            .Where(reserva =>
                EF.Functions.ILike(reserva.Codigo, padrao, "!") ||
                EF.Functions.ILike(EF.Functions.Unaccent(reserva.Responsavel), EF.Functions.Unaccent(padrao), "!") ||
                EF.Functions.ILike(EF.Functions.Unaccent(reserva.Atividade), EF.Functions.Unaccent(padrao), "!"))
            .OrderByDescending(reserva => reserva.Codigo == codigo)
            .ThenByDescending(reserva => reserva.Data)
            .ThenBy(reserva => reserva.Horario)
            .ThenBy(reserva => reserva.Codigo)
            .Take(limite + 1)
            .ToListAsync(cancelamento);

        return Results.Ok(new
        {
            Reservas = encontradas.Take(limite).Select(Representar),
            TemMais = encontradas.Count > limite
        });
    }

    public static async Task<IResult> CriarAsync(NovaReserva pedido, AgendaDb db, CancellationToken cancelamento)
    {
        var responsavel = pedido.Responsavel?.Trim();
        var atividade = pedido.Atividade?.Trim();
        if (responsavel is not { Length: > 0 and <= 100 } || atividade is not { Length: > 0 and <= 140 })
            return Results.BadRequest(new { message = "Informe o responsável (até 100 caracteres) e a atividade (até 140)." });
        if (!LerData(pedido.Data, out var dia))
            return Results.BadRequest(new { message = "Informe a data no formato AAAA-MM-DD." });
        if (!LerHorario(pedido.Horario, out var horario))
            return HorarioInvalido();
        if (!await db.Salas.AnyAsync(sala => sala.Id == pedido.SalaId, cancelamento))
            return Results.NotFound(new { message = "Sala não encontrada." });

        var reserva = new Reserva
        {
            Codigo = $"RES-{Guid.NewGuid():N}"[..14].ToUpperInvariant(),
            SalaId = pedido.SalaId,
            Responsavel = responsavel,
            Atividade = atividade,
            Data = dia,
            Horario = horario
        };
        db.Reservas.Add(reserva);
        try
        {
            await db.SaveChangesAsync(cancelamento);
        }
        catch (DbUpdateException ex) when (HorarioOcupado(ex))
        {
            return ConflitoDeHorario();
        }

        return Results.Created($"/api/reservas/{reserva.Codigo}", Representar(reserva));
    }

    public static async Task<IResult> ReagendarAsync(string codigo, Reagendamento pedido, AgendaDb db,
        CancellationToken cancelamento)
    {
        if (!LerHorario(pedido.Horario, out var horario))
            return HorarioInvalido();

        var reserva = await db.Reservas.FindAsync([codigo.Trim().ToUpperInvariant()], cancelamento);
        if (reserva is null)
            return NaoEncontrada();

        var data = reserva.Data;
        if (pedido.Data is not null && !LerData(pedido.Data, out data))
            return Results.BadRequest(new { message = "Informe a data no formato AAAA-MM-DD." });

        var salaId = pedido.SalaId ?? reserva.SalaId;
        if (salaId != reserva.SalaId && !await db.Salas.AnyAsync(sala => sala.Id == salaId, cancelamento))
            return Results.NotFound(new { message = "Sala não encontrada." });

        reserva.SalaId = salaId;
        reserva.Data = data;
        reserva.Horario = horario;
        try
        {
            await db.SaveChangesAsync(cancelamento);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Results.Conflict(new { message = "A reserva mudou durante o atendimento. Consulte-a novamente." });
        }
        catch (DbUpdateException ex) when (HorarioOcupado(ex))
        {
            return ConflitoDeHorario();
        }

        return Results.Ok(Representar(reserva));
    }

    private static object Representar(Reserva reserva) => new
    {
        reserva.Codigo,
        reserva.SalaId,
        reserva.Responsavel,
        reserva.Atividade,
        reserva.Data,
        Horario = FormatarHorario(reserva.Horario)
    };

    private static bool LerData(string? valor, out DateOnly data) =>
        DateOnly.TryParseExact(valor, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out data);

    private static bool LerHorario(string? valor, out TimeOnly horario) =>
        TimeOnly.TryParseExact(valor, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out horario) &&
        Horarios.Contains(horario);

    private static string FormatarHorario(TimeOnly horario) => horario.ToString("HH:mm", CultureInfo.InvariantCulture);

    private static bool HorarioOcupado(DbUpdateException ex) => ex.InnerException is PostgresException
    {
        SqlState: PostgresErrorCodes.UniqueViolation,
        ConstraintName: AgendaDb.IndiceHorarioUnico
    };

    private static IResult HorarioInvalido() => Results.BadRequest(new { message = "Escolha um horário da agenda." });
    private static IResult NaoEncontrada() => Results.NotFound(new { message = "Reserva não encontrada." });
    private static IResult ConflitoDeHorario() => Results.Conflict(new { message = "Esse horário já está ocupado." });
}

public sealed record NovaReserva(int SalaId, string? Responsavel, string? Atividade, string? Data, string? Horario);
public sealed record Reagendamento(string? Horario, int? SalaId, string? Data);
