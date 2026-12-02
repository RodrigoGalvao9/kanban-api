namespace Kanban.Api.Tests.Support;

public static class Payloads
{
    public static readonly string[] Sql =
    {
        "'; DROP TABLE Quadros;--",
        "' OR '1'='1",
        "\" OR \"\"=\"",
        "1; DELETE FROM Cartoes; --",
        "Robert'); DROP TABLE Colunas;--",
        "' UNION SELECT Nome FROM Quadros --",
        "\\' OR 1=1 --",
        "admin'--",
        "%27%20OR%201%3D1"
    };

    public static readonly string[] Html =
    {
        "<script>alert(1)</script>",
        "<img src=x onerror=alert(1)>",
        "\"><svg/onload=alert(1)>",
        "javascript:alert(1)",
        "<b>negrito</b>",
        "&lt;script&gt;alert(1)&lt;/script&gt;",
        "{{7*7}}",
        "${7*7}",
        "<a href=\"https://exemplo.com\">link</a>"
    };

    public static IEnumerable<string> HtmlComMarcacao =>
        Html.Where(p => p.Contains('<') || p.Contains('>'));
}