using System.Globalization;
using System.Text;
using G3AspNet.Data;
using G3AspNet.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace G3AspNet.Services;

/// <summary>
/// Almacenamiento de imágenes subidas. Se valida extensión, tamaño y firma, y se guarda con un nombre aleatorio.
/// Cada imagen se escribe en <c>wwwroot/uploads</c> (caché servida como archivo estático) y, si hay base de datos,
/// también en la tabla <c>StoredImages</c>: Cloud Run borra el disco al reiniciar o desplegar, así que la base
/// es la copia que perdura y el disco se vuelve a rellenar desde ella cuando falta el archivo.
/// </summary>
public sealed class ImageStorage
{
    private static readonly byte[] PngSignature = [137, 80, 78, 71, 13, 10, 26, 10];
    private const string ThumbnailSuffix = ".thumb.webp";
    private const string ThumbnailContentType = "image/webp";
    private static readonly string[] AllExtensions = [".jpg", ".jpeg", ".png", ".gif", ".webp"];
    private static readonly CultureInfo SpanishCulture = CultureInfo.GetCultureInfo("es-ES");

    private readonly string webRootPath;
    private readonly ImageStorageOptions options;
    private readonly ILogger<ImageStorage> logger;
    private readonly IServiceScopeFactory? scopeFactory;

    public ImageStorage(
        IWebHostEnvironment environment,
        IOptions<ImageStorageOptions> options,
        ILogger<ImageStorage> logger,
        IServiceScopeFactory? scopeFactory = null)
    {
        this.scopeFactory = scopeFactory;
        webRootPath = environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot");
        this.options = options.Value;
        this.logger = logger;
    }

