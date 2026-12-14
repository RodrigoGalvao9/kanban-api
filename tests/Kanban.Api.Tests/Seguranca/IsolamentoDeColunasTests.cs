using System.Net;
using System.Net.Http.Json;
using Kanban.Api.Tests.Support;
using Xunit;

namespace Kanban.Api.Tests.Seguranca;

// A posse de uma coluna vem do quadro: quem não é dono do quadro não cria, edita, apaga nem move colunas dele.
// O usuário "Ana" é o do Client; a "Bia" é outro.
[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
[Trait("Categoria", "Seguranca")]
[Trait("Ameaca", "AutorizacaoPorDono")]
public class IsolamentoDeColunasTests : ApiTestBase
{
    private static string Mover(int colunaId) => $"/api/v1/colunas/{colunaId}/posicao";

    [Fact(DisplayName = "Criar coluna no quadro de outro usuário: 404, e nada é criado")]
    public async Task CriarColuna_NoQuadroDeOutroUsuario_Retorna404()
    {
        var quadroDaAna = await Client.CriarQuadroAsync("Trabalho");
        var bia = CriarOutroUsuario().Cliente;

        var resposta = await bia.PostAsJsonAsync(
            $"/api/v1/quadros/{quadroDaAna.Id}/colunas", new { nome = "Invasora", cor = 1 });

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        Assert.Empty((await Client.AbrirQuadroAsync(quadroDaAna.Id)).Colunas);
    }

    [Fact(DisplayName = "Editar, mover e apagar a coluna de outro usuário: 404, e a coluna fica intacta")]
    public async Task ColunaDeOutroUsuario_Retorna404_ENaoMuda()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");
        var coluna = await Client.CriarColunaAsync(quadro.Id, "A fazer");
        var bia = CriarOutroUsuario().Cliente;

        var editar = await bia.PutAsJsonAsync($"/api/v1/colunas/{coluna.Id}", new { nome = "Invadida", cor = 2 });
        var mover = await bia.PatchJsonAsync(
            Mover(coluna.Id), new { colunaAnteriorId = (int?)null, colunaPosteriorId = (int?)null });
        var apagar = await bia.DeleteAsync($"/api/v1/colunas/{coluna.Id}");

        Assert.Equal(HttpStatusCode.NotFound, editar.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, mover.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, apagar.StatusCode);

        var intacta = Assert.Single((await Client.AbrirQuadroAsync(quadro.Id)).Colunas);
        Assert.Equal("A fazer", intacta.Nome);
        Assert.Equal(1, intacta.Cor);
    }

    [Fact(DisplayName = "A coluna de outro usuário e uma coluna inexistente têm exatamente a mesma resposta")]
    public async Task ColunaAlheia_EIgualAColunaInexistente()
    {
        var quadro = await Client.CriarQuadroAsync("Trabalho");
        var coluna = await Client.CriarColunaAsync(quadro.Id, "A fazer");
        var bia = CriarOutroUsuario().Cliente;
        var inexistenteId = coluna.Id + 1000;
        var corpoDeMover = new { colunaAnteriorId = (int?)null, colunaPosteriorId = (int?)null };

        var respostas = new (string Nome, HttpResponseMessage Alheia, HttpResponseMessage Inexistente)[]
        {
            ("editar",
                await bia.PutAsJsonAsync($"/api/v1/colunas/{coluna.Id}", new { nome = "X", cor = 1 }),
                await bia.PutAsJsonAsync($"/api/v1/colunas/{inexistenteId}", new { nome = "X", cor = 1 })),
            ("mover",
                await bia.PatchJsonAsync(Mover(coluna.Id), corpoDeMover),
                await bia.PatchJsonAsync(Mover(inexistenteId), corpoDeMover)),
            ("apagar",
                await bia.DeleteAsync($"/api/v1/colunas/{coluna.Id}"),
                await bia.DeleteAsync($"/api/v1/colunas/{inexistenteId}")),
        };

        foreach (var (nome, alheia, inexistente) in respostas)
        {
            Assert.True(inexistente.StatusCode == alheia.StatusCode, $"{nome}: status diferente");
            Assert.True(
                await inexistente.Content.ReadAsStringAsync() == await alheia.Content.ReadAsStringAsync(),
                $"{nome}: corpo diferente");
        }
    }

    [Fact(DisplayName = "Mover usando como referência a coluna de outro usuário: 400, igual a uma coluna inexistente")]
    public async Task MoverColuna_ComReferenciaDeOutroUsuario_EIgualAInexistente()
    {
        var quadroDaAna = await Client.CriarQuadroAsync("Trabalho");
        var colunaDaAna = await Client.CriarColunaAsync(quadroDaAna.Id, "A fazer");

        var bia = CriarOutroUsuario().Cliente;
        var quadroDaBia = await bia.CriarQuadroAsync("Estudos");
        await bia.CriarColunaAsync(quadroDaBia.Id, "Lendo");
        var segundaDaBia = await bia.CriarColunaAsync(quadroDaBia.Id, "Lido");

        var comAlheia = await bia.PatchJsonAsync(
            Mover(segundaDaBia.Id), new { colunaAnteriorId = (int?)colunaDaAna.Id, colunaPosteriorId = (int?)null });
        var comInexistente = await bia.PatchJsonAsync(
            Mover(segundaDaBia.Id), new { colunaAnteriorId = (int?)(colunaDaAna.Id + 1000), colunaPosteriorId = (int?)null });

        Assert.Equal(HttpStatusCode.BadRequest, comAlheia.StatusCode);
        Assert.Equal(comInexistente.StatusCode, comAlheia.StatusCode);
        Assert.Equal(await comInexistente.Content.ReadAsStringAsync(), await comAlheia.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "Colunas de quadros de usuários diferentes podem ter o mesmo nome")]
    public async Task ColunasDeUsuariosDiferentes_PodemTerOMesmoNome()
    {
        var bia = CriarOutroUsuario().Cliente;
        var quadroDaAna = await Client.CriarQuadroAsync("Trabalho");
        var quadroDaBia = await bia.CriarQuadroAsync("Trabalho");

        var daAna = await Client.PostAsJsonAsync($"/api/v1/quadros/{quadroDaAna.Id}/colunas", new { nome = "A fazer", cor = 1 });
        var daBia = await bia.PostAsJsonAsync($"/api/v1/quadros/{quadroDaBia.Id}/colunas", new { nome = "A fazer", cor = 1 });

        Assert.Equal(HttpStatusCode.Created, daAna.StatusCode);
        Assert.Equal(HttpStatusCode.Created, daBia.StatusCode);
    }
}
