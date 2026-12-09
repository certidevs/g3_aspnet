namespace G3AspNet.Models;

/// <summary>
/// Copia en la base de datos de una imagen subida (avatar o foto de vehículo).
/// Cloud Run borra el disco del contenedor al reiniciar o desplegar: la base es la copia que perdura
/// y el archivo en <c>wwwroot/uploads</c> solo hace de caché.
/// </summary>
public class StoredImage
{
    public int Id { get; set; }

    /// <summary>Carpeta lógica: <c>avatars</c> o <c>vehicles</c>.</summary>
    public string Folder { get; set; } = string.Empty;

    /// <summary>Nombre aleatorio generado por la aplicación (el mismo que guarda la entidad).</summary>
    public string FileName { get; set; } = string.Empty;

    public string ContentType { get; set; } = string.Empty;

    public byte[] Content { get; set; } = [];

    public DateTime CreatedAt { get; set; }
}