    /// <summary>Valida y guarda una imagen en la carpeta indicada con un nombre aleatorio seguro.</summary>
    public ImageUploadResult Save(IFormFile file, ImageFolder folder = ImageFolder.Avatars)
    {
        if (file.Length <= 0)
        {
            return ImageUploadResult.Failure("Selecciona una imagen.");
        }

        var maxBytes = options.GetMaxFileSizeBytes(folder);
        if (file.Length > maxBytes)
        {
            return ImageUploadResult.Failure($"La imagen no puede superar {FormatMaxSize(maxBytes)}.");
        }

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var allowedExtensions = options.GetAllowedExtensions(folder);
        if (!allowedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
        {
            return ImageUploadResult.Failure($"Solo se permiten imágenes {FormatExtensionsList(allowedExtensions)}.");
        }

        using var input = file.OpenReadStream();
        var header = new byte[12];
        var bytesRead = input.Read(header, 0, header.Length);
        if (!LooksLikeSupportedImage(header, bytesRead, extension))
        {
            return ImageUploadResult.Failure("El contenido del archivo no parece una imagen válida.");
        }

        var directory = GetDirectory(folder);
        var fileName = $"{Guid.NewGuid():N}{extension}";
        var path = Path.Combine(directory, fileName);
        Directory.CreateDirectory(directory);

        try
        {
            using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            output.Write(header, 0, bytesRead);
            input.CopyTo(output);
        }
        catch (IOException exception)
        {
            TryDelete(path);
            logger.LogError(exception, "No se pudo guardar la imagen en {Folder}: {Path}", folder, path);
            return ImageUploadResult.Failure("No se pudo guardar la imagen. Inténtalo de nuevo.");
        }

        byte[] content;
        try
        {
            content = File.ReadAllBytes(path);
        }
        catch (IOException exception)
        {
            TryDelete(path);
            logger.LogError(exception, "No se pudo leer la imagen recién guardada {Path}", path);
            return ImageUploadResult.Failure("No se pudo guardar la imagen. Inténtalo de nuevo.");
        }

        if (!TryPersist(folder, fileName, content, ToMimeType(extension)))
        {
            TryDelete(path);
            return ImageUploadResult.Failure("No se pudo guardar la imagen. Inténtalo de nuevo.");
        }

        // La miniatura se crea en el momento de la subida. Si falla, se volverá a intentar cuando alguien la pida.
        CreateThumbnail(folder, fileName, content);

        return ImageUploadResult.Success(fileName);
    }

    /// <summary>
    /// Busca en la base una imagen cuyo archivo ya no está en disco (por ejemplo, tras un reinicio de Cloud Run)
    /// y la vuelve a escribir en disco para que las siguientes peticiones la sirvan como archivo estático.
    /// </summary>
    public async Task<StoredImage?> FindStoredAsync(string folderName, string fileName, CancellationToken cancellationToken = default)
    {
        if (scopeFactory is null || !IsSafeFileName(fileName) || !TryParseFolder(folderName, out var folder))
        {
            return null;
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var folderKey = GetFolderName(folder);
        var image = await context.StoredImages
            .AsNoTracking()
            .FirstOrDefaultAsync(stored => stored.Folder == folderKey && stored.FileName == fileName, cancellationToken);

        if (image is not null)
        {
            TryRestoreToDisk(folder, image);
            return image;
        }

        // Miniatura que aún no existe (imagen anterior a las miniaturas o foto de ejemplo): se genera ahora.
        return GetOriginalNameOfThumbnail(fileName) is { } baseName
            ? await CreateMissingThumbnailAsync(context, folder, fileName, baseName, cancellationToken)
            : null;
    }

    /// <summary>Nombre de la miniatura de una imagen: <c>abc123.jpg</c> → <c>abc123.thumb.webp</c>.</summary>
    public static string GetThumbnailFileName(string fileName) =>
        Path.GetFileNameWithoutExtension(fileName) + ThumbnailSuffix;

    /// <summary>URL de la miniatura (WebP de 320 px como máximo). Se genera sola si todavía no existe.</summary>
    public string? GetThumbnailUrl(string? fileName, ImageFolder folder = ImageFolder.Avatars) =>
        IsSafeFileName(fileName) ? GetUrl(GetThumbnailFileName(fileName!), folder) : null;

    private static string? GetOriginalNameOfThumbnail(string fileName) =>
        fileName.EndsWith(ThumbnailSuffix, StringComparison.Ordinal) && fileName.Length > ThumbnailSuffix.Length
            ? fileName[..^ThumbnailSuffix.Length]
            : null;

    private void CreateThumbnail(ImageFolder folder, string fileName, byte[] content)
    {
        var thumbnail = TryCreateThumbnailBytes(fileName, content);
        if (thumbnail is null)
        {
            return;
        }

        var thumbnailName = GetThumbnailFileName(fileName);
        WriteToDisk(folder, thumbnailName, thumbnail);
        TryPersist(folder, thumbnailName, thumbnail, ThumbnailContentType);
    }

    private async Task<StoredImage?> CreateMissingThumbnailAsync(
        ApplicationDbContext context,
        ImageFolder folder,
        string thumbnailName,
        string baseName,
        CancellationToken cancellationToken)
    {
        var folderKey = GetFolderName(folder);
        var candidates = AllExtensions.Select(extension => baseName + extension).ToList();

        StoredImage? original = null;
        foreach (var candidate in candidates)
        {
            var path = Path.Combine(GetDirectory(folder), candidate);
            if (File.Exists(path))
            {
                original = new StoredImage
                {
                    Folder = folderKey,
                    FileName = candidate,
                    ContentType = ToMimeType(Path.GetExtension(candidate)) ?? "application/octet-stream",
                    Content = await File.ReadAllBytesAsync(path, cancellationToken)
                };
                break;
            }
        }

        original ??= await context.StoredImages
            .AsNoTracking()
            .FirstOrDefaultAsync(stored => stored.Folder == folderKey && candidates.Contains(stored.FileName), cancellationToken);

        if (original is null)
        {
            return null;
        }

        var thumbnail = TryCreateThumbnailBytes(original.FileName, original.Content);
        if (thumbnail is null)
        {
            // No se pudo reducir: se sirve la imagen original para que no aparezca una imagen rota.
            return original;
        }

        WriteToDisk(folder, thumbnailName, thumbnail);
        TryPersist(folder, thumbnailName, thumbnail, ThumbnailContentType);
        return new StoredImage
        {
            Folder = folderKey,
            FileName = thumbnailName,
            ContentType = ThumbnailContentType,
            Content = thumbnail
        };
    }

    private byte[]? TryCreateThumbnailBytes(string fileName, byte[] content)
    {
        try
        {
            var thumbnail = ImageThumbnailer.Create(content);
            if (thumbnail is null)
            {
                logger.LogWarning("No se pudo crear la miniatura de {FileName}: formato no decodificable", fileName);
            }

            return thumbnail;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            logger.LogWarning(exception, "No se pudo crear la miniatura de {FileName}", fileName);
            return null;
        }
    }

    private void WriteToDisk(ImageFolder folder, string fileName, byte[] content)
    {
        var directory = GetDirectory(folder);
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllBytes(Path.Combine(directory, fileName), content);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "No se pudo escribir {FileName} en disco", fileName);
        }
    }

