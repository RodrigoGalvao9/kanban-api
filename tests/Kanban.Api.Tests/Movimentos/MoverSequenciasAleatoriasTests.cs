using Kanban.Api.Application;
using Kanban.Api.Application.Dtos;
using Kanban.Api.Domain;
using Kanban.Api.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace Kanban.Api.Tests.Movimentos;

[Trait("Camada", "Service")]
[Trait("Tecnica", "TransicaoDeEstados")]
public sealed class MoverSequenciasAleatoriasTests : IDisposable
{
    private const int QuantidadeSequencias = 100;
    private const int MovimentosPorSequencia = 10;
    private readonly BancoDeTeste _banco = new();

    public void Dispose() => _banco.Dispose();

    [Fact(DisplayName = "Sequências aleatórias de cartões preservam ordem, itens e posições únicas")]
    public async Task MoverCartoes_SequenciasAleatorias_PreservaInvariantes()
    {
        var random = new Random(20250501);

        for (var sequencia = 0; sequencia < QuantidadeSequencias; sequencia++)
        {
            var quadro = await SemearCartoesAsync();
            var colunas = quadro.Colunas.OrderBy(c => c.Posicao).ToArray();
            var idsColunas = colunas.Select(c => c.Id).ToArray();
            var esperados = colunas
                .Select(c => c.Cartoes.OrderBy(cartao => cartao.Posicao).Select(cartao => cartao.Id).ToList())
                .ToArray();
            var todosIds = esperados.SelectMany(lista => lista).OrderBy(id => id).ToArray();

            for (var movimento = 0; movimento < MovimentosPorSequencia; movimento++)
            {
                var origensPossiveis = Enumerable.Range(0, esperados.Length)
                    .Where(indice => esperados[indice].Count > 0)
                    .ToArray();
                var origemIndice = origensPossiveis[random.Next(origensPossiveis.Length)];
                var origem = esperados[origemIndice];
                var cartaoIndice = random.Next(origem.Count);
                var cartaoId = origem[cartaoIndice];
                origem.RemoveAt(cartaoIndice);

                var destinoIndice = random.Next(esperados.Length);
                var destino = esperados[destinoIndice];
                var indiceDestino = random.Next(destino.Count + 1);
                var anteriorId = indiceDestino > 0 ? destino[indiceDestino - 1] : (int?)null;
                var posteriorId = indiceDestino < destino.Count ? destino[indiceDestino] : (int?)null;

                using (var db = _banco.CriarContexto())
                {
                    var service = await ServicosDeTeste.CartaoServiceComoDonoDoCartaoAsync(db, cartaoId);
                    await service.MoverAsync(cartaoId, new MoverCartaoDto
                    {
                        ColunaDestinoId = idsColunas[destinoIndice],
                        CartaoAnteriorId = anteriorId,
                        CartaoPosteriorId = posteriorId
                    });
                }

                destino.Insert(indiceDestino, cartaoId);
                var persistidos = await LerCartoesAsync(quadro.Id);
                var contexto = $"Sequência {sequencia}, movimento {movimento}";

                Assert.Equal(todosIds, persistidos.Select(cartao => cartao.Id).OrderBy(id => id).ToArray());
                foreach (var (colunaId, esperado) in idsColunas.Zip(esperados))
                {
                    var naColuna = persistidos
                        .Where(cartao => cartao.ColunaId == colunaId)
                        .OrderBy(cartao => cartao.Posicao)
                        .ToArray();

                    Assert.Equal(esperado, naColuna.Select(cartao => cartao.Id).ToArray());
                    Assert.Equal(naColuna.Length, naColuna.Select(cartao => cartao.Posicao).Distinct().Count());
                }

                Assert.True(persistidos.All(cartao => idsColunas.Contains(cartao.ColunaId)), contexto);
            }
        }
    }

    [Fact(DisplayName = "Sequências aleatórias de colunas preservam ordem, itens e posições únicas")]
    public async Task MoverColunas_SequenciasAleatorias_PreservaInvariantes()
    {
        var random = new Random(20250502);

        for (var sequencia = 0; sequencia < QuantidadeSequencias; sequencia++)
        {
            var quadro = await SemearColunasAsync();
            var esperados = quadro.Colunas.OrderBy(c => c.Posicao).Select(c => c.Id).ToList();
            var todosIds = esperados.OrderBy(id => id).ToArray();

            for (var movimento = 0; movimento < MovimentosPorSequencia; movimento++)
            {
                var indiceOrigem = random.Next(esperados.Count);
                var colunaId = esperados[indiceOrigem];
                esperados.RemoveAt(indiceOrigem);

                var indiceDestino = random.Next(esperados.Count + 1);
                var anteriorId = indiceDestino > 0 ? esperados[indiceDestino - 1] : (int?)null;
                var posteriorId = indiceDestino < esperados.Count ? esperados[indiceDestino] : (int?)null;

                using (var db = _banco.CriarContexto())
                {
                    var service = new ColunaService(db, new UsuarioAtualFixo(quadro.UsuarioId));
                    await service.MoverAsync(colunaId, new MoverColunaDto
                    {
                        ColunaAnteriorId = anteriorId,
                        ColunaPosteriorId = posteriorId
                    });
                }

                esperados.Insert(indiceDestino, colunaId);
                var persistidas = await LerColunasAsync(quadro.Id);
                var contexto = $"Sequência {sequencia}, movimento {movimento}";

                Assert.Equal(todosIds, persistidas.Select(coluna => coluna.Id).OrderBy(id => id).ToArray());
                Assert.Equal(esperados, persistidas.OrderBy(coluna => coluna.Posicao).Select(coluna => coluna.Id).ToArray());
                Assert.Equal(persistidas.Length, persistidas.Select(coluna => coluna.Posicao).Distinct().Count());
                Assert.True(persistidas.All(coluna => coluna.QuadroId == quadro.Id), contexto);
            }
        }
    }

    private async Task<Quadro> SemearCartoesAsync()
    {
        using var db = _banco.CriarContexto();
        return await Semente.QuadroComCartoesAsync(
            db,
            [1000, 2000, 3000],
            [1000, 2000, 3000],
            [1000, 2000, 3000]);
    }

    private async Task<Quadro> SemearColunasAsync()
    {
        using var db = _banco.CriarContexto();
        var posicoes = Enumerable.Range(1, 8).Select(indice => indice * Posicoes.Passo).ToArray();
        return await Semente.QuadroComColunasAsync(db, posicoes);
    }

    private async Task<(int Id, int ColunaId, long Posicao)[]> LerCartoesAsync(int quadroId)
    {
        using var db = _banco.CriarContexto();
        var cartoes = await db.Cartoes.AsNoTracking()
            .Where(cartao => cartao.Coluna.QuadroId == quadroId)
            .Select(cartao => new { cartao.Id, cartao.ColunaId, cartao.Posicao })
            .ToArrayAsync();
        return cartoes.Select(cartao => (cartao.Id, cartao.ColunaId, cartao.Posicao)).ToArray();
    }

    private async Task<(int Id, int QuadroId, long Posicao)[]> LerColunasAsync(int quadroId)
    {
        using var db = _banco.CriarContexto();
        var colunas = await db.Colunas.AsNoTracking()
            .Where(coluna => coluna.QuadroId == quadroId)
            .Select(coluna => new { coluna.Id, coluna.QuadroId, coluna.Posicao })
            .ToArrayAsync();
        return colunas.Select(coluna => (coluna.Id, coluna.QuadroId, coluna.Posicao)).ToArray();
    }
}
