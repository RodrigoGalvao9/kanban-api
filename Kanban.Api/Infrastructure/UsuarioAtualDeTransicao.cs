using Kanban.Api.Application;
using Microsoft.EntityFrameworkCore;

namespace Kanban.Api.Infrastructure;

// PROVISÓRIO: será substituído no Patch 5 por uma implementação que lê o usuário autenticado.
//
// Enquanto não há login, todo quadro novo pertence a este único usuário, o que mantém o
// comportamento anterior (nenhuma consulta filtra por dono ainda). Ele é criado na primeira
// necessidade; o INSERT ... ON CONFLICT torna a criação segura para requisições simultâneas.
public sealed class UsuarioAtualDeTransicao : IUsuarioAtual
{
    private const string Email = "transicao@kanban.local";

    private readonly KanbanDbContext _db;

    public UsuarioAtualDeTransicao(KanbanDbContext db)
    {
        _db = db;
    }

    public async Task<int> ObterIdAsync()
    {
        var existente = await BuscarAsync();
        if (existente is not null)
            return existente.Value;

        // 'AA==' nunca confere com senha alguma: ninguém consegue entrar como este usuário.
        await _db.Database.ExecuteSqlInterpolatedAsync(
            $"""INSERT INTO "Usuarios" ("Email", "SenhaHash") VALUES ({Email}, 'AA==') ON CONFLICT ("Email") DO NOTHING""");

        return (await BuscarAsync())!.Value;
    }

    private async Task<int?> BuscarAsync() =>
        await _db.Usuarios.AsNoTracking()
            .Where(u => u.Email == Email)
            .Select(u => (int?)u.Id)
            .FirstOrDefaultAsync();
}