    private bool TryPersist(ImageFolder folder, string fileName, byte[] content, string? contentType)
    {
        if (scopeFactory is null)
        {
            return true;
        }

        try
        {
            using var scope = scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            context.StoredImages.Add(new StoredImage
            {
                Folder = GetFolderName(folder),
                FileName = fileName,
                ContentType = contentType ?? "application/octet-stream",
                Content = content,
                CreatedAt = DateTime.UtcNow
            });
            context.SaveChanges();
            return true;
        }
        catch (Exception exception) when (exception is DbUpdateException or IOException or InvalidOperationException)
        {
            logger.LogError(exception, "No se pudo guardar la imagen {FileName} en la base de datos", fileName);
            return false;
        }
    }

    private void TryRestoreToDisk(ImageFolder folder, StoredImage image)
    {
        var directory = GetDirectory(folder);
        var path = Path.Combine(directory, image.FileName);
        try
        {
            Directory.CreateDirectory(directory);
            if (!File.Exists(path))
            {
                File.WriteAllBytes(path, image.Content);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Sin disco escribible se sigue sirviendo desde la base.
            logger.LogWarning(exception, "No se pudo copiar la imagen {FileName} a disco", image.FileName);
        }
    }

    private void TryDeleteStored(ImageFolder folder, string fileName)
    {
        if (scopeFactory is null)
        {
            return;
        }

        try
        {
            using var scope = scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var folderKey = GetFolderName(folder);
            var stored = context.StoredImages
                .Where(image => image.Folder == folderKey && image.FileName == fileName)
                .ToList();
            if (stored.Count > 0)
            {
                context.StoredImages.RemoveRange(stored);
                context.SaveChanges();
            }
        }
        catch (Exception exception) when (exception is DbUpdateException or InvalidOperationException)
        {
            logger.LogWarning(exception, "No se pudo eliminar la imagen {FileName} de la base de datos", fileName);
        }
    }

    private static bool TryParseFolder(string folderName, out ImageFolder folder)
    {
        foreach (var candidate in Enum.GetValues<ImageFolder>())
        {
            if (string.Equals(GetFolderName(candidate), folderName, StringComparison.Ordinal))
            {
                folder = candidate;
                return true;
            }
        }

        folder = default;
        return false;
    }

    /// <summary>Elimina una imagen solo si su nombre no permite salir de la carpeta prevista.</summary>
    public void Delete(string? fileName, ImageFolder folder = ImageFolder.Avatars)
    {
        // Las fotos demo-* vienen con el proyecto y pueden estar compartidas: nunca se borran del disco.
        if (!IsSafeFileName(fileName) || fileName!.StartsWith("demo-", StringComparison.Ordinal))
        {
            return;
        }

        var thumbnailName = GetThumbnailFileName(fileName!);
        TryDelete(Path.Combine(GetDirectory(folder), fileName!));
        TryDelete(Path.Combine(GetDirectory(folder), thumbnailName));
        TryDeleteStored(folder, fileName!);
        TryDeleteStored(folder, thumbnailName);
    }

    /// <summary>Construye la URL pública de una imagen guardada de forma segura.</summary>
    public string? GetUrl(string? fileName, ImageFolder folder = ImageFolder.Avatars)
    {
        if (!IsSafeFileName(fileName))
        {
            return null;
        }

        return $"/uploads/{GetFolderName(folder)}/{Uri.EscapeDataString(fileName!)}";
    }

    /// <summary>Devuelve el valor del atributo HTML <c>accept</c> acorde a las extensiones permitidas en la carpeta.</summary>
    public string GetAcceptAttribute(ImageFolder folder = ImageFolder.Avatars) =>
        string.Join(',', options.GetAllowedExtensions(folder)
            .Select(ToMimeType)
            .OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase));

