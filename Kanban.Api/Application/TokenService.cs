using System.Globalization;
using System.Security.Claims;
using System.Text;
using Kanban.Api.Application.Dtos;
using Kanban.Api.Domain;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Kanban.Api.Application;

public class TokenService
{
    private readonly JwtOptions _opcoes;
    private readonly TimeProvider _relogio;

    public TokenService(IOptions<JwtOptions> opcoes, TimeProvider relogio)
    {
        _opcoes = opcoes.Value;
        _relogio = relogio;
    }

    // O token leva só o necessário para identificar o usuário (sub e e-mail); nunca senha nem hash.
    public TokenDto Gerar(Usuario usuario)
    {
        var agora = _relogio.GetUtcNow().UtcDateTime;
        var expira = agora.AddMinutes(_opcoes.MinutosDeValidade);

        var descritor = new SecurityTokenDescriptor
        {
            Issuer = _opcoes.Issuer,
            Audience = _opcoes.Audience,
            IssuedAt = agora,
            NotBefore = agora,
            Expires = expira,
            Subject = new ClaimsIdentity(new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, usuario.Id.ToString(CultureInfo.InvariantCulture)),
                new Claim(JwtRegisteredClaimNames.Email, usuario.Email),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))
            }),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_opcoes.Key)),
                SecurityAlgorithms.HmacSha256)
        };

        var token = new JsonWebTokenHandler().CreateToken(descritor);
        return new TokenDto(token, "Bearer", expira);
    }
}
