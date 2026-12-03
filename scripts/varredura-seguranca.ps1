# Varredura estatica simples: procura padroes de risco no codigo da API.
# Uso (na raiz do repositorio):
#   powershell -ExecutionPolicy Bypass -File scripts/varredura-seguranca.ps1

$arquivos = Get-ChildItem Kanban.Api -Recurse -Include *.cs, *.json |
    Where-Object { $_.FullName -notmatch '\\(bin|obj|Migrations)\\' }

$verificacoes = @(
    @{ Nome = 'SQL escrito na mao';        Padrao = 'FromSql|ExecuteSql|SqlQuery' },
    @{ Nome = 'Segredos no codigo';        Padrao = 'password|passwd|secret|api[_-]?key|bearer|(?<!Cancellation)Token' },
    @{ Nome = 'CORS permissivo';           Padrao = 'AllowAnyOrigin|AllowCredentials|SetIsOriginAllowed' },
    @{ Nome = 'Desserializacao insegura';  Padrao = 'TypeNameHandling|BinaryFormatter' },
    @{ Nome = 'Execucao de processos';     Padrao = 'Process\.Start|Runtime\.Exec' }
)

$falhou = $false
foreach ($v in $verificacoes) {
    $achados = $arquivos | Select-String -Pattern $v.Padrao
    if ($achados) {
        $falhou = $true
        Write-Host "ATENCAO: $($v.Nome)" -ForegroundColor Yellow
        $achados | ForEach-Object { Write-Host "  $($_.Path):$($_.LineNumber)  $($_.Line.Trim())" }
    }
    else {
        Write-Host "ok: $($v.Nome)" -ForegroundColor Green
    }
}

if ($falhou) { exit 1 }