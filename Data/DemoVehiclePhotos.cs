using Microsoft.EntityFrameworkCore;

namespace G3AspNet.Data;

/// <summary>
/// Fotos de los coches de ejemplo. Los archivos están en <c>wwwroot/uploads/vehicles/demo-*.jpg</c>
/// y se versionan con el proyecto. Solo se rellena la foto de los vehículos que aún no tienen una,
/// así que nunca se pisa una imagen subida por un usuario.
/// </summary>
public static class DemoVehiclePhotos
{
    private static readonly Dictionary<string, string> PhotoByPlate = new(StringComparer.OrdinalIgnoreCase)
    {
        // Datos demo de producción.
        ["4821KRT"] = "demo-seat-leon.jpg",
        ["7390LWD"] = "demo-toyota-corolla.jpg",
        ["2165JHN"] = "demo-renault-kangoo.jpg",
        ["8542LBG"] = "demo-volkswagen-golf.jpg",
        ["3917MJP"] = "demo-skoda-octavia.jpg",
        ["6048KZV"] = "demo-peugeot-2008.jpg",
        ["9183MTR"] = "demo-tesla-model-3.jpg",
        ["1574LKP"] = "demo-dacia-duster.jpg",
        ["5209HVX"] = "demo-bmw-320d-touring.jpg",
        ["3680LZN"] = "demo-hyundai-tucson.jpg",
        ["7924KDF"] = "demo-ford-focus.jpg",
        ["8416MCB"] = "demo-cupra-formentor.jpg",
        ["2753MXZ"] = "demo-kia-niro-ev.jpg",

        // Datos demo de desarrollo (solo los modelos con foto).
        ["5678DEF"] = "demo-volkswagen-golf.jpg",
        ["3456JKL"] = "demo-seat-leon.jpg",
        ["7890MNP"] = "demo-ford-focus.jpg",
        ["2468RST"] = "demo-tesla-model-3.jpg"
    };

    public static async Task AssignAsync(ApplicationDbContext context)
    {
        var plates = PhotoByPlate.Keys.ToList();
        var vehicles = await context.Vehicles
            .Where(vehicle => vehicle.ImageFileName == null && plates.Contains(vehicle.LicensePlate))
            .ToListAsync();

        if (vehicles.Count == 0)
        {
            return;
        }

        foreach (var vehicle in vehicles)
        {
            vehicle.ImageFileName = PhotoByPlate[vehicle.LicensePlate];
        }

        await context.SaveChangesAsync();
    }
}
