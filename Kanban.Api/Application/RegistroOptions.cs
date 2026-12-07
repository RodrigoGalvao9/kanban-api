namespace Kanban.Api.Application;

public class RegistroOptions
{
    public const string Secao = "Registro";

    // Permite fechar o cadastro de novos usuários (Registro__Habilitado=false) sem mudar o código.
    public bool Habilitado { get; set; } = true;
}
