using System.Text.Encodings.Web;
using System.Text.Json;
using Kanban.Api.Application.Excecoes;
using Kanban.Api.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using HttpJsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace Kanban.Api.Tests.Seguranca;

[Trait("Camada", "Http")]
[Trait("Categoria", "Seguranca")]
public class ExcecaoGlobalHandlerTests
{
    [Fact(DisplayName = "Handler escapa marcação em detalhes serializados no JSON bruto")]
    public async Task Handler_EscapaMarcacaoNoJsonBruto()
    {
        var servicos = new ServiceCollection();
        servicos.Configure<HttpJsonOptions>(options =>
            options.SerializerOptions.Encoder = JavaScriptEncoder.Default);
        using var provedor = servicos.BuildServiceProvider();

        var handler = ActivatorUtilities.CreateInstance<ExcecaoGlobalHandler>(provedor);
        var contexto = new DefaultHttpContext { RequestServices = provedor };
        await using var corpo = new MemoryStream();
        contexto.Response.Body = corpo;

        const string detalheHostil = "<img src=x onerror=alert(1)>";
        var tratado = await handler.TryHandleAsync(
            contexto,
            new RequisicaoInvalidaException(detalheHostil),
            CancellationToken.None);

        Assert.True(tratado);
        Assert.Equal(StatusCodes.Status400BadRequest, contexto.Response.StatusCode);

        corpo.Position = 0;
        using var leitor = new StreamReader(corpo);
        var texto = await leitor.ReadToEndAsync();

        Assert.DoesNotContain("<", texto);
        Assert.DoesNotContain(">", texto);
        Assert.Equal(
            detalheHostil,
            JsonDocument.Parse(texto).RootElement.GetProperty("detail").GetString());
    }
}
