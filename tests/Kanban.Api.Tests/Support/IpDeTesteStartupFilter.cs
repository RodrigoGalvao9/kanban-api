using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Kanban.Api.Tests.Support;

// O servidor de teste não tem IP de cliente. Este filtro deixa o teste escolher um, pelo cabeçalho X-IP-De-Teste,
// para provar que cada IP tem o seu próprio limite. Só existe nos testes.
public sealed class IpDeTesteStartupFilter : IStartupFilter
{
    public const string Cabecalho = "X-IP-De-Teste";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use(async (contexto, proximo) =>
        {
            if (contexto.Request.Headers.TryGetValue(Cabecalho, out var valor) && IPAddress.TryParse(valor.ToString(), out var ip))
                contexto.Connection.RemoteIpAddress = ip;

            await proximo();
        });

        next(app);
    };
}
