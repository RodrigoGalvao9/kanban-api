using Kanban.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Kanban.Api.Application;
using Microsoft.AspNetCore.Mvc;
using System.Text.Encodings.Web;
using Kanban.Api.Domain;
using Microsoft.AspNetCore.Identity;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(opcoes =>
    opcoes.Limits.MaxRequestBodySize = 64 * 1024);

// Add services to the container.

builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = contexto =>
        {
            var erros = new Dictionary<string, string[]>();

            foreach (var (campo, entrada) in contexto.ModelState)
            {
                if (entrada is null || entrada.Errors.Count == 0)
                    continue;

                // Erros do leitor de JSON trazem nomes de tipos e posições internas:
                // trocamos por um texto genérico. Os de validação ("o nome é obrigatório") ficam.
                var ehErroDeJson = campo.StartsWith('$');
                erros[campo] = entrada.Errors
                    .Select(e => ehErroDeJson || e.Exception is not null
                        ? "O valor informado é inválido."
                        : e.ErrorMessage)
                    .Distinct()
                    .ToArray();
            }

            var problema = new ValidationProblemDetails(erros)
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Requisição inválida"
            };

            return new BadRequestObjectResult(problema)
            {
                ContentTypes = { "application/problem+json" }
            };
        };
    })
    .AddJsonOptions(options =>
    {
        // Escapa caracteres sensíveis a HTML no JSON serializado, como < e >.
        options.JsonSerializerOptions.Encoder = JavaScriptEncoder.Default;
    });

// WriteAsJsonAsync usa as opções de JSON HTTP, separadas das opções do MVC.
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Encoder = JavaScriptEncoder.Default;
});
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi(options => options.AddEsquemaBearer());

// Configuração do JWT: a chave vem do ambiente e a API se recusa a iniciar sem ela (ou com uma chave curta).
// As opções são lidas de forma preguiçosa porque os testes sobrescrevem a configuração depois deste ponto.
builder.Services.AddOptions<JwtOptions>()
    .Bind(builder.Configuration.GetSection(JwtOptions.Secao))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddOptions<RegistroOptions>()
    .Bind(builder.Configuration.GetSection(RegistroOptions.Secao));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IPasswordHasher<Usuario>, PasswordHasher<Usuario>>();
builder.Services.AddLimitacaoDeTaxa();
builder.Services.AddAutenticacaoJwt();
builder.Services.AddScoped<TokenService>();
builder.Services.AddScoped<AuthService>();

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IUsuarioAtual, UsuarioAtual>();
builder.Services.AddScoped<QuadroService>();
builder.Services.AddScoped<ColunaService>();
builder.Services.AddScoped<CartaoService>();
builder.Services.AddDbContext<KanbanDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default")));
builder.Services.AddExceptionHandler<ExcecaoGlobalHandler>();
builder.Services.AddProblemDetails();

builder.Services.AddCors(options =>
{
    options.AddPolicy("front", policy =>
        policy.WithOrigins("http://localhost:4200")
              .AllowAnyHeader()
              .AllowAnyMethod());
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.UseSwaggerUI(o =>
    {
        o.SwaggerEndpoint("/openapi/v1.json", "Kanban API v1");
        // Guarda o token no navegador; sem isso, recarregar a página obriga a informá-lo de novo
        o.EnablePersistAuthorization();
    });
}

app.Use(async (context, next) =>
{
    // OnStarting roda logo antes de os cabeçalhos serem enviados. Isso importa porque
    // o tratador de exceções limpa a resposta; um cabeçalho colocado direto aqui se perderia
    // nos erros 404, 409 e 500.
    context.Response.OnStarting(() =>
    {
        context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        return Task.CompletedTask;
    });

    await next();
});

app.UseCors("front");
app.UseExceptionHandler();
app.UseHttpsRedirection();
// Antes da autenticação: quem erra a senha em série é barrado sem gastar o hash de cada tentativa
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

public partial class Program { }