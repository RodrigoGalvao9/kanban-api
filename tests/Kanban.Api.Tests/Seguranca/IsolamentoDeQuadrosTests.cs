using System.Net;
using System.Net.Http.Json;
using Kanban.Api.Tests.Support;
using Xunit;

namespace Kanban.Api.Tests.Seguranca;

// Cada usuário só enxerga e só altera os próprios quadros. O usuário "Ana" é o do Client; a "Bia" é outro.
[Trait("Camada", "Http")]
[Trait("Tecnica", "CaixaPreta")]
[Trait("Categoria", "Seguranca")]
[Trait("Ameaca", "AutorizacaoPorDono")]
public class IsolamentoDeQuadrosTests : ApiTestBase
{
    private const string Quadros = "/api/v1/quadros";

    [Fact(DisplayName = "Listar: cada usuário vê só os próprios quadros")]
    public async Task Listar_CadaUsuarioVeSoOsSeus()
    {
        var bia = CriarOutroUsuario().Cliente;
        await Client.CriarQuadroAsync("Quadro da Ana");
        await bia.CriarQuadroAsync("Quadro da Bia");

        var daAna = await Client.GetFromJsonAsync<List<QuadroResposta>>(Quadros);
        var daBia = await bia.GetFromJsonAsync<List<QuadroResposta>>(Quadros);

        Assert.Equal(new[] { "Quadro da Ana" }, daAna!.Select(q => q.Nome));
        Assert.Equal(new[] { "Quadro da Bia" }, daBia!.Select(q => q.Nome));
    }

    [Fact(DisplayName = "Abrir, editar e apagar o quadro de outro usuário: 404, e o quadro fica intacto")]
    public async Task QuadroDeOutroUsuario_Retorna404_ENaoMuda()
    {
        var quadroDaAna = await Client.CriarQuadroAsync("Trabalho");
        var bia = CriarOutroUsuario().Cliente;

        var abrir = await bia.GetAsync($"{Quadros}/{quadroDaAna.Id}");
        var editar = await bia.PutAsJsonAsync($"{Quadros}/{quadroDaAna.Id}", new { nome = "Invadido", cor = 2 });
        var apagar = await bia.DeleteAsync($"{Quadros}/{quadroDaAna.Id}");

        Assert.Equal(HttpStatusCode.NotFound, abrir.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, editar.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, apagar.StatusCode);

        var intacto = await Client.AbrirQuadroAsync(quadroDaAna.Id);
        Assert.Equal("Trabalho", intacto.Nome);
        Assert.Equal(1, intacto.Cor);
    }

    [Fact(DisplayName = "O quadro de outro usuário e um quadro inexistente têm exatamente a mesma resposta")]
    public async Task QuadroAlheio_EhIgualAQuadroInexistente()
    {
        var quadroDaAna = await Client.CriarQuadroAsync("Trabalho");
        var bia = CriarOutroUsuario().Cliente;

        var alheio = await bia.GetAsync($"{Quadros}/{quadroDaAna.Id}");
        var inexistente = await bia.GetAsync($"{Quadros}/{quadroDaAna.Id + 1000}");

        Assert.Equal(inexistente.StatusCode, alheio.StatusCode);
        Assert.Equal(await inexistente.Content.ReadAsStringAsync(), await alheio.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "O mesmo nome de quadro é permitido para usuários diferentes e recusado dentro do mesmo usuário")]
    public async Task NomeDeQuadro_EUnicoPorUsuario()
    {
        var bia = CriarOutroUsuario().Cliente;

        var daAna = await Client.PostAsJsonAsync(Quadros, new { nome = "Trabalho", cor = 1 });
        var daBia = await bia.PostAsJsonAsync(Quadros, new { nome = "Trabalho", cor = 1 });
        var repetidoDaAna = await Client.PostAsJsonAsync(Quadros, new { nome = "Trabalho", cor = 1 });

        Assert.Equal(HttpStatusCode.Created, daAna.StatusCode);
        Assert.Equal(HttpStatusCode.Created, daBia.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, repetidoDaAna.StatusCode);
    }

    [Fact(DisplayName = "Editar: renomear para um nome que só outro usuário usa é permitido")]
    public async Task Editar_NomeUsadoPorOutroUsuario_EhPermitido()
    {
        var bia = CriarOutroUsuario().Cliente;
        await Client.CriarQuadroAsync("Trabalho");
        var daBia = await bia.CriarQuadroAsync("Estudos");

        var resposta = await bia.PutAsJsonAsync($"{Quadros}/{daBia.Id}", new { nome = "Trabalho", cor = 1 });

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    [Fact(DisplayName = "Editar: renomear para um nome que o próprio usuário já usa continua dando 409")]
    public async Task Editar_NomeJaUsadoPeloProprioUsuario_Retorna409()
    {
        await Client.CriarQuadroAsync("Trabalho");
        var estudos = await Client.CriarQuadroAsync("Estudos");

        var resposta = await Client.PutAsJsonAsync($"{Quadros}/{estudos.Id}", new { nome = "Trabalho", cor = 1 });

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
    }
}
