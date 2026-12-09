using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace G3AspNet.Services;

/// <summary>
/// Almacenamiento local sencillo para el aula. Se valida extensión, tamaño y firma;
/// la base de datos solo conserva el nombre aleatorio generado por la aplicación.
/// </summary>
public sealed class ImageStorage
{
    private static readonly byte[] PngSignature = [137, 80, 78, 71, 13, 10, 26, 10];
    private static readonly CultureInfo SpanishCulture = CultureInfo.GetCultureInfo("es-ES");

    private readonly string webRootPath;
    private readonly ImageStorageOptions options;
    private readonly ILogger<ImageStorage> logger;

    public ImageStorage(
        IWebHostEnvironment environment,
        IOptions<ImageStorageOptions> options,
        ILogger<ImageStorage> logger)
    {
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

        return ImageUploadResult.Success(fileName);
    }

    /// <summary>Elimina una imagen solo si su nombre no permite salir de la carpeta prevista.</summary>
    public void Delete(string? fileName, ImageFolder folder = ImageFolder.Avatars)
    {
        if (!IsSafeFileName(fileName))
        {
            return;
        }

        TryDelete(Path.Combine(GetDirectory(folder), fileName!));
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
