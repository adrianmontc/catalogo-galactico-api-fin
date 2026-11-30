using ApiCatalogo_Galactico.Dtos;

namespace ApiCatalogo_Galactico.Services;

public interface IUsuarioService
{
    Task<IEnumerable<UsuarioDto>> ListarAsync();
    Task<UsuarioDto?> ObtenerPorIdAsync(int id);
    Task<UsuarioDto?> CrearAsync(UsuarioCrearDto dto);
}