using Kanban.Api.Application.Dtos;
using Kanban.Api.Application.Excecoes;
using Kanban.Api.Domain;
using Kanban.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Kanban.Api.Application;

public class CartaoService
{
    private readonly KanbanDbContext _db;

    public CartaoService(KanbanDbContext db)
    {
        _db = db;
    }

    public async Task<CartaoCompletoDto> CriarAsync(int colunaId, CriarCartaoDto dto)
    {
        await using var transacao = await _db.Database.BeginTransactionAsync();

        var quadroId = await _db.Colunas.AsNoTracking()
            .Where(c => c.Id == colunaId)
            .Select(c => (int?)c.QuadroId)
            .FirstOrDefaultAsync();
        if (quadroId is null)
            throw new NaoEncontradoException("Coluna não encontrada.");

        await BloqueioDeQuadro.TravarAsync(_db, quadroId.Value);

        var colunaExiste = await _db.Colunas.AnyAsync(c => c.Id == colunaId);
        if (!colunaExiste)
            throw new NaoEncontradoException("Coluna não encontrada.");

        var nome = dto.Nome.Trim();

        var duplicado = await _db.Cartoes.AnyAsync(c => c.ColunaId == colunaId && c.Nome == nome);
        if (duplicado)
            throw new ConflitoException("Já existe um cartão com esse nome nesta coluna.");

        var ultimaPosicao = await _db.Cartoes
            .Where(c => c.ColunaId == colunaId)
            .MaxAsync(c => (long?)c.Posicao);

        var cartao = new Cartao
        {
            ColunaId = colunaId,
            Nome = nome,
            Cor = dto.Cor,
            Descricao = string.IsNullOrWhiteSpace(dto.Descricao) ? null : dto.Descricao.Trim(),
            Posicao = (ultimaPosicao ?? 0) + Posicoes.Passo
        };

        _db.Cartoes.Add(cartao);
        await _db.SaveChangesAsync();
        await transacao.CommitAsync();

        return new CartaoCompletoDto(cartao.Id, cartao.ColunaId, cartao.Nome, cartao.Cor, cartao.Posicao, cartao.Descricao);
    }

    public async Task<CartaoCompletoDto> EditarAsync(int cartaoId, EditarCartaoDto dto)
    {
        var cartao = await _db.Cartoes.FirstOrDefaultAsync(c => c.Id == cartaoId);
        if (cartao is null)
            throw new NaoEncontradoException("Cartão não encontrado.");

        var nome = dto.Nome.Trim();

        var duplicado = await _db.Cartoes.AnyAsync(c =>
            c.ColunaId == cartao.ColunaId && c.Nome == nome && c.Id != cartaoId);
        if (duplicado)
            throw new ConflitoException("Já existe um cartão com esse nome nesta coluna.");

        cartao.Nome = nome;
        cartao.Cor = dto.Cor;
        cartao.Descricao = string.IsNullOrWhiteSpace(dto.Descricao) ? null : dto.Descricao.Trim();
        await _db.SaveChangesAsync();

        return new CartaoCompletoDto(cartao.Id, cartao.ColunaId, cartao.Nome, cartao.Cor, cartao.Posicao, cartao.Descricao);
    }

    public async Task ApagarAsync(int cartaoId)
    {
        var cartao = await _db.Cartoes.FirstOrDefaultAsync(c => c.Id == cartaoId);
        if (cartao is null)
            throw new NaoEncontradoException("Cartão não encontrado.");

        _db.Cartoes.Remove(cartao);
        await _db.SaveChangesAsync();
    }

    public async Task<CartaoCompletoDto> MoverAsync(int cartaoId, MoverCartaoDto dto)
    {
        await using var transacao = await _db.Database.BeginTransactionAsync();

        // Descobre o quadro, trava e só então lê o cartão: depois do bloqueio, a leitura
        // já enxerga o que a transação anterior gravou. Todas as colunas de um quadro
        // compartilham o mesmo bloqueio, então mover entre colunas também é seguro.
        var quadroDoCartaoId = await _db.Cartoes.AsNoTracking()
            .Where(c => c.Id == cartaoId)
            .Select(c => (int?)c.Coluna.QuadroId)
            .FirstOrDefaultAsync();
        if (quadroDoCartaoId is null)
            throw new NaoEncontradoException("Cartão não encontrado.");

        await BloqueioDeQuadro.TravarAsync(_db, quadroDoCartaoId.Value);

        var cartao = await _db.Cartoes.FirstOrDefaultAsync(c => c.Id == cartaoId);
        if (cartao is null)
            throw new NaoEncontradoException("Cartão não encontrado.");

        var destino = await _db.Colunas.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == dto.ColunaDestinoId);
        if (destino is null)
            throw new NaoEncontradoException("Coluna de destino não encontrada.");

        // --- Regra: destino precisa ser do mesmo quadro (apague este bloco para permitir outro quadro) ---
        var quadroOrigemId = await _db.Colunas
            .Where(c => c.Id == cartao.ColunaId)
            .Select(c => c.QuadroId)
            .FirstAsync();
        if (destino.QuadroId != quadroOrigemId)
            throw new RequisicaoInvalidaException("A coluna de destino deve pertencer ao mesmo quadro.");
        // ---------------------------------------------------------------------------------------------

        // Mudando de coluna: o nome não pode já existir lá
        if (destino.Id != cartao.ColunaId)
        {
            var duplicado = await _db.Cartoes
                .AnyAsync(c => c.ColunaId == destino.Id && c.Nome == cartao.Nome);
            if (duplicado)
                throw new ConflitoException(
                    "Já existe um cartão com esse nome na coluna de destino.");
        }

        // Todos os outros cartões do destino, na ordem atual
        var outros = await _db.Cartoes
            .Where(c => c.ColunaId == destino.Id && c.Id != cartaoId)
            .OrderBy(c => c.Posicao)
            .ToListAsync();

        // Em que ponto da lista o cartão vai entrar
        var indice = 0;
        if (dto.CartaoAnteriorId is not null)
        {
            var i = outros.FindIndex(c => c.Id == dto.CartaoAnteriorId);
            if (i < 0)
                throw new RequisicaoInvalidaException("Cartão anterior inválido para a coluna de destino.");
            indice = i + 1;
        }

        // O posterior informado precisa ser o vizinho desse ponto
        var posterior = indice < outros.Count ? outros[indice] : null;
        if (dto.CartaoPosteriorId != posterior?.Id)
            throw new RequisicaoInvalidaException("Os cartões de referência não são vizinhos.");

        var anterior = indice > 0 ? outros[indice - 1] : null;
        var limiteInferior = anterior?.Posicao ?? 0;

        if (posterior is null)
        {
            cartao.Posicao = limiteInferior + Posicoes.Passo;
        }
        else if (posterior.Posicao - limiteInferior >= 2)
        {
            cartao.Posicao = limiteInferior + (posterior.Posicao - limiteInferior) / 2;
        }
        else
        {
            // Sem espaço: reindexa a coluna de destino inteira, já com o cartão no lugar
            outros.Insert(indice, cartao);
            for (var i = 0; i < outros.Count; i++)
                outros[i].Posicao = (i + 1) * Posicoes.Passo;
        }

        cartao.ColunaId = destino.Id;
        await _db.SaveChangesAsync();
        await transacao.CommitAsync();

        return new CartaoCompletoDto(cartao.Id, cartao.ColunaId, cartao.Nome, cartao.Cor, cartao.Posicao, cartao.Descricao);
    }
}