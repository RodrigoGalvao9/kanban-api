using System.Net;
using System.Net.Http.Json;
using Kanban.Api.Application;
using Kanban.Api.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Kanban.Api.Tests.Cartoes;

[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaCinza")]
public class MoverCartaoCinzaTests : ApiTestBase
{
    private Task<HttpResponseMessage> MoverAsync(
        int cartaoId, int colunaDestinoId, int? anteriorId, int? posteriorId) =>
        Client.PatchJsonAsync(
            $"/api/v1/cartoes/{cartaoId}/posicao",
            new { colunaDestinoId, cartaoAnteriorId = anteriorId, cartaoPosteriorId = posteriorId });

    [Fact(DisplayName = "Mover sem espaço entre vizinhos: o banco do destino fica reindexado em 1, 2, 3 passos")]
    public async Task Mover_SemEspaco_ReindexaOBancoDoDestino()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");
        var todo = await Client.CriarColunaAsync(quadro.Id, "Todo");
        var doing = await Client.CriarColunaAsync(quadro.Id, "Doing");
        var a = await Client.CriarCartaoAsync(todo.Id, "A");
        var x = await Client.CriarCartaoAsync(doing.Id, "X");
        var y = await Client.CriarCartaoAsync(doing.Id, "Y");

        // Monta o cenário direto no banco: X e Y ficam coladas (diferença de 1)
        await AlterarBancoAsync(async db =>
        {
            var cartaoY = await db.Cartoes.SingleAsync(c => c.Id == y.Id);
            cartaoY.Posicao = x.Posicao + 1;
            await db.SaveChangesAsync();
        });

        var resposta = await MoverAsync(a.Id, doing.Id, anteriorId: x.Id, posteriorId: y.Id);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);

        var noBanco = await LerBancoAsync(db => db.Cartoes.AsNoTracking()
            .Where(c => c.ColunaId == doing.Id)
            .OrderBy(c => c.Posicao)
            .Select(c => new { c.Nome, c.Posicao })
            .ToListAsync());

        Assert.Equal(new[] { "X", "A", "Y" }, noBanco.Select(c => c.Nome));
        Assert.Equal(
            new[] { Posicoes.Passo, 2 * Posicoes.Passo, 3 * Posicoes.Passo },
            noBanco.Select(c => c.Posicao));
    }

    [Fact(DisplayName = "A coluna e a posição devolvidas pelo Mover são as mesmas gravadas no banco")]
    public async Task Mover_RespostaCoincideComOBanco()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");
        var todo = await Client.CriarColunaAsync(quadro.Id, "Todo");
        var doing = await Client.CriarColunaAsync(quadro.Id, "Doing");
        var a = await Client.CriarCartaoAsync(todo.Id, "A");
        var x = await Client.CriarCartaoAsync(doing.Id, "X");
        var y = await Client.CriarCartaoAsync(doing.Id, "Y");

        var resposta = await MoverAsync(a.Id, doing.Id, anteriorId: x.Id, posteriorId: y.Id);

        var movido = await resposta.Content.ReadFromJsonAsync<CartaoDetalheResposta>();
        Assert.NotNull(movido);

        var noBanco = await LerBancoAsync(db => db.Cartoes.AsNoTracking()
            .Where(c => c.Id == a.Id)
            .Select(c => new { c.ColunaId, c.Posicao })
            .SingleAsync());

        Assert.Equal(noBanco.ColunaId, movido.ColunaId);
        Assert.Equal(noBanco.Posicao, movido.Posicao);
    }

    [Fact(DisplayName = "Um movimento recusado com 409 não altera coluna nem posição no banco")]
    public async Task Mover_RecusadoPorConflito_NaoAlteraOBanco()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");
        var todo = await Client.CriarColunaAsync(quadro.Id, "Todo");
        var doing = await Client.CriarColunaAsync(quadro.Id, "Doing");
        var a = await Client.CriarCartaoAsync(todo.Id, "A");
        await Client.CriarCartaoAsync(doing.Id, "A"); // mesmo nome no destino

        var resposta = await MoverAsync(a.Id, doing.Id, anteriorId: null, posteriorId: null);

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);

        var noBanco = await LerBancoAsync(db => db.Cartoes.AsNoTracking()
            .Where(c => c.Id == a.Id)
            .Select(c => new { c.ColunaId, c.Posicao })
            .SingleAsync());

        Assert.Equal(todo.Id, noBanco.ColunaId);
        Assert.Equal(a.Posicao, noBanco.Posicao);
    }
}