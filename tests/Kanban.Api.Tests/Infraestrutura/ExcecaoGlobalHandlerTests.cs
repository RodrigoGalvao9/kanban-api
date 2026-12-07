using System.Text.Json;
using Kanban.Api.Application.Excecoes;
using Kanban.Api.Domain;
using Kanban.Api.Infrastructure;
using Kanban.Api.Tests.Support;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using HttpJsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;
using Xunit;

namespace Kanban.Api.Tests.Infraestrutura;

[Trait("Camada", "Infraestrutura")]
[Trait("Tecnica", "CaixaBranca")]
[Trait("Categoria", "Seguranca")]
[Trait("Ameaca", "ExposicaoDeInformacao")]
public class ExcecaoGlobalHandlerTests
{
    private const string MensagemInterna = "detalhe interno que nao pode vazar";

    private static async Task<(bool Tratada, int Status, string Corpo)> ExecutarAsync(Exception excecao)
    {
        var servicos = new ServiceCollection();
        servicos.Configure<HttpJsonOptions>(_ => { });
        using var provedor = servicos.BuildServiceProvider();
        var contexto = new DefaultHttpContext
        {
            RequestServices = provedor
        };
        contexto.Response.Body = new MemoryStream();

        var handler = ActivatorUtilities.CreateInstance<ExcecaoGlobalHandler>(provedor);
        var tratada = await handler
            .TryHandleAsync(contexto, excecao, CancellationToken.None);

        contexto.Response.Body.Position = 0;
        var corpo = await new StreamReader(contexto.Response.Body).ReadToEndAsync();
        return (tratada, contexto.Response.StatusCode, corpo);
    }

    [Theory(DisplayName = "Erro de requisição do servidor devolve o status original, sem repassar a mensagem interna")]
    [InlineData(400)]
    [InlineData(413)]
    [InlineData(431)]
    public async Task ErroDoServidor_DevolveOStatusOriginal(int status)
    {
        var (tratada, statusDevolvido, corpo) = await ExecutarAsync(
            new BadHttpRequestException(MensagemInterna, status));

        Assert.True(tratada);
        Assert.Equal(status, statusDevolvido);
        Assert.DoesNotContain(MensagemInterna, corpo);
        Assert.Equal(status, JsonDocument.Parse(corpo).RootElement.GetProperty("status").GetInt32());
    }

    [Fact(DisplayName = "Conflito devolve detalhe genérico sem expor mensagem específica")]
    public async Task Conflito_DevolveDetalheGenerico()
    {
        var (tratada, status, corpo) = await ExecutarAsync(
            new ConflitoException("Já existe um cartão com esse nome nesta coluna."));

        Assert.True(tratada);
        Assert.Equal(StatusCodes.Status409Conflict, status);
        var detalhe = JsonDocument.Parse(corpo).RootElement.GetProperty("detail").GetString();
        Assert.Equal("Já existe um recurso com os dados informados.", detalhe);
        Assert.DoesNotContain("cartão", corpo);
    }

    [Fact(DisplayName = "Violação de índice único do banco devolve 409 com detalhe genérico")]
    public async Task ViolacaoDeUnicidadeDoBanco_Retorna409()
    {
        // Erro real do Postgres: dois quadros com o mesmo nome, ignorando a checagem prévia do service
        using var banco = new BancoDeTeste();
        int usuarioId;
        using (var db = banco.CriarContexto())
        {
            var usuario = Semente.NovoUsuario();
            db.Quadros.Add(new Quadro { Nome = "Repetido", Cor = Cor.Cor1, Usuario = usuario });
            await db.SaveChangesAsync();
            usuarioId = usuario.Id;
        }

        DbUpdateException erro;
        using (var db = banco.CriarContexto())
        {
            db.Quadros.Add(new Quadro { Nome = "Repetido", Cor = Cor.Cor1, UsuarioId = usuarioId });
            erro = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }

        var (tratada, status, corpo) = await ExecutarAsync(erro);

        Assert.True(tratada);
        Assert.Equal(StatusCodes.Status409Conflict, status);
        var detalhe = JsonDocument.Parse(corpo).RootElement.GetProperty("detail").GetString();
        Assert.Equal("Já existe um recurso com os dados informados.", detalhe);
        Assert.DoesNotContain("Repetido", corpo);
        Assert.DoesNotContain("IX_Quadros_Nome", corpo);
    }

    [Fact(DisplayName = "Outro erro de gravação do banco não é tratado pelo handler (segue para o 500 padrão)")]
    public async Task ErroDeGravacaoQueNaoEUnicidade_NaoETratado()
    {
        var (tratada, _, corpo) = await ExecutarAsync(new DbUpdateException("falha qualquer"));

        Assert.False(tratada);
        Assert.Empty(corpo);
    }

    [Fact(DisplayName = "Credenciais inválidas devolvem 401 com mensagem genérica")]
    public async Task CredenciaisInvalidas_Retorna401()
    {
        var (tratada, status, corpo) = await ExecutarAsync(new CredenciaisInvalidasException());

        Assert.True(tratada);
        Assert.Equal(StatusCodes.Status401Unauthorized, status);
        var detalhe = JsonDocument.Parse(corpo).RootElement.GetProperty("detail").GetString();
        Assert.Equal("E-mail ou senha inválidos.", detalhe);
    }

    [Fact(DisplayName = "Sessão inválida devolve 401")]
    public async Task SessaoInvalida_Retorna401()
    {
        var (tratada, status, corpo) = await ExecutarAsync(new SessaoInvalidaException());

        Assert.True(tratada);
        Assert.Equal(StatusCodes.Status401Unauthorized, status);
        var detalhe = JsonDocument.Parse(corpo).RootElement.GetProperty("detail").GetString();
        Assert.Equal("Sessão inválida.", detalhe);
    }

    [Fact(DisplayName = "Cadastro desabilitado devolve 403")]
    public async Task CadastroDesabilitado_Retorna403()
    {
        var (tratada, status, _) = await ExecutarAsync(new CadastroDesabilitadoException());

        Assert.True(tratada);
        Assert.Equal(StatusCodes.Status403Forbidden, status);
    }

    [Fact(DisplayName = "Exceção desconhecida não é tratada pelo handler (segue para o 500 padrão)")]
    public async Task ExcecaoDesconhecida_NaoETratada()
    {
        var (tratada, _, corpo) = await ExecutarAsync(new InvalidOperationException(MensagemInterna));

        Assert.False(tratada);
        Assert.Empty(corpo);
    }
}