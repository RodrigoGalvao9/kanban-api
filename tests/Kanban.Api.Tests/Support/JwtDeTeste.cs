using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Kanban.Api.Tests.Support;

// Configuração de JWT usada pela fábrica de testes e pelos testes que conferem tokens.
public static class JwtDeTeste
{
    public const string Chave = "chave-de-teste-com-mais-de-trinta-e-dois-caracteres";
    public const string Issuer = "issuer-de-teste";
    public const string Audience = "audience-de-teste";
    public const int MinutosDeValidade = 5;

    public static TokenValidationParameters Parametros() => new()
    {
        ValidateIssuer = true,
        ValidIssuer = Issuer,
        ValidateAudience = true,
        ValidAudience = Audience,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Chave)),
        ValidateLifetime = true,
        ClockSkew = TimeSpan.Zero,
        ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 }
    };
}
