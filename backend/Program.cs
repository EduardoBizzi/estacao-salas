using CentralDeReservas;
using Microsoft.EntityFrameworkCore;
using MongoDB.Driver;

var builder = WebApplication.CreateBuilder(args);

var postgres = builder.Configuration.GetConnectionString("Postgres")
    ?? throw new InvalidOperationException("Configure ConnectionStrings__Postgres.");
var mongo = builder.Configuration["Mongo:ConnectionString"]
    ?? throw new InvalidOperationException("Configure Mongo__ConnectionString.");
var mongoDatabase = builder.Configuration["Mongo:Database"] ?? "central_reservas";

builder.Services.AddDbContext<AgendaDb>(options => options.UseNpgsql(postgres));
builder.Services.AddSingleton<IMongoClient>(_ => new MongoClient(mongo));
builder.Services.AddSingleton(services => services.GetRequiredService<IMongoClient>()
    .GetDatabase(mongoDatabase).GetCollection<Vistoria>("vistorias"));
builder.Services.AddSingleton<SalaCache>();

var app = builder.Build();

app.UseExceptionHandler(handler => handler.Run(context =>
{
    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
    return context.Response.WriteAsJsonAsync(new { message = "Não foi possível concluir a operação." });
}));
app.UseStatusCodePages(context => context.HttpContext.Response.WriteAsJsonAsync(new
{
    message = context.HttpContext.Response.StatusCode switch
    {
        400 => "Confira os dados enviados e tente novamente.",
        404 => "Recurso não encontrado.",
        405 => "Método não disponível nesta rota.",
        415 => "Envie os dados no formato JSON.",
        _ => "Não foi possível concluir a operação."
    }
}));

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
var api = app.MapGroup("/api");
api.MapGet("/agenda", Reservas.ConsultarAgendaAsync);
api.MapGet("/reservas", Reservas.PesquisarAsync);
api.MapGet("/reservas/{codigo}", Reservas.BuscarAsync);
api.MapPost("/reservas", Reservas.CriarAsync);
api.MapPatch("/reservas/{codigo}", Reservas.ReagendarAsync);
api.MapGet("/salas", Salas.BuscarAsync);
api.MapGet("/vistorias", Vistorias.ListarAsync);
api.MapPost("/vistorias", Vistorias.RegistrarAsync);

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AgendaDb>();
    var vistorias = scope.ServiceProvider.GetRequiredService<IMongoCollection<Vistoria>>();
    await db.Database.MigrateAsync();
    await Demonstracao.InicializarAgendaAsync(db);
    await Demonstracao.InicializarVistoriasAsync(vistorias);
}

await app.RunAsync();
