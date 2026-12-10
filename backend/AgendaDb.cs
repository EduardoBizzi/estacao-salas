using Microsoft.EntityFrameworkCore;

namespace CentralDeReservas;

public sealed class AgendaDb(DbContextOptions<AgendaDb> options) : DbContext(options)
{
    public const string IndiceHorarioUnico = "ux_reservas_sala_data_horario";

    public DbSet<Sala> Salas => Set<Sala>();
    public DbSet<Reserva> Reservas => Set<Reserva>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.HasPostgresExtension("unaccent");

        var salas = model.Entity<Sala>();
        salas.ToTable("salas").HasKey(sala => sala.Id);
        salas.Property(sala => sala.Nome).HasMaxLength(80);
        salas.Property(sala => sala.Tipo).HasMaxLength(20);

        var reservas = model.Entity<Reserva>();
        reservas.ToTable("reservas").HasKey(reserva => reserva.Codigo);
        reservas.Property(reserva => reserva.Codigo).HasMaxLength(20);
        reservas.Property(reserva => reserva.Responsavel).HasMaxLength(100);
        reservas.Property(reserva => reserva.Atividade).HasMaxLength(140);
        reservas.Property(reserva => reserva.Versao).IsRowVersion();
        reservas.HasOne<Sala>().WithMany().HasForeignKey(reserva => reserva.SalaId)
            .OnDelete(DeleteBehavior.Restrict);
        reservas.HasIndex(reserva => new { reserva.SalaId, reserva.Data, reserva.Horario })
            .IsUnique().HasDatabaseName(IndiceHorarioUnico);
        reservas.HasIndex(reserva => reserva.Data);
    }
}

public sealed class Sala
{
    public int Id { get; init; }
    public required string Nome { get; init; }
    public required string Tipo { get; init; }
    public int Capacidade { get; init; }
    public required string[] Equipamentos { get; init; }
}

public sealed class Reserva
{
    public required string Codigo { get; init; }
    public int SalaId { get; set; }
    public required string Responsavel { get; init; }
    public required string Atividade { get; init; }
    public DateOnly Data { get; set; }
    public TimeOnly Horario { get; set; }
    public uint Versao { get; private set; }
}
