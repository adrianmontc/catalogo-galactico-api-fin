namespace ApiCatalogo_Galactico.Configuracion;

public class JwtOpciones
{
    public const string Seccion = "Jwt";

    public string Clave { get; set; } = string.Empty;
    public string Emisor { get; set; } = string.Empty;
    public string Audiencia { get; set; } = string.Empty;
    public int MinutosExpiracion { get; set; } = 30;

    public byte[] ObtenerBytesClave()
    {
        if (string.IsNullOrWhiteSpace(Clave))
        {
            throw new InvalidOperationException("Falta el secreto Jwt:Clave");
        }

        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(Clave);
        }
        catch (FormatException)
        {
            throw new InvalidOperationException("Jwt:Clave debe estar en Base64");
        }

        if (bytes.Length < 32)
        {
            throw new InvalidOperationException("Jwt:Clave debe tener al menos 32 bytes (256 bits)");
        }

        return bytes;
    }
}