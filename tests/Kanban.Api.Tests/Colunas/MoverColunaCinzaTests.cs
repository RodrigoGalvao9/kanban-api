using System.Net;
using System.Net.Http.Json;
using Kanban.Api.Application;
using Kanban.Api.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Kanban.Api.Tests.Colunas;

[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaCinza")]
public class MoverColunaCinzaTests : ApiTestBase
{
    [Fact(DisplayName = "Mover sem espaço entre vizinhas: o banco fica reindexado em 1, 2, 3 passos")]
    public async Task Mover_SemEspaco_ReindexaOBanco()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");
        var a = await Client.CriarColunaAsync(quadro.Id, "A");
        var b = await Client.CriarColunaAsync(quadro.Id, "B");
        var c = await Client.CriarColunaAsync(quadro.Id, "C");

        // Monta o cenário direto no banco: A e B ficam coladas (diferença de 1)
        await AlterarBancoAsync(async db =>
        {
            var colunaB = await db.Colunas.SingleAsync(x => x.Id == b.Id);
            colunaB.Posicao = a.Posicao + 1;
            await db.SaveChangesAsync();
        });

        var resposta = await Client.PatchJsonAsync(
            $"/api/v1/colunas/{c.Id}/posicao",
            new { colunaAnteriorId = a.Id, colunaPosteriorId = b.Id });

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);

        var noBanco = await LerBancoAsync(db => db.Colunas.AsNoTracking()
            .Where(x => x.QuadroId == quadro.Id)
            .OrderBy(x => x.Posicao)
            .Select(x => new { x.Nome, x.Posicao })
            .ToListAsync());

        Assert.Equal(new[] { "A", "C", "B" }, noBanco.Select(x => x.Nome));
        Assert.Equal(
            new[] { Posicoes.Passo, 2 * Posicoes.Passo, 3 * Posicoes.Passo },
            noBanco.Select(x => x.Posicao));
    }

    [Fact(DisplayName = "A posição devolvida pelo Mover é a mesma que ficou gravada no banco")]
    public async Task Mover_RespostaCoincideComOBanco()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");
        var a = await Client.CriarColunaAsync(quadro.Id, "A");
        var b = await Client.CriarColunaAsync(quadro.Id, "B");
        var d = await Client.CriarColunaAsync(quadro.Id, "D");

        var resposta = await Client.PatchJsonAsync(
            $"/api/v1/colunas/{d.Id}/posicao",
            new { colunaAnteriorId = a.Id, colunaPosteriorId = b.Id });

        var movida = await resposta.Content.ReadFromJsonAsync<ColunaDetalheResposta>();
        Assert.NotNull(movida);

        var noBanco = await LerBancoAsync(db => db.Colunas.AsNoTracking()
            .Where(x => x.Id == d.Id)
            .Select(x => x.Posicao)
            .SingleAsync());

        Assert.Equal(noBanco, movida.Posicao);
    }
}