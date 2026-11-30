using Kanban.Api.Domain;
using Kanban.Api.Infrastructure;

namespace Kanban.Api.Tests.Support;

public static class Semente
{
    // Cria um quadro com colunas C1, C2, C3... nas posições informadas, nessa ordem.
    public static async Task<Quadro> QuadroComColunasAsync(KanbanDbContext db, params long[] posicoes)
    {
        var quadro = new Quadro { Nome = $"Quadro {Guid.NewGuid():N}", Cor = Cor.Cor1 };

        for (var i = 0; i < posicoes.Length; i++)
            quadro.Colunas.Add(new Coluna { Nome = $"C{i + 1}", Cor = Cor.Cor1, Posicao = posicoes[i] });

        db.Quadros.Add(quadro);
        await db.SaveChangesAsync();
        return quadro;
    }
}