    /// <summary>Texto de ayuda con formatos y tamaño máximo configurados para una carpeta.</summary>
    public string GetConstraintsHelpText(ImageFolder folder = ImageFolder.Avatars) =>
        $"{FormatExtensionsList(options.GetAllowedExtensions(folder))}; máximo {FormatMaxSize(options.GetMaxFileSizeBytes(folder))}.";

    private string GetDirectory(ImageFolder folder) =>
        Path.Combine(webRootPath, "uploads", GetFolderName(folder));

    private static string GetFolderName(ImageFolder folder) => folder switch
    {
        ImageFolder.Avatars => "avatars",
        ImageFolder.Vehicles => "vehicles",
        _ => throw new ArgumentOutOfRangeException(nameof(folder), folder, "Carpeta de imágenes no admitida.")
    };

    private static string? ToMimeType(string extension) => extension.ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" => "image/jpeg",
        ".png" => "image/png",
        ".gif" => "image/gif",
        ".webp" => "image/webp",
        _ => null
    };

    private static string FormatExtensionsList(IReadOnlyCollection<string> extensions)
    {
        var labels = extensions
            .Select(ext => ext.TrimStart('.').ToUpperInvariant() switch
            {
                "JPEG" => "JPG",
                var other => other
            })
            .Where(label => label.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return labels.Count switch
        {
            0 => "válidas",
            1 => labels[0],
            _ => $"{string.Join(", ", labels.Take(labels.Count - 1))} o {labels[^1]}"
        };
    }

    private static string FormatMaxSize(long maxBytes)
    {
        const long megabyte = 1024 * 1024;
        const long kilobyte = 1024;

        if (maxBytes >= megabyte)
        {
            return maxBytes % megabyte == 0
                ? $"{maxBytes / megabyte} MB"
                : $"{(maxBytes / (double)megabyte).ToString("0.#", SpanishCulture)} MB";
        }

        if (maxBytes >= kilobyte)
        {
            return $"{maxBytes / kilobyte} KB";
        }

        return $"{maxBytes} B";
    }

    private static bool IsSafeFileName(string? fileName) =>
        !string.IsNullOrWhiteSpace(fileName) &&
        string.Equals(Path.GetFileName(fileName), fileName, StringComparison.Ordinal);

    private static bool LooksLikeSupportedImage(byte[] header, int length, string extension)
    {
        if (extension is ".jpg" or ".jpeg")
        {
            return length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
        }

        if (extension == ".png")
        {
            return length >= PngSignature.Length && header[..PngSignature.Length].SequenceEqual(PngSignature);
        }

        if (extension == ".gif")
        {
            return length >= 6 && (Encoding.ASCII.GetString(header, 0, 6) is "GIF87a" or "GIF89a");
        }

        return extension == ".webp" && length >= 12 &&
            Encoding.ASCII.GetString(header, 0, 4) == "RIFF" &&
            Encoding.ASCII.GetString(header, 8, 4) == "WEBP";
    }

    private void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException exception)
        {
            logger.LogWarning(exception, "No se pudo eliminar la imagen {Path}", path);
        }
    }
}
