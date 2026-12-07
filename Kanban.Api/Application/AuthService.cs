using Kanban.Api.Application.Dtos;
using Kanban.Api.Application.Excecoes;
using Kanban.Api.Domain;
using Kanban.Api.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Kanban.Api.Application;

public class AuthService
{
    // Hash de uma senha qualquer, calculado uma vez. Quando o e-mail não existe, conferimos a senha
    // contra ele só para gastar o mesmo tempo de um e-mail existente (senão a demora denuncia quais e-mails existem).
    private static readonly Lazy<string> HashDeEquilibrio = new(() =>
        new PasswordHasher<Usuario>().HashPassword(new Usuario(), "senha-de-equilibrio-de-tempo"));

    private readonly KanbanDbContext _db;
    private readonly IPasswordHasher<Usuario> _hasher;
    private readonly TokenService _tokens;
    private readonly RegistroOptions _registro;

    public AuthService(
        KanbanDbContext db,
        IPasswordHasher<Usuario> hasher,
        TokenService tokens,
        IOptions<RegistroOptions> registro)
    {
        _db = db;
        _hasher = hasher;
        _tokens = tokens;
        _registro = registro.Value;
    }

    public async Task<UsuarioDto> RegistrarAsync(RegistrarUsuarioDto dto)
    {
        if (!_registro.Habilitado)
            throw new CadastroDesabilitadoException();

        var email = NormalizarEmail(dto.Email);

        var jaExiste = await _db.Usuarios.AnyAsync(u => u.Email == email);
        if (jaExiste)
            throw new ConflitoException("Já existe um usuário com esse e-mail.");

        var usuario = new Usuario { Email = email };
        usuario.SenhaHash = _hasher.HashPassword(usuario, dto.Senha);

        _db.Usuarios.Add(usuario);
        await _db.SaveChangesAsync();

        return new UsuarioDto(usuario.Id, usuario.Email);
    }

    public async Task<TokenDto> EntrarAsync(EntrarDto dto)
    {
        var email = NormalizarEmail(dto.Email);

        var usuario = await _db.Usuarios.FirstOrDefaultAsync(u => u.Email == email);
        if (usuario is null)
        {
            SenhaConfere(new Usuario(), HashDeEquilibrio.Value, dto.Senha);
            throw new CredenciaisInvalidasException();
        }

        if (!SenhaConfere(usuario, usuario.SenhaHash, dto.Senha))
            throw new CredenciaisInvalidasException();

        return _tokens.Gerar(usuario);
    }

    public async Task<UsuarioDto> ObterUsuarioAsync(int id)
    {
        var usuario = await _db.Usuarios.AsNoTracking()
            .Where(u => u.Id == id)
            .Select(u => new UsuarioDto(u.Id, u.Email))
            .FirstOrDefaultAsync();

        return usuario ?? throw new SessaoInvalidaException();
    }

    private static string NormalizarEmail(string email) => email.Trim().ToLowerInvariant();

    private bool SenhaConfere(Usuario usuario, string hash, string senha)
    {
        try
        {
            var resultado = _hasher.VerifyHashedPassword(usuario, hash, senha);
            return resultado is PasswordVerificationResult.Success
                or PasswordVerificationResult.SuccessRehashNeeded;
        }
        catch (FormatException)
        {
            // Hash que não é base64 válido (dado corrompido): vale como senha errada, não como erro 500.
            return false;
        }
    }
}
