using Kanban.Api.Domain;
using Kanban.Api.Infrastructure;
using Kanban.Api.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace Kanban.Api.Tests.Persistencia;

[Trait("Camada", "Persistencia")]
[Trait("Tecnica", "CaixaBranca")]
public sealed class ModeloDeUsuariosTests
{
    [Fact(DisplayName = "O mesmo nome de quadro é permitido para usuários diferentes")]
    public async Task MesmoNomeDeQuadro_ParaUsuariosDiferentes_EhPermitido()
    {
        using var banco = new BancoDeTeste();
        using var db = banco.CriarContexto();

        db.Quadros.AddRange(
            new Quadro { Nome = "Trabalho", Cor = Cor.Cor1, Usuario = Semente.NovoUsuario() },
            new Quadro { Nome = "Trabalho", Cor = Cor.Cor1, Usuario = Semente.NovoUsuario() });
        await db.SaveChangesAsync();

        Assert.Equal(2, await db.Quadros.CountAsync(quadro => quadro.Nome == "Trabalho"));
    }

    [Fact(DisplayName = "O mesmo nome de quadro é recusado dentro do mesmo usuário")]
    public async Task MesmoNomeDeQuadro_NoMesmoUsuario_EhRecusado()
    {
        using var banco = new BancoDeTeste();
        using var db = banco.CriarContexto();

        var usuario = Semente.NovoUsuario();
        db.Quadros.Add(new Quadro { Nome = "Trabalho", Cor = Cor.Cor1, Usuario = usuario });
        await db.SaveChangesAsync();

        db.Quadros.Add(new Quadro { Nome = "Trabalho", Cor = Cor.Cor1, UsuarioId = usuario.Id });
        var erro = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());

        var postgres = Assert.IsType<PostgresException>(erro.InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, postgres.SqlState);
    }

    [Fact(DisplayName = "O e-mail do usuário é único")]
    public async Task EmailDuplicado_EhRecusado()
    {
        using var banco = new BancoDeTeste();
        using var db = banco.CriarContexto();

        db.Usuarios.Add(new Usuario { Email = "ana@exemplo.com", SenhaHash = "h" });
        await db.SaveChangesAsync();

        db.Usuarios.Add(new Usuario { Email = "ana@exemplo.com", SenhaHash = "h" });
        var erro = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());

        var postgres = Assert.IsType<PostgresException>(erro.InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, postgres.SqlState);
    }

    [Fact(DisplayName = "Apagar o usuário apaga os seus quadros, colunas e cartões (cascade no banco)")]
    public async Task ApagarUsuario_ApagaQuadrosColunasECartoes()
    {
        using var banco = new BancoDeTeste();
        using var db = banco.CriarContexto();

        var quadro = await Semente.QuadroComCartoesAsync(db, [1000, 2000], [1000]);
        var outro = await Semente.QuadroComColunasAsync(db, 1000);

        await db.Usuarios.Where(usuario => usuario.Id == quadro.UsuarioId).ExecuteDeleteAsync();

        Assert.Equal(1, await db.Quadros.CountAsync());
        Assert.Equal(outro.Id, await db.Quadros.Select(q => q.Id).SingleAsync());
        Assert.Equal(1, await db.Colunas.CountAsync());
        Assert.Equal(0, await db.Cartoes.CountAsync());
    }

    [Fact(DisplayName = "O usuário de transição é criado uma única vez, mesmo com chamadas simultâneas")]
    public async Task UsuarioDeTransicao_EhUnico_MesmoComChamadasSimultaneas()
    {
        using var banco = new BancoDeTeste();

        var chamadas = Enumerable.Range(1, 8).Select(async _ =>
        {
            using var db = banco.CriarContexto();
            return await new UsuarioAtualDeTransicao(db).ObterIdAsync();
        });

        var ids = await Task.WhenAll(chamadas);

        Assert.Single(ids.Distinct());
        using var leitura = banco.CriarContexto();
        Assert.Equal(1, await leitura.Usuarios.CountAsync());
    }
}
