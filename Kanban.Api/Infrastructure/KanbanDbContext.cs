using Kanban.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Kanban.Api.Infrastructure;

public class KanbanDbContext : DbContext
{
    public KanbanDbContext(DbContextOptions<KanbanDbContext> options) : base(options) { }

    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Quadro> Quadros => Set<Quadro>();
    public DbSet<Coluna> Colunas => Set<Coluna>();
    public DbSet<Cartao> Cartoes => Set<Cartao>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Usuario>(e =>
        {
            e.Property(x => x.Email).HasMaxLength(254).IsRequired();
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.SenhaHash).HasMaxLength(256).IsRequired();

            e.HasMany(x => x.Quadros)
             .WithOne(q => q.Usuario)
             .HasForeignKey(q => q.UsuarioId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Quadro>(e =>
        {
            e.Property(x => x.Nome).HasMaxLength(250).IsRequired();
            e.HasIndex(x => new { x.UsuarioId, x.Nome }).IsUnique();

            e.HasMany(x => x.Colunas)
             .WithOne(c => c.Quadro)
             .HasForeignKey(c => c.QuadroId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Coluna>(e =>
        {
            e.Property(x => x.Nome).HasMaxLength(250).IsRequired();
            e.HasIndex(x => new { x.QuadroId, x.Nome }).IsUnique();
            e.HasIndex(x => new { x.QuadroId, x.Posicao });

            e.HasMany(x => x.Cartoes)
             .WithOne(c => c.Coluna)
             .HasForeignKey(c => c.ColunaId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Cartao>(e =>
        {
            e.Property(x => x.Nome).HasMaxLength(250).IsRequired();
            e.HasIndex(x => new { x.ColunaId, x.Nome }).IsUnique();
            e.HasIndex(x => new { x.ColunaId, x.Posicao });
            e.Property(x => x.Descricao).HasMaxLength(2500);
        });
    }
}