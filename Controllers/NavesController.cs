using System.Security.Claims;
using ApiCatalogo_Galactico.Dtos;
using ApiCatalogo_Galactico.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApiCatalogo_Galactico.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class NavesController : ControllerBase
{
    private readonly INaveService _service;

    public NavesController(INaveService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<NaveDto>>> Listar()
    {
        return Ok(await _service.ListarAsync(ObtenerUsuarioId(), User.IsInRole("Administrador")));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<NaveDto>> ObtenerPorId(int id)
    {
        var nave = await _service.ObtenerPorIdAsync(id);
        if (nave is null)
        {
            return NotFound();
        }

        if (nave.UsuarioId != ObtenerUsuarioId() && !User.IsInRole("Administrador"))
        {
            return Forbid();
        }

        return Ok(nave);
    }

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<NaveDto>> Crear(NaveCrearDto dto)
    {
        var (creada, error) = await _service.CrearAsync(dto, ObtenerUsuarioId());
        if (error is not null)
        {
            return BadRequest(new { mensaje = error });
        }

        return CreatedAtAction(nameof(ObtenerPorId), new { id = creada!.Id }, creada);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<NaveDto>> Actualizar(int id, NaveCrearDto dto)
    {
        var naveActual = await _service.ObtenerPorIdAsync(id);
        if (naveActual is null)
        {
            return NotFound();
        }

        if (naveActual.UsuarioId != ObtenerUsuarioId() && !User.IsInRole("Administrador"))
        {
            return Forbid();
        }

        var (actualizada, error, _) = await _service.ActualizarAsync(id, dto);
        if (error is not null)
        {
            return BadRequest(new { mensaje = error });
        }

        return Ok(actualizada);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Eliminar(int id)
    {
        var naveActual = await _service.ObtenerPorIdAsync(id);
        if (naveActual is null)
        {
            return NotFound();
        }

        if (naveActual.UsuarioId != ObtenerUsuarioId() && !User.IsInRole("Administrador"))
        {
            return Forbid();
        }

        await _service.EliminarAsync(id);
        return NoContent();
    }

    private int ObtenerUsuarioId()
    {
        return int.Parse(User.FindFirstValue("sub")!);
    }
}