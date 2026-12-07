using System.Globalization;
using System.Security.Claims;

namespace Kanban.Api.Infrastructure;

public static class ClaimsPrincipalExtensions
{
    // Com MapInboundClaims desligado, o identificador do usuário continua no claim "sub" do token.
    // Só números inteiros positivos valem; qualquer outra coisa é tratada como ausente.
    public static int? ObterUsuarioId(this ClaimsPrincipal principal)
    {
        var sub = principal.FindFirst("sub")?.Value;

        return int.TryParse(sub, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0
            ? id
            : null;
    }
}
