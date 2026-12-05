using Npgsql;
using Testcontainers.PostgreSql;

namespace Kanban.Api.Tests.Support;

// Um servidor Postgres para toda a execução dos testes; cada fábrica recebe um banco novo dentro dele.
//
// - Sem configuração: sobe um container descartável com Testcontainers (precisa de Docker).
// - Com KANBAN_TEST_POSTGRES: usa esse servidor (connection string de um usuário que possa
//   criar bancos). É o que o CI faz, e também o jeito de rodar o Stryker sem um container por processo.
internal static class PostgresDeTeste
{
    public const string PrefixoDosBancos = "kanban_test_";

    private static readonly object Trava = new();
    private static readonly Lazy<string> Admin = new(Iniciar, LazyThreadSafetyMode.ExecutionAndPublication);

    private static string Iniciar()
    {
        var externo = Environment.GetEnvironmentVariable("KANBAN_TEST_POSTGRES");
        if (!string.IsNullOrWhiteSpace(externo))
            return externo;

        PostgreSqlContainer container;
        try
        {
            container = new PostgreSqlBuilder().WithImage("postgres:17").Build();
            container.StartAsync().GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                "Não foi possível iniciar o Postgres dos testes com Testcontainers (o Docker está acessível a este processo?). " +
                "Rode os testes onde o Docker estiver, ou aponte um servidor existente com a variável de ambiente " +
                "KANBAN_TEST_POSTGRES (ex.: Host=localhost;Port=5433;Database=postgres;Username=postgres;Password=postgres).",
                ex);
        }

        // O Testcontainers também remove o container quando o processo termina (Ryuk);
        // isto é só um reforço para o caso de o Ryuk estar desligado.
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            try { container.DisposeAsync().AsTask().GetAwaiter().GetResult(); }
            catch { /* melhor esforço */ }
        };

        return container.GetConnectionString();
    }

    // Cria um banco vazio e devolve a connection string dele.
    public static string CriarBancoNovo()
    {
        var nome = $"{PrefixoDosBancos}{Guid.NewGuid():N}";

        // Sem pool de conexões: cada banco de teste teria o seu próprio pool, e as conexões ociosas
        // (que o Npgsql mantém por minutos) esgotariam o limite de 100 clientes do Postgres.
        // Sem pool, a conexão fecha assim que o teste termina de usá-la.
        var conexaoAdmin = new NpgsqlConnectionStringBuilder(Admin.Value) { Pooling = false }.ConnectionString;

        // CREATE DATABASE copia o template1 e pode falhar se outro CREATE DATABASE estiver em
        // andamento (55006). Serializamos dentro do processo e tentamos de novo entre processos.
        lock (Trava)
        {
            for (var tentativa = 1; ; tentativa++)
            {
                try
                {
                    using var conexao = new NpgsqlConnection(conexaoAdmin);
                    conexao.Open();
                    using var comando = conexao.CreateCommand();
                    comando.CommandText = $"CREATE DATABASE \"{nome}\"";
                    comando.ExecuteNonQuery();
                    break;
                }
                catch (PostgresException ex) when (tentativa < 10 && ex.SqlState == PostgresErrorCodes.ObjectInUse)
                {
                    Thread.Sleep(200 * tentativa);
                }
            }
        }

        return new NpgsqlConnectionStringBuilder(Admin.Value)
        {
            Database = nome,
            Pooling = false
        }.ConnectionString;
    }
}
