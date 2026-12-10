using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Kanban.Api.Infrastructure;

public static class OpenApiSegurancaExtensions
{
    private const string EsquemaBearer = "Bearer";

    // Declara no documento OpenAPI que a API usa token Bearer (JWT). É isso que faz o Swagger UI mostrar o
    // botão "Authorize" e enviar o cabeçalho Authorization nas chamadas feitas por ele.
    //
    // A exigência é global (vale para toda operação); as operações marcadas com [AllowAnonymous] (registrar e
    // entrar) a dispensam. Só descreve a API: quem barra requisições sem token é a política de autorização.
    public static OpenApiOptions AddEsquemaBearer(this OpenApiOptions options)
    {
        // Os transformadores de operação rodam antes dos de documento
        options.AddOperationTransformer((operacao, contexto, cancellationToken) =>
        {
            var anonima = contexto.Description.ActionDescriptor.EndpointMetadata?
                .OfType<IAllowAnonymous>().Any() == true;

            if (anonima)
            {
                // Uma exigência vazia ("security": [{}]) é o jeito de dizer "esta operação dispensa o token"
                // sobrepondo a exigência global. Uma lista vazia ("[]") nem chegaria a ser escrita no documento.
                operacao.Security = new List<OpenApiSecurityRequirement> { new() };
            }

            return Task.CompletedTask;
        });

        options.AddDocumentTransformer((documento, contexto, cancellationToken) =>
        {
            documento.Components ??= new OpenApiComponents();
            documento.Components.SecuritySchemes = new Dictionary<string, IOpenApiSecurityScheme>
            {
                [EsquemaBearer] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    In = ParameterLocation.Header,
                    Description = "Token devolvido por POST /api/v1/auth/entrar. Informe só o token, sem a palavra Bearer."
                }
            };

            documento.Security ??= new List<OpenApiSecurityRequirement>();
            documento.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(EsquemaBearer, documento)] = new List<string>()
            });

            return Task.CompletedTask;
        });

        return options;
    }
}
