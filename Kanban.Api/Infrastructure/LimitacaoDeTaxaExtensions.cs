using System.Globalization;
using System.Net;
using System.Threading.RateLimiting;
using Kanban.Api.Application;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Kanban.Api.Infrastructure;

public static class LimitacaoDeTaxaExtensions
{
    public const string PoliticaLogin = "login";
    public const string PoliticaRegistro = "registro";

    // Limita por IP: um teto geral e dois limites mais apertados (login e cadastro), aplicados com
    // [EnableRateLimiting] no AuthController. Os valores vêm da configuração (LimitesDeTaxa) e são lidos de forma
    // preguiçosa, porque os testes a sobrescrevem depois do registro.
    public static IServiceCollection AddLimitacaoDeTaxa(this IServiceCollection services)
    {
        services.AddOptions<LimitesDeTaxaOptions>()
            .BindConfiguration(LimitesDeTaxaOptions.Secao)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddRateLimiter(_ => { });

        services.AddOptions<RateLimiterOptions>()
            .Configure<IOptions<LimitesDeTaxaOptions>>((limitador, configuracao) =>
            {
                var limites = configuracao.Value;

                limitador.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                limitador.OnRejected = EscreverRejeicaoAsync;

                limitador.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(contexto =>
                    RateLimitPartition.GetFixedWindowLimiter(ChaveDoCliente(contexto), _ => Janela(limites.Global)));

                limitador.AddPolicy(PoliticaLogin, contexto =>
                    RateLimitPartition.GetFixedWindowLimiter(ChaveDoCliente(contexto), _ => Janela(limites.Login)));

                limitador.AddPolicy(PoliticaRegistro, contexto =>
                    RateLimitPartition.GetFixedWindowLimiter(ChaveDoCliente(contexto), _ => Janela(limites.Registro)));
            });

        return services;
    }

    private static FixedWindowRateLimiterOptions Janela(RegraDeLimite regra) => new()
    {
        PermitLimit = regra.Limite,
        Window = TimeSpan.FromSeconds(regra.JanelaSegundos),
        QueueLimit = 0, // passou do limite, recusa na hora: nada de fila
        AutoReplenishment = true
    };

    // Quem é "o mesmo cliente". IPv4 vale pelo endereço inteiro. No IPv6, quem controla um bloco /64 tem
    // trilhões de endereços para trocar a cada tentativa, então todo o /64 conta como um cliente só.
    // Atrás de um proxy, este IP só é o do cliente de verdade se a API confiar nos cabeçalhos de encaminhamento
    // dele (UseForwardedHeaders); senão todo mundo aparece com o IP do proxy.
    internal static string ChaveDoCliente(HttpContext contexto)
    {
        var ip = contexto.Connection.RemoteIpAddress;
        if (ip is null)
            return "desconhecido";

        if (ip.IsIPv4MappedToIPv6)
            ip = ip.MapToIPv4();

        if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
            return "v6:" + Convert.ToHexString(ip.GetAddressBytes().AsSpan(0, 8));

        return ip.ToString();
    }

    private static async ValueTask EscreverRejeicaoAsync(OnRejectedContext contexto, CancellationToken cancellationToken)
    {
        var resposta = contexto.HttpContext.Response;

        if (contexto.Lease.TryGetMetadata(MetadataName.RetryAfter, out var espera))
        {
            var segundos = Math.Max(1, (int)Math.Ceiling(espera.TotalSeconds));
            resposta.Headers.RetryAfter = segundos.ToString(CultureInfo.InvariantCulture);
        }

        resposta.StatusCode = StatusCodes.Status429TooManyRequests;
        await resposta.WriteAsJsonAsync(new ProblemDetails
        {
            Status = StatusCodes.Status429TooManyRequests,
            Title = "Muitas requisições",
            Detail = "Houve requisições demais em pouco tempo. Aguarde alguns instantes e tente de novo."
        }, cancellationToken);
    }
}
