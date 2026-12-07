using System.ComponentModel.DataAnnotations;

namespace Kanban.Api.Application.Dtos;

public class EntrarDto
{
    [Required(AllowEmptyStrings = false)]
    [StringLength(254)]
    [SemCaractereNulo]
    public string Email { get; set; } = string.Empty;

    [Required(AllowEmptyStrings = false)]
    [StringLength(128)]
    [SemCaractereNulo]
    public string Senha { get; set; } = string.Empty;
}
