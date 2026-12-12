using Kanban.Api.Application.Dtos;
using Kanban.Api.Application.Excecoes;
using Kanban.Api.Domain;
using Kanban.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Kanban.Api.Application;

public class QuadroService
{
    private readonly KanbanDbContext _db;
    private readonly IUsuarioAtual _usuarioAtual;

    public QuadroService(KanbanDbContext db, IUsuarioAtual usuarioAtual)
    {
        _db = db;
        _usuarioAtual = usuarioAtual;
    }

    public async Task<QuadroResumoDto> CriarAsync(CriarQuadroDto dto)
    {
        // O dono é o usuário do token. Se a conta foi apagada, o token ainda é válido, mas não vale mais nada.
        var usuarioId = _usuarioAtual.Id;
        if (!await _db.Usuarios.AnyAsync(u => u.Id == usuarioId))
            throw new SessaoInvalidaException();

        var nome = dto.Nome.Trim();

        // O nome é único por usuário: dois usuários podem ter quadros com o mesmo nome
        var jaExiste = await QuadrosDe(usuarioId).AnyAsync(q => q.Nome == nome);
        if (jaExiste)
            throw new ConflitoException("Já existe um quadro com esse nome.");

        var quadro = new Quadro
        {
            Nome = nome,
            Cor = dto.Cor,
            UsuarioId = usuarioId
        };

        _db.Quadros.Add(quadro);
        await _db.SaveChangesAsync();

        return new QuadroResumoDto(quadro.Id, quadro.Nome, quadro.Cor);
    }

    public async Task<QuadroResumoDto> EditarAsync(int quadroId, EditarQuadroDto dto)
    {
        var usuarioId = _usuarioAtual.Id;

        var quadro = await QuadrosDe(usuarioId).FirstOrDefaultAsync(q => q.Id == quadroId);
        if (quadro is null)
            throw new NaoEncontradoException("Quadro não encontrado.");

        var nome = dto.Nome.Trim();

        var duplicado = await QuadrosDe(usuarioId).AnyAsync(q => q.Nome == nome && q.Id != quadroId);
        if (duplicado)
            throw new ConflitoException("Já existe um quadro com esse nome.");

        quadro.Nome = nome;
        quadro.Cor = dto.Cor;
        await _db.SaveChangesAsync();

        return new QuadroResumoDto(quadro.Id, quadro.Nome, quadro.Cor);
    }

    public async Task<QuadroCompletoDto> AbrirAsync(int quadroId)
    {
        var quadro = await QuadrosDe(_usuarioAtual.Id)
            .AsNoTracking()
            .Where(q => q.Id == quadroId)
            .Select(q => new QuadroCompletoDto(
                q.Id,
                q.Nome,
                q.Cor,
                q.Colunas
                    .OrderBy(c => c.Posicao)
                    .Select(c => new ColunaComCartoesDto(
                        c.Id,
                        c.Nome,
                        c.Cor,
                        c.Cartoes
                            .OrderBy(x => x.Posicao)
                            .Select(x => new CartaoDto(x.Id, x.Nome, x.Cor))
                            .ToList()))
                    .ToList()))
            .FirstOrDefaultAsync();

        if (quadro is null)
            throw new NaoEncontradoException("Quadro não encontrado.");

        return quadro;
    }

    public async Task ApagarAsync(int quadroId)
    {
        var quadro = await QuadrosDe(_usuarioAtual.Id).FirstOrDefaultAsync(q => q.Id == quadroId);
        if (quadro is null)
            throw new NaoEncontradoException("Quadro não encontrado.");

        _db.Quadros.Remove(quadro);
        await _db.SaveChangesAsync();
    }

    public async Task<List<QuadroResumoDto>> ListarAsync()
    {
        return await QuadrosDe(_usuarioAtual.Id)
            .AsNoTracking()
            .OrderBy(q => q.Nome)
            .Select(q => new QuadroResumoDto(q.Id, q.Nome, q.Cor))
            .ToListAsync();
    }

    // Todo acesso a quadros passa por aqui. Um quadro de outro usuário é tratado como inexistente (404,
    // nunca 403): assim, quem tenta um id alheio não descobre que ele existe.
    private IQueryable<Quadro> QuadrosDe(int usuarioId) => _db.Quadros.Where(q => q.UsuarioId == usuarioId);
}