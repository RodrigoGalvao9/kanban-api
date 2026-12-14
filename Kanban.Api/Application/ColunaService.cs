using Kanban.Api.Application.Dtos;
using Kanban.Api.Application.Excecoes;
using Kanban.Api.Domain;
using Kanban.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Kanban.Api.Application;

public class ColunaService
{
    private readonly KanbanDbContext _db;
    private readonly IUsuarioAtual _usuarioAtual;

    public ColunaService(KanbanDbContext db, IUsuarioAtual usuarioAtual)
    {
        _db = db;
        _usuarioAtual = usuarioAtual;
    }

    public async Task<ColunaDto> CriarAsync(int quadroId, CriarColunaDto dto)
    {
        var usuarioId = _usuarioAtual.Id;

        // Quadro de outro usuário é tratado como inexistente (404). A conferência vem antes do bloqueio
        // para nunca travar o quadro de outra pessoa.
        var ehDoUsuario = await _db.Quadros.AsNoTracking().AnyAsync(q => q.Id == quadroId && q.UsuarioId == usuarioId);
        if (!ehDoUsuario)
            throw new NaoEncontradoException("Quadro não encontrado.");

        await using var transacao = await _db.Database.BeginTransactionAsync();
        await BloqueioDeQuadro.TravarAsync(_db, quadroId);

        // De novo, já com o bloqueio: o quadro pode ter sido apagado entre a conferência e o bloqueio
        var quadroExiste = await _db.Quadros.AnyAsync(q => q.Id == quadroId && q.UsuarioId == usuarioId);
        if (!quadroExiste)
            throw new NaoEncontradoException("Quadro não encontrado.");

        var nome = dto.Nome.Trim();

        var duplicado = await _db.Colunas.AnyAsync(c => c.QuadroId == quadroId && c.Nome == nome);
        if (duplicado)
            throw new ConflitoException("Já existe uma coluna com esse nome neste quadro.");

        var ultimaPosicao = await _db.Colunas
            .Where(c => c.QuadroId == quadroId)
            .MaxAsync(c => (long?)c.Posicao);

        var coluna = new Coluna
        {
            QuadroId = quadroId,
            Nome = nome,
            Cor = dto.Cor,
            Posicao = (ultimaPosicao ?? 0) + Posicoes.Passo
        };

        _db.Colunas.Add(coluna);
        await _db.SaveChangesAsync();
        await transacao.CommitAsync();

        return new ColunaDto(coluna.Id, coluna.QuadroId, coluna.Nome, coluna.Cor, coluna.Posicao);
    }

    public async Task<ColunaDto> EditarAsync(int colunaId, EditarColunaDto dto)
    {
        var coluna = await ColunasDe(_usuarioAtual.Id).FirstOrDefaultAsync(c => c.Id == colunaId);
        if (coluna is null)
            throw new NaoEncontradoException("Coluna não encontrada.");

        var nome = dto.Nome.Trim();

        var duplicado = await _db.Colunas.AnyAsync(c =>
            c.QuadroId == coluna.QuadroId && c.Nome == nome && c.Id != colunaId);
        if (duplicado)
            throw new ConflitoException("Já existe uma coluna com esse nome neste quadro.");

        coluna.Nome = nome;
        coluna.Cor = dto.Cor;
        await _db.SaveChangesAsync();

        return new ColunaDto(coluna.Id, coluna.QuadroId, coluna.Nome, coluna.Cor, coluna.Posicao);
    }

    public async Task ApagarAsync(int colunaId)
    {
        var coluna = await ColunasDe(_usuarioAtual.Id).FirstOrDefaultAsync(c => c.Id == colunaId);
        if (coluna is null)
            throw new NaoEncontradoException("Coluna não encontrada.");

        _db.Colunas.Remove(coluna);
        await _db.SaveChangesAsync();
    }

    public async Task<ColunaDto> MoverAsync(int colunaId, MoverColunaDto dto)
    {
        var usuarioId = _usuarioAtual.Id;

        await using var transacao = await _db.Database.BeginTransactionAsync();

        // Descobre o quadro (só se a coluna for do usuário), trava e só então lê a coluna: depois do
        // bloqueio, a leitura já enxerga o que a transação anterior gravou.
        var quadroId = await ColunasDe(usuarioId).AsNoTracking()
            .Where(c => c.Id == colunaId)
            .Select(c => (int?)c.QuadroId)
            .FirstOrDefaultAsync();
        if (quadroId is null)
            throw new NaoEncontradoException("Coluna não encontrada.");

        await BloqueioDeQuadro.TravarAsync(_db, quadroId.Value);

        var coluna = await ColunasDe(usuarioId).FirstOrDefaultAsync(c => c.Id == colunaId);
        if (coluna is null)
            throw new NaoEncontradoException("Coluna não encontrada.");

        // Todas as outras colunas do quadro, na ordem atual
        var outras = await _db.Colunas
            .Where(c => c.QuadroId == coluna.QuadroId && c.Id != colunaId)
            .OrderBy(c => c.Posicao)
            .ToListAsync();

        // Em que ponto da lista a coluna vai entrar
        var indice = 0;
        if (dto.ColunaAnteriorId is not null)
        {
            var i = outras.FindIndex(c => c.Id == dto.ColunaAnteriorId);
            if (i < 0)
                throw new RequisicaoInvalidaException("Coluna anterior inválida para este quadro.");
            indice = i + 1;
        }

        // A posterior informada precisa ser a vizinha desse ponto
        var posterior = indice < outras.Count ? outras[indice] : null;
        if (dto.ColunaPosteriorId != posterior?.Id)
            throw new RequisicaoInvalidaException("As colunas de referência não são vizinhas.");

        var anterior = indice > 0 ? outras[indice - 1] : null;
        var limiteInferior = anterior?.Posicao ?? 0;

        if (posterior is null)
        {
            coluna.Posicao = limiteInferior + Posicoes.Passo;
        }
        else if (posterior.Posicao - limiteInferior >= 2)
        {
            coluna.Posicao = limiteInferior + (posterior.Posicao - limiteInferior) / 2;
        }
        else
        {
            // Sem espaço: reindexa o quadro inteiro, já com a coluna no lugar
            outras.Insert(indice, coluna);
            for (var i = 0; i < outras.Count; i++)
                outras[i].Posicao = (i + 1) * Posicoes.Passo;
        }

        await _db.SaveChangesAsync();
        await transacao.CommitAsync();

        return new ColunaDto(coluna.Id, coluna.QuadroId, coluna.Nome, coluna.Cor, coluna.Posicao);
    }

    // A posse de uma coluna vem do quadro. Uma coluna de outro usuário é tratada como inexistente (404,
    // nunca 403). As colunas de referência de um movimento só são procuradas entre as do mesmo quadro,
    // então o id de uma coluna alheia responde exatamente como o de uma coluna que não existe.
    private IQueryable<Coluna> ColunasDe(int usuarioId) => _db.Colunas.Where(c => c.Quadro.UsuarioId == usuarioId);
}