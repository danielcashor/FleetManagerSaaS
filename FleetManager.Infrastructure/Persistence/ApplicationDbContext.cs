using FleetManager.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FleetManager.Infrastructure.Persistence;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) 
        : base(options)
    {
    }

    // Tablas de la Base de Datos
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<Route> Routes => Set<Route>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Aquí podríamos añadir configuraciones adicionales (restricciones, índices) más adelante
        modelBuilder.Entity<Vehicle>()
            .HasIndex(v => v.Plate)
            .IsUnique(); // Evita matrículas duplicadas
    }
}