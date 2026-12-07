using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.IdentityModel.JsonWebTokens;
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

    // Gera um token como a API gera; o parâmetro "ajustar" deixa o teste estragar o que quiser.
    public static string Gerar(
        int usuarioId,
        string email = "ana@exemplo.com",
        Action<SecurityTokenDescriptor>? ajustar = null,
        string? chave = null,
        string algoritmo = SecurityAlgorithms.HmacSha256)
    {
        var agora = DateTime.UtcNow;
        var descritor = new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Audience,
            IssuedAt = agora,
            NotBefore = agora,
            Expires = agora.AddMinutes(MinutosDeValidade),
            Subject = new ClaimsIdentity(new[]
            {
                new Claim("sub", usuarioId.ToString(CultureInfo.InvariantCulture)),
                new Claim("email", email)
            }),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(chave ?? Chave)),
                algoritmo)
        };

        ajustar?.Invoke(descritor);
        return new JsonWebTokenHandler().CreateToken(descritor);
    }

    // Token sem assinatura ("alg": "none"), com tudo o mais correto.
    public static string SemAssinatura(int usuarioId)
    {
        var cabecalho = Base64UrlEncoder.Encode("{\"alg\":\"none\",\"typ\":\"JWT\"}");
        return $"{cabecalho}.{CorpoCodificado(usuarioId)}.";
    }

    // Token HS512 assinado com a MESMA chave da API. Montado à mão porque o IdentityModel se recusa a gerar
    // HS512 com uma chave de menos de 512 bits, e o teste precisa justamente da chave certa: assim, a única coisa
    // errada no token é o algoritmo, e só a restrição de algoritmos da API pode barrá-lo.
    public static string ComHs512(int usuarioId)
    {
        var cabecalho = Base64UrlEncoder.Encode("{\"alg\":\"HS512\",\"typ\":\"JWT\"}");
        var dados = $"{cabecalho}.{CorpoCodificado(usuarioId)}";

        using var hmac = new HMACSHA512(Encoding.UTF8.GetBytes(Chave));
        var assinatura = Base64UrlEncoder.Encode(hmac.ComputeHash(Encoding.ASCII.GetBytes(dados)));

        return $"{dados}.{assinatura}";
    }

    private static string CorpoCodificado(int usuarioId) =>
        Base64UrlEncoder.Encode(JsonSerializer.Serialize(new
        {
            sub = usuarioId.ToString(CultureInfo.InvariantCulture),
            iss = Issuer,
            aud = Audience,
            exp = DateTimeOffset.UtcNow.AddMinutes(MinutosDeValidade).ToUnixTimeSeconds()
        }));

    // Troca o "sub" no corpo e mantém a assinatura antiga: o ataque clássico para se passar por outro usuário.
    public static string ComSubTrocado(string token, int outroUsuarioId)
    {
        var partes = token.Split('.');
        var corpo = JsonNode.Parse(Base64UrlEncoder.Decode(partes[1]))!.AsObject();
        corpo["sub"] = outroUsuarioId.ToString(CultureInfo.InvariantCulture);
        partes[1] = Base64UrlEncoder.Encode(corpo.ToJsonString());
        return string.Join('.', partes);
    }

    // Altera um caractere do meio da assinatura (o último pode mudar só bits sem uso e passar despercebido).
    public static string ComAssinaturaAdulterada(string token)
    {
        var partes = token.Split('.');
        var assinatura = partes[2].ToCharArray();
        assinatura[10] = assinatura[10] == 'A' ? 'B' : 'A';
        partes[2] = new string(assinatura);
        return string.Join('.', partes);
    }
}
