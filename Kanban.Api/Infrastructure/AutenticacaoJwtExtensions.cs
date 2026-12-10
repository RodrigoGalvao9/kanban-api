using System.Text;
using Kanban.Api.Application;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Kanban.Api.Infrastructure;

public static class AutenticacaoJwtExtensions
{
    // Valida o token enviado em "Authorization: Bearer ...". Os parâmetros saem das opções do JWT,
    // lidas de forma preguiçosa (como as demais) porque os testes sobrescrevem a configuração depois do registro.
    public static IServiceCollection AddAutenticacaoJwt(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
            {
                var opcoes = jwt.Value;

                // Mantém os nomes originais dos claims (sub, email) em vez de convertê-los para os do .NET
                bearer.MapInboundClaims = false;

                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = opcoes.Issuer,
                    ValidateAudience = true,
                    ValidAudience = opcoes.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(opcoes.Key)),
                    RequireSignedTokens = true,
                    RequireExpirationTime = true,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    // Só HS256: recusa "alg: none" e qualquer outro algoritmo
                    ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 }
                };

                bearer.Events = new JwtBearerEvents
                {
                    OnChallenge = async contexto =>
                    {
                        // Resposta única, sem dizer por que o token foi recusado (expirado, assinatura inválida...)
                        contexto.HandleResponse();
                        contexto.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        contexto.Response.Headers.WWWAuthenticate = "Bearer";
                        await contexto.Response.WriteAsJsonAsync(new ProblemDetails
                        {
                            Status = StatusCodes.Status401Unauthorized,
                            Title = "Não autenticado",
                            Detail = "Credenciais ausentes ou inválidas."
                        });
                    }
                };
            });

        // Política padrão: toda rota exige um usuário autenticado, a menos que declare [AllowAnonymous].
        // Assim, uma rota nova nasce protegida; esquecer um atributo não abre uma brecha.
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        return services;
    }
}
