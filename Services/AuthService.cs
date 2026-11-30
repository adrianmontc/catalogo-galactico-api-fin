using ApiCatalogo_Galactico.Data;
using ApiCatalogo_Galactico.Dtos;
using ApiCatalogo_Galactico.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ApiCatalogo_Galactico.Services;

public interface IAuthService
{
    Task<LoginRespuestaDto?> LoginAsync(LoginDto dto);
}

public class AuthService : IAuthService
{
    private static readonly Lazy<string> HashFicticio = new(() =>
        new PasswordHasher<Usuario>().HashPassword(new Usuario(), Guid.NewGuid().ToString()));

    private readonly AppDbContext _db;
    private readonly IPasswordHasher<Usuario> _hasher;
    private readonly ITokenService _tokens;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        AppDbContext db,
        IPasswordHasher<Usuario> hasher,
        ITokenService tokens,
        ILogger<AuthService> logger)
    {
        _db = db;
        _hasher = hasher;
        _tokens = tokens;
        _logger = logger;
    }

    public async Task<LoginRespuestaDto?> LoginAsync(LoginDto dto)
    {
        var email = dto.Email.Trim().ToLowerInvariant();
        var usuario = await _db.Usuarios.FirstOrDefaultAsync(u => u.Email == email);

        if (usuario is null)
        {
            _hasher.VerifyHashedPassword(new Usuario(), HashFicticio.Value, dto.Password);
            _logger.LogWarning("Login fallido para {Email}: el usuario no existe", Enmascarar(email));
            return null;
        }

        var resultado = _hasher.VerifyHashedPassword(usuario, usuario.PasswordHash, dto.Password);
        if (resultado == PasswordVerificationResult.Failed)
        {
            _logger.LogWarning("Login fallido para el usuario {UsuarioId}: contraseña incorrecta", usuario.Id);
            return null;
        }

        if (resultado == PasswordVerificationResult.SuccessRehashNeeded)
        {
            usuario.PasswordHash = _hasher.HashPassword(usuario, dto.Password);
            await _db.SaveChangesAsync();
            _logger.LogInformation("Se actualizó el hash de contraseña del usuario {UsuarioId}", usuario.Id);
        }

        _logger.LogInformation("Login correcto para el usuario {UsuarioId}", usuario.Id);

        var (token, expira) = _tokens.Generar(usuario);

        return new LoginRespuestaDto
        {
            Token = token,
            Expira = expira,
            Nombre = usuario.Nombre,
            Rol = usuario.Rol
        };
    }

    private static string Enmascarar(string email)
    {
        var arroba = email.IndexOf('@');
        return arroba <= 0 ? "***" : $"{email[0]}***{email[arroba..]}";
    }
}