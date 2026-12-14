using Kanban.Api.Application;
using Kanban.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Kanban.Api.Tests.Support;

public static class ServicosDeTeste
{
    // Um ColunaService que age como o dono da coluna informada. Serve aos testes da lógica de posição, que não
    // querem misturar a posse (testada à parte) e que às vezes semeiam vários quadros, cada um com um dono.
    // Se a coluna não existe, age como um usuário que não é dono de nada, e o serviço responde "não encontrada".
    public static async Task<ColunaService> ColunaServiceComoDonoAsync(KanbanDbContext db, int colunaId)
    {
        var donoId = await db.Colunas
            .Where(c => c.Id == colunaId)
            .Select(c => (int?)c.Quadro.UsuarioId)
            .FirstOrDefaultAsync();

        return new ColunaService(db, new UsuarioAtualFixo(donoId ?? 0));
    }
}
