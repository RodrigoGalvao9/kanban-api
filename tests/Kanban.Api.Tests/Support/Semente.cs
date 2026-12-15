using Kanban.Api.Domain;
using Kanban.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Kanban.Api.Tests.Support;

public static class Semente
{
    // Passa o quadro para outro usuário: para testes que precisam de dois quadros do MESMO dono
    public static async Task TransferirQuadroAsync(KanbanDbContext db, int quadroId, int novoUsuarioId) =>
        await db.Quadros.Where(q => q.Id == quadroId)
            .ExecuteUpdateAsync(s => s.SetProperty(q => q.UsuarioId, novoUsuarioId));

    public static Usuario NovoUsuario() => new()
    {
        Email = $"{Guid.NewGuid():N}@teste.local",
        SenhaHash = "hash-de-teste"
    };

    // Cria um quadro com colunas C1, C2, C3... nas posições informadas, nessa ordem.
    public static async Task<Quadro> QuadroComColunasAsync(KanbanDbContext db, params long[] posicoes)
    {
        var quadro = new Quadro { Nome = $"Quadro {Guid.NewGuid():N}", Cor = Cor.Cor1, Usuario = NovoUsuario() };

        for (var i = 0; i < posicoes.Length; i++)
            quadro.Colunas.Add(new Coluna { Nome = $"C{i + 1}", Cor = Cor.Cor1, Posicao = posicoes[i] });

        db.Quadros.Add(quadro);
        await db.SaveChangesAsync();
        return quadro;
    }

    // Cria um quadro com as colunas Col1, Col2... Cada argumento é a lista de posições
    // dos cartões daquela coluna. Os cartões são nomeados A, B, C... em sequência,
    // atravessando as colunas.
    //
    // Exemplo: QuadroComCartoesAsync(db, [1000, 2000], [1000])
    //   Col1 tem os cartões A (1000) e B (2000); Col2 tem o cartão C (1000).
    public static async Task<Quadro> QuadroComCartoesAsync(
        KanbanDbContext db, params long[][] posicoesPorColuna)
    {
        var quadro = new Quadro { Nome = $"Quadro {Guid.NewGuid():N}", Cor = Cor.Cor1, Usuario = NovoUsuario() };
        var letra = 0;

        for (var i = 0; i < posicoesPorColuna.Length; i++)
        {
            var coluna = new Coluna { Nome = $"Col{i + 1}", Cor = Cor.Cor1, Posicao = (i + 1) * 1000 };

            foreach (var posicao in posicoesPorColuna[i])
            {
                coluna.Cartoes.Add(new Cartao
                {
                    Nome = ((char)('A' + letra++)).ToString(),
                    Cor = Cor.Cor1,
                    Posicao = posicao
                });
            }

            quadro.Colunas.Add(coluna);
        }

        db.Quadros.Add(quadro);
        await db.SaveChangesAsync();
        return quadro;
    }

    public static async Task<Cartao> AdicionarCartaoAsync(
        KanbanDbContext db, int colunaId, string nome, long posicao)
    {
        var cartao = new Cartao { ColunaId = colunaId, Nome = nome, Cor = Cor.Cor1, Posicao = posicao };
        db.Cartoes.Add(cartao);
        await db.SaveChangesAsync();
        return cartao;
    }
}