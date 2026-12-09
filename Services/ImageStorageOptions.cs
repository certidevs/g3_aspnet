namespace G3AspNet.Services;

/// <summary>Sobrescritura opcional de tamaño máximo y extensiones permitidas para una carpeta concreta.</summary>
public sealed class ImageFolderOptions
{
    public long? MaxFileSizeBytes { get; set; }

    public string[]? AllowedExtensions { get; set; }
}

/// <summary>Opciones globales y por carpeta para las imágenes subidas.</summary>
public sealed class ImageStorageOptions
{
    public long MaxFileSizeBytes { get; set; } = 5 * 1024 * 1024;

    public string[] AllowedExtensions { get; set; } =
    [".jpg", ".jpeg", ".png", ".gif", ".webp"];

    public ImageFolderOptions Avatars { get; set; } = new();

    public ImageFolderOptions Vehicles { get; set; } = new();

    public long GetMaxFileSizeBytes(ImageFolder folder) =>
        GetFolderOptions(folder).MaxFileSizeBytes ?? MaxFileSizeBytes;

    public string[] GetAllowedExtensions(ImageFolder folder) =>
        GetFolderOptions(folder).AllowedExtensions is { Length: > 0 } extensions
            ? extensions
            : AllowedExtensions;

    public long GetEffectiveMaxFileSizeBytes() =>
        Math.Max(
            MaxFileSizeBytes,
            Math.Max(Avatars.MaxFileSizeBytes ?? 0, Vehicles.MaxFileSizeBytes ?? 0));

    private ImageFolderOptions GetFolderOptions(ImageFolder folder) => folder switch
    {
        ImageFolder.Avatars => Avatars,
        ImageFolder.Vehicles => Vehicles,
        _ => throw new ArgumentOutOfRangeException(nameof(folder), folder, "Carpeta de imágenes no admitida.")
    };
}
