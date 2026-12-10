using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;

namespace CentralDeReservas;

public static class Salas
{
    public static async Task<IResult> BuscarAsync(string? capacidade, string? equipamento, AgendaDb db,
        SalaCache cache, HttpResponse resposta, CancellationToken cancelamento)
    {
        resposta.Headers.CacheControl = "no-store";
        var lugares = 0;
        if (!string.IsNullOrWhiteSpace(capacidade) &&
            (!int.TryParse(capacidade, NumberStyles.None, CultureInfo.InvariantCulture, out lugares) || lugares < 0))
            return Results.BadRequest(new { message = "Informe uma capacidade válida." });

        var recurso = equipamento?.Trim().Normalize();
        if (recurso is { Length: > 80 })
            return Results.BadRequest(new { message = "Informe um equipamento de até 80 caracteres." });

        var chave = $"central-reservas:salas:v1:{lugares}:{Uri.EscapeDataString(recurso?.ToUpperInvariant() ?? "")}";
        var (salas, origem) = await cache.ConsultarAsync(chave, async () =>
        {
            var candidatas = await db.Salas.AsNoTracking().Where(sala => sala.Capacidade >= lugares)
                .OrderBy(sala => sala.Id).ToArrayAsync(cancelamento);
            return string.IsNullOrEmpty(recurso) ? candidatas
                : candidatas.Where(sala => sala.Equipamentos.Contains(recurso, StringComparer.OrdinalIgnoreCase)).ToArray();
        }, cancelamento);

        resposta.Headers["X-Salas-Cache"] = origem;
        return Results.Ok(salas);
    }
}

public sealed class SalaCache : IAsyncDisposable
{
    private static readonly TimeSpan Expiracao = TimeSpan.FromMinutes(2);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly Lazy<Task<ConnectionMultiplexer>>? conexao;
    private readonly ILogger<SalaCache> logger;

    public SalaCache(IConfiguration configuracao, ILogger<SalaCache> logger)
    {
        this.logger = logger;
        var redis = configuracao["Redis:ConnectionString"];
        if (string.IsNullOrWhiteSpace(redis)) return;

        var opcoes = ConfigurationOptions.Parse(redis);
        opcoes.AbortOnConnectFail = false;
        opcoes.ConnectRetry = 0;
        opcoes.ConnectTimeout = 700;
        opcoes.AsyncTimeout = 700;
        opcoes.SyncTimeout = 700;
        opcoes.BacklogPolicy = BacklogPolicy.FailFast;
        conexao = new(() => ConnectionMultiplexer.ConnectAsync(opcoes));
    }

    public async Task<(Sala[] Salas, string Origem)> ConsultarAsync(string chave, Func<Task<Sala[]>> consultarBanco,
        CancellationToken cancelamento)
    {
        IDatabase? bancoCache = null;
        if (conexao is not null)
        {
            try
            {
                var multiplexador = await conexao.Value.WaitAsync(cancelamento);
                if (multiplexador.IsConnected)
                {
                    bancoCache = multiplexador.GetDatabase();
                    var valor = await bancoCache.StringGetAsync(chave).WaitAsync(cancelamento);
                    if (valor.HasValue && JsonSerializer.Deserialize<Sala[]>(valor.ToString(), Json) is { } armazenadas)
                    {
                        logger.LogDebug("Consulta de salas atendida pelo Redis.");
                        return (armazenadas, "HIT");
                    }
                }
            }
            catch (RedisException ex)
            {
                logger.LogWarning(ex, "Redis indisponível para a consulta de salas.");
                bancoCache = null;
            }
            catch (JsonException ex)
            {
                logger.LogWarning(ex, "Valor inválido no cache de salas. A consulta será refeita.");
            }
        }

        var salas = await consultarBanco();
        if (bancoCache is null) return (salas, "BYPASS");

        try
        {
            await bancoCache.StringSetAsync(chave, JsonSerializer.Serialize(salas, Json), Expiracao)
                .WaitAsync(cancelamento);
            return (salas, "MISS");
        }
        catch (RedisException ex)
        {
            logger.LogWarning(ex, "A consulta de salas não foi gravada no Redis.");
            return (salas, "BYPASS");
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (conexao is { IsValueCreated: true })
        {
            try
            {
                (await conexao.Value).Dispose();
            }
            catch (RedisException)
            {
                // A conexão nunca chegou a ser estabelecida.
            }
        }
    }
}
