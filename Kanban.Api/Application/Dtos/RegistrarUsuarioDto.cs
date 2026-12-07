using System.ComponentModel.DataAnnotations;

namespace Kanban.Api.Application.Dtos;

public class RegistrarUsuarioDto
{
    [Required(AllowEmptyStrings = false)]
    [StringLength(254)]
    [EmailAddress]
    [SemCaractereNulo]
    public string Email { get; set; } = string.Empty;

    // O teto de 128 evita que uma senha gigante vire trabalho caro de hash.
    [Required(AllowEmptyStrings = false)]
    [StringLength(128, MinimumLength = 10, ErrorMessage = "A senha deve ter entre 10 e 128 caracteres.")]
    [SemCaractereNulo]
    public string Senha { get; set; } = string.Empty;
}
