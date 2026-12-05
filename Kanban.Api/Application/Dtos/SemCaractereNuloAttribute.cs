using System.ComponentModel.DataAnnotations;

namespace Kanban.Api.Application.Dtos;

// O PostgreSQL não aceita o caractere nulo (U+0000) em texto. Recusamos na entrada, com 400,
// em vez de deixar o banco falhar e a API responder 500.
[AttributeUsage(AttributeTargets.Property)]
public sealed class SemCaractereNuloAttribute : ValidationAttribute
{
    public SemCaractereNuloAttribute() : base("O valor não pode conter o caractere nulo.") { }

    public override bool IsValid(object? value) =>
        value is not string texto || !texto.Contains('\0');
}
