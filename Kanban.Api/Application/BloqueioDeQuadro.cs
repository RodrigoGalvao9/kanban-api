using Kanban.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Kanban.Api.Application;

// Serializa as operações que calculam posições dentro de um mesmo quadro.
//
// O Postgres roda cada transação em READ COMMITTED: duas transações simultâneas leem o mesmo
// estado, calculam a mesma lacuna e gravam posições duplicadas. Travar a linha do quadro faz a
// segunda esperar a primeira terminar e então ler o estado já atualizado. O bloqueio é liberado
// no commit ou no rollback, por isso precisa ser pedido dentro de uma transação.
//
// Se o quadro não existir, nada é travado; quem chama continua com a verificação normal (404).
internal static class BloqueioDeQuadro
{
    public static Task TravarAsync(KanbanDbContext db, int quadroId) =>
        db.Database.ExecuteSqlInterpolatedAsync(
            $"""SELECT "Id" FROM "Quadros" WHERE "Id" = {quadroId} FOR UPDATE""");
}
