using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Options;

namespace Kanban.Api.Application;

// Quantas requisições cada cliente (IP) pode fazer numa janela de tempo. Passou do limite, recebe 429.
public class LimitesDeTaxaOptions
{
    public const string Secao = "LimitesDeTaxa";

    // Teto geral, para qualquer rota: é só uma proteção contra abuso de volume
    [ValidateObjectMembers]
    public RegraDeLimite Global { get; set; } = new() { Limite = 300, JanelaSegundos = 60 };

    // Login: o limite que importa contra tentativa de adivinhar senha
    [ValidateObjectMembers]
    public RegraDeLimite Login { get; set; } = new() { Limite = 10, JanelaSegundos = 300 };

    // Cadastro: segura quem tenta criar contas em massa
    [ValidateObjectMembers]
    public RegraDeLimite Registro { get; set; } = new() { Limite = 5, JanelaSegundos = 3600 };
}

public class RegraDeLimite
{
    [Range(1, 1_000_000)]
    public int Limite { get; set; }

    [Range(1, 86_400)]
    public int JanelaSegundos { get; set; }
}
