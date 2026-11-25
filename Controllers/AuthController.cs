using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;

namespace ApiCatalogo_Galactico.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IConfiguration _config;
    private readonly ILogger<AuthController> _logger;

    public AuthController(IConfiguration config, ILogger<AuthController> logger)
    {
        _config = config;
        _logger = logger;
    }

    public record LoginDto(string Email, string Password);

    [HttpPost("login")]
    [AllowAnonymous]
    public IActionResult Login([FromBody] LoginDto dto)
    {
        if (dto.Email != "comandante@galactico.com" || dto.Password != "Galaxia123")
        {
            _logger.LogWarning("Intento de login fallido para {Email}", dto.Email);
            return Unauthorized(new { mensaje = "Correo o contraseña incorrectos" });
        }

        var jwtClave = _config["Jwt:Clave"]!;
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtClave));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim("sub", "1"),
            new Claim("email", dto.Email),
            new Claim("name", "Comandante"),
            new Claim("role", "Administrador")
        };

        var minutos = int.Parse(_config["Jwt:MinutosExpiracion"] ?? "30");
        var expira = DateTime.UtcNow.AddMinutes(minutos);

        var token = new JwtSecurityToken(
            issuer: _config["Jwt:Emisor"],
            audience: _config["Jwt:Audiencia"],
            claims: claims,
            expires: expira,
            signingCredentials: creds
        );

        _logger.LogInformation("Login exitoso para usuario 1 ({Email})", dto.Email);

        return Ok(new
        {
            token = new JwtSecurityTokenHandler().WriteToken(token),
            expira,
            rol = "Administrador"
        });
    }
}