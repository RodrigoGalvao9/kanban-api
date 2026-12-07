using System.ComponentModel.DataAnnotations;

namespace Kanban.Api.Application;

public class JwtOptions
{
    public const string Secao = "Jwt";

    // Segredo de assinatura (HS256). Vem sempre do ambiente (Jwt__Key) e nunca do código;
    // a API não inicia sem ele.
    [Required(AllowEmptyStrings = false)]
    [MinLength(32, ErrorMessage = "A chave do JWT precisa ter pelo menos 32 caracteres.")]
    public string Key { get; set; } = string.Empty;

    // Valores fixos, nunca derivados do endereço do servidor: o token continua valendo se a URL mudar.
    [Required(AllowEmptyStrings = false)]
    public string Issuer { get; set; } = string.Empty;

    [Required(AllowEmptyStrings = false)]
    public string Audience { get; set; } = string.Empty;

    [Range(1, 1440)]
    public int MinutosDeValidade { get; set; } = 60;
}
