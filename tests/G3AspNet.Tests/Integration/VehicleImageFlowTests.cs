using System.Net;
using System.Net.Http.Headers;
using G3AspNet.Models;
using G3AspNet.Models.Enum;
using G3AspNet.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace G3AspNet.Tests.Integration;

/// <summary>Subida, sustitución, eliminación y configuración de imágenes de vehículos.</summary>
public sealed class VehicleImageFlowTests : IClassFixture<VehicleImageFlowTests.VehicleImageAppFactory>
{
    private static readonly byte[] Png = [137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 0];
    private static readonly byte[] Webp = "RIFF....WEBP"u8.ToArray();

    private readonly VehicleImageAppFactory factory;

    public VehicleImageFlowTests(VehicleImageAppFactory factory) => this.factory = factory;

    private async Task<MultipartFormDataContent> BuildMultipartVehicleFormAsync(
        HttpClient client,
        string ownerUsername,
        string plate,
        int id = 0,
        byte[]? imageBytes = null,
        string fileName = "coche.png",
        string contentType = "image/png",
        bool removeImage = false)
    {
        var tokenPage = id == 0 ? "/vehicle/create" : $"/vehicle/edit/{id}";
        var token = await client.GetAntiforgeryTokenAsync(tokenPage);
        var ownerId = await factory.UserIdAsync(ownerUsername);

        var content = new MultipartFormDataContent
        {
            { new StringContent(token), "__RequestVerificationToken" },
            { new StringContent(id.ToString()), "Id" },
            { new StringContent(plate), "LicensePlate" },
            { new StringContent(Guid.NewGuid().ToString("N")[..17].ToUpperInvariant()), "VIN" },
            { new StringContent("Seat"), "Brand" },
            { new StringContent("León"), "Model" },
            { new StringContent("2022"), "Year" },
            { new StringContent(nameof(FuelType.Petrol)), "FuelType" },
            { new StringContent("25000"), "Mileage" },
            { new StringContent(ownerId), "OwnerId" },
            { new StringContent(removeImage ? "true" : "false"), "RemoveImage" }
        };

        if (imageBytes is not null)
        {
            var file = new ByteArrayContent(imageBytes);
            file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
            content.Add(file, "Image", fileName);
        }

        return content;
    }

    [Fact]
    public async Task CreateVehicle_WithValidImage_StoresFileAndDisplaysItAcrossViews()
    {
        var admin = await factory.AsAdmin();
        using var createForm = await BuildMultipartVehicleFormAsync(
            admin, "customer", "IMG-0001", imageBytes: Png, fileName: "mi-coche.png");

        var createResponse = await admin.PostAsync("/vehicle/save", createForm);
        createResponse.AssertRedirectTo("/Vehicle/Details/");

        var vehicle = await factory.WithDbAsync(ctx =>
            ctx.Vehicles.AsNoTracking().SingleAsync(v => v.LicensePlate == "IMG-0001"));
        Assert.NotNull(vehicle.ImageFileName);
        Assert.DoesNotContain("mi-coche", vehicle.ImageFileName!, StringComparison.OrdinalIgnoreCase);
        Assert.True(File.Exists(Path.Combine(factory.VehiclesUploadDir, vehicle.ImageFileName!)));

        // El detalle muestra la foto grande; el listado, el formulario y el panel, la miniatura.
        var expectedUrl = $"/uploads/vehicles/{vehicle.ImageFileName}";
        var thumbnailUrl = $"/uploads/vehicles/{ImageStorage.GetThumbnailFileName(vehicle.ImageFileName!)}";
        Assert.Contains(expectedUrl, await (await admin.GetAsync($"/vehicle/details/{vehicle.Id}")).HtmlAsync());
        Assert.Contains(thumbnailUrl, await (await admin.GetAsync("/vehicle")).HtmlAsync());
        Assert.Contains(thumbnailUrl, await (await admin.GetAsync($"/vehicle/edit/{vehicle.Id}")).HtmlAsync());

        var customer = await factory.AsCustomer();
        Assert.Contains(thumbnailUrl, await (await customer.GetAsync("/")).HtmlAsync());
    }

    [Fact]
    public async Task UploadedImage_SurvivesLosingTheDiskCopy_AndIsDeletedFromDatabaseWithTheVehicle()
    {
        var admin = await factory.AsAdmin();
        using (var createForm = await BuildMultipartVehicleFormAsync(
            admin, "customer", "IMG-0099", imageBytes: Png, fileName: "persistente.png"))
        {
            (await admin.PostAsync("/vehicle/save", createForm)).AssertRedirectTo("/Vehicle/Details/");
        }

        var vehicle = await factory.WithDbAsync(ctx =>
            ctx.Vehicles.AsNoTracking().SingleAsync(v => v.LicensePlate == "IMG-0099"));
        var stored = await factory.WithDbAsync(ctx =>
            ctx.StoredImages.AsNoTracking().SingleAsync(i => i.Folder == "vehicles" && i.FileName == vehicle.ImageFileName));
        Assert.Equal(Png, stored.Content);
        Assert.Equal("image/png", stored.ContentType);

        // Simula un reinicio de Cloud Run: el archivo desaparece del disco pero la imagen se sigue sirviendo.
        var diskPath = Path.Combine(factory.VehiclesUploadDir, vehicle.ImageFileName!);
        File.Delete(diskPath);

        var response = await admin.GetAsync($"/uploads/vehicles/{vehicle.ImageFileName}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(Png, await response.Content.ReadAsByteArrayAsync());
        Assert.True(File.Exists(diskPath), "La imagen recuperada de la base vuelve a copiarse en disco.");

        var token = await admin.GetAntiforgeryTokenAsync($"/vehicle/details/{vehicle.Id}");
        using var deleteForm = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token
        });
        (await admin.PostAsync($"/vehicle/delete/{vehicle.Id}", deleteForm)).AssertRedirectTo("/Vehicle");

        Assert.False(await factory.WithDbAsync(ctx =>
            ctx.StoredImages.AnyAsync(i => i.FileName == vehicle.ImageFileName)));
        Assert.Equal(HttpStatusCode.NotFound,
            (await admin.GetAsync($"/uploads/vehicles/{vehicle.ImageFileName}")).StatusCode);
    }

    [Fact]
    public async Task UploadingRealPhoto_CreatesSmallWebpThumbnail_ThatSurvivesRestartAndIsDeletedWithVehicle()
    {
        var photo = TestImages.Png(1200, 800);
        var admin = await factory.AsAdmin();
        using (var createForm = await BuildMultipartVehicleFormAsync(
            admin, "customer", "IMG-0100", imageBytes: photo, fileName: "grande.png"))
        {
            (await admin.PostAsync("/vehicle/save", createForm)).AssertRedirectTo("/Vehicle/Details/");
        }

        var vehicle = await factory.WithDbAsync(ctx =>
            ctx.Vehicles.AsNoTracking().SingleAsync(v => v.LicensePlate == "IMG-0100"));
        var thumbnailName = ImageStorage.GetThumbnailFileName(vehicle.ImageFileName!);
        var thumbnailPath = Path.Combine(factory.VehiclesUploadDir, thumbnailName);

        // Se crea sola al subir la foto: en disco y en la base.
        Assert.True(File.Exists(thumbnailPath));
        var storedThumbnail = await factory.WithDbAsync(ctx =>
            ctx.StoredImages.AsNoTracking().SingleAsync(i => i.Folder == "vehicles" && i.FileName == thumbnailName));
        Assert.Equal("image/webp", storedThumbnail.ContentType);
        Assert.True(storedThumbnail.Content.Length < photo.Length);
        Assert.Equal((320, 213), TestImages.Size(storedThumbnail.Content));

        // Tras perder el disco (reinicio de Cloud Run) se sigue sirviendo desde la base.
        File.Delete(thumbnailPath);
        var response = await admin.GetAsync($"/uploads/vehicles/{thumbnailName}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/webp", response.Content.Headers.ContentType?.MediaType);
        Assert.True(File.Exists(thumbnailPath));

        (await admin.PostForm($"/vehicle/delete/{vehicle.Id}")).AssertRedirectTo("/Vehicle");
        Assert.False(File.Exists(thumbnailPath));
        Assert.False(await factory.WithDbAsync(ctx => ctx.StoredImages.AnyAsync(i => i.FileName == thumbnailName)));
    }

    [Fact]
    public async Task ThumbnailOfOlderImage_IsGeneratedAutomaticallyOnFirstRequest()
    {
        // Imagen subida antes de existir las miniaturas (o foto de ejemplo): solo está el original.
        Directory.CreateDirectory(factory.VehiclesUploadDir);
        File.WriteAllBytes(Path.Combine(factory.VehiclesUploadDir, "antigua.png"), TestImages.Png(640, 640));

        var response = await factory.CreateClient().GetAsync("/uploads/vehicles/antigua.thumb.webp");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/webp", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal((320, 320), TestImages.Size(await response.Content.ReadAsByteArrayAsync()));
        Assert.True(File.Exists(Path.Combine(factory.VehiclesUploadDir, "antigua.thumb.webp")));
    }

    [Fact]
    public async Task UploadsFallback_RejectsUnknownFoldersAndMissingImages()
    {
        var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/uploads/otra/a.png")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/uploads/avatars/no-existe.png")).StatusCode);
    }

    [Fact]
    public async Task EditVehicle_ReplaceAndRemoveImage_CleansUpPreviousFiles()
    {
        var admin = await factory.AsAdmin();
        using (var createForm = await BuildMultipartVehicleFormAsync(
            admin, "customer", "IMG-0002", imageBytes: Png, fileName: "inicial.png"))
        {
            (await admin.PostAsync("/vehicle/save", createForm)).AssertRedirectTo("/Vehicle/Details/");
        }

        var created = await factory.WithDbAsync(ctx =>
            ctx.Vehicles.AsNoTracking().SingleAsync(v => v.LicensePlate == "IMG-0002"));
        var firstFilePath = Path.Combine(factory.VehiclesUploadDir, created.ImageFileName!);
        Assert.True(File.Exists(firstFilePath));

        // Sustituir por otra imagen elimina el archivo anterior.
        using (var replaceForm = await BuildMultipartVehicleFormAsync(
            admin, "customer", "IMG-0002", id: created.Id,
            imageBytes: Webp, fileName: "nueva.webp", contentType: "image/webp"))
        {
            (await admin.PostAsync("/vehicle/save", replaceForm)).AssertRedirectTo("/Vehicle/Details/");
        }

        var replaced = await factory.WithDbAsync(ctx =>
            ctx.Vehicles.AsNoTracking().SingleAsync(v => v.Id == created.Id));
        Assert.NotNull(replaced.ImageFileName);
        Assert.NotEqual(created.ImageFileName, replaced.ImageFileName);
        Assert.False(File.Exists(firstFilePath));

        var secondFilePath = Path.Combine(factory.VehiclesUploadDir, replaced.ImageFileName!);
        Assert.True(File.Exists(secondFilePath));

        // Marcar RemoveImage sin adjuntar otra elimina la imagen actual.
        using (var removeForm = await BuildMultipartVehicleFormAsync(
            admin, "customer", "IMG-0002", id: created.Id, removeImage: true))
        {
            (await admin.PostAsync("/vehicle/save", removeForm)).AssertRedirectTo("/Vehicle/Details/");
        }

        var cleared = await factory.WithDbAsync(ctx =>
            ctx.Vehicles.AsNoTracking().SingleAsync(v => v.Id == created.Id));
        Assert.Null(cleared.ImageFileName);
        Assert.False(File.Exists(secondFilePath));
    }

    [Fact]
    public async Task SaveVehicle_WithInvalidImage_ShowsSpanishErrorAndPreservesExistingImage()
    {
        var admin = await factory.AsAdmin();
        using (var createForm = await BuildMultipartVehicleFormAsync(
            admin, "customer", "IMG-0003", imageBytes: Png, fileName: "valida.png"))
        {
            (await admin.PostAsync("/vehicle/save", createForm)).AssertRedirectTo("/Vehicle/Details/");
        }

        var vehicle = await factory.WithDbAsync(ctx =>
            ctx.Vehicles.AsNoTracking().SingleAsync(v => v.LicensePlate == "IMG-0003"));

        using var badForm = await BuildMultipartVehicleFormAsync(
            admin, "customer", "IMG-0003", id: vehicle.Id,
            imageBytes: "contenido falso"u8.ToArray(), fileName: "falsa.png");

        var response = await admin.PostAsync("/vehicle/save", badForm);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = await response.HtmlAsync();
        Assert.Contains("El contenido del archivo no parece una imagen válida.", html);
        Assert.Contains($"/uploads/vehicles/{ImageStorage.GetThumbnailFileName(vehicle.ImageFileName!)}", html);

        var stored = await factory.WithDbAsync(ctx =>
            ctx.Vehicles.AsNoTracking().SingleAsync(v => v.Id == vehicle.Id));
        Assert.Equal(vehicle.ImageFileName, stored.ImageFileName);
        Assert.True(File.Exists(Path.Combine(factory.VehiclesUploadDir, vehicle.ImageFileName!)));
    }

    [Fact]
    public async Task DeleteVehicle_RemovesImageOnSuccess_AndKeepsItWhenVehicleHasRepairs()
    {
        var admin = await factory.AsAdmin();

        // 1. Vehículo con reparación: el borrado se bloquea y su imagen se conserva.
        using (var withRepairForm = await BuildMultipartVehicleFormAsync(
            admin, "customer", "IMG-0004", imageBytes: Png))
        {
            (await admin.PostAsync("/vehicle/save", withRepairForm)).AssertRedirectTo("/Vehicle/Details/");
        }

        var protectedVehicle = await factory.WithDbAsync(ctx =>
            ctx.Vehicles.AsNoTracking().SingleAsync(v => v.LicensePlate == "IMG-0004"));
        var mechanicId = await factory.UserIdAsync("mechanic");
        await factory.WithDbAsync(async ctx =>
        {
            ctx.Repairs.Add(new Repair
            {
                VehicleId = protectedVehicle.Id,
                MechanicId = mechanicId,
                RepairType = RepairType.OilChange,
                Status = RepairStatus.Pending,
                Description = "Revisión con imagen",
                MileageAtEntry = 25000,
                HourlyRate = 45m
            });
            await ctx.SaveChangesAsync();
        });

        (await admin.PostForm($"/vehicle/delete/{protectedVehicle.Id}")).AssertRedirectTo("/Vehicle/Details/");
        Assert.True(File.Exists(Path.Combine(factory.VehiclesUploadDir, protectedVehicle.ImageFileName!)));

        // 2. Vehículo sin reparaciones: al eliminarlo también desaparece su imagen del disco.
        using (var deletableForm = await BuildMultipartVehicleFormAsync(
            admin, "customer", "IMG-0005", imageBytes: Png))
        {
            (await admin.PostAsync("/vehicle/save", deletableForm)).AssertRedirectTo("/Vehicle/Details/");
        }

        var deletableVehicle = await factory.WithDbAsync(ctx =>
            ctx.Vehicles.AsNoTracking().SingleAsync(v => v.LicensePlate == "IMG-0005"));
        var deletableImagePath = Path.Combine(factory.VehiclesUploadDir, deletableVehicle.ImageFileName!);
        Assert.True(File.Exists(deletableImagePath));

        (await admin.PostForm($"/vehicle/delete/{deletableVehicle.Id}")).AssertRedirectTo("/Vehicle");
        Assert.False(File.Exists(deletableImagePath));
    }

    [Fact]
    public async Task VehiclesConfiguration_CustomMaxSizeIsEnforcedEndToEnd()
    {
        using var restrictedFactory = new VehicleImageAppFactory(maxVehicleImageBytes: 64);
        var admin = await restrictedFactory.AsAdmin();

        var oversizedPng = new byte[128];
        Png.CopyTo(oversizedPng, 0);

        var token = await admin.GetAntiforgeryTokenAsync("/vehicle/create");
        var ownerId = await restrictedFactory.UserIdAsync("customer");
        using var content = new MultipartFormDataContent
        {
            { new StringContent(token), "__RequestVerificationToken" },
            { new StringContent("0"), "Id" },
            { new StringContent("LIM-0001"), "LicensePlate" },
            { new StringContent(Guid.NewGuid().ToString("N")[..17].ToUpperInvariant()), "VIN" },
            { new StringContent("Ford"), "Brand" },
            { new StringContent("Focus"), "Model" },
            { new StringContent("2021"), "Year" },
            { new StringContent(nameof(FuelType.Diesel)), "FuelType" },
            { new StringContent("40000"), "Mileage" },
            { new StringContent(ownerId), "OwnerId" }
        };
        var file = new ByteArrayContent(oversizedPng);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        content.Add(file, "Image", "grande.png");

        var response = await admin.PostAsync("/vehicle/save", content);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("La imagen no puede superar 64 B.", await response.HtmlAsync());
        Assert.False(await restrictedFactory.WithDbAsync(ctx =>
            ctx.Vehicles.AnyAsync(v => v.LicensePlate == "LIM-0001")));
    }

    public sealed class VehicleImageAppFactory : AppFactory
    {
        private readonly long? maxVehicleImageBytes;
        private readonly string webRoot = Directory
            .CreateDirectory(Path.Combine(Path.GetTempPath(), $"g3-vehicles-webroot-{Guid.NewGuid():N}"))
            .FullName;

        public VehicleImageAppFactory()
        {
        }

        internal VehicleImageAppFactory(long maxVehicleImageBytes)
        {
            this.maxVehicleImageBytes = maxVehicleImageBytes;
        }

        public string VehiclesUploadDir => Path.Combine(webRoot, "uploads", "vehicles");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            if (maxVehicleImageBytes is { } limit)
            {
                builder.UseSetting("FileUploads:Images:Vehicles:MaxFileSizeBytes", limit.ToString());
            }
        }

        protected override void ConfigureExtraServices(IServiceCollection services)
        {
            services.AddSingleton(sp =>
            {
                var env = sp.GetRequiredService<IWebHostEnvironment>();
                return new ImageStorage(
                    new IsolatedWebRootEnvironment(env, webRoot),
                    sp.GetRequiredService<IOptions<ImageStorageOptions>>(),
                    sp.GetRequiredService<ILogger<ImageStorage>>(),
                    sp.GetRequiredService<IServiceScopeFactory>());
            });
        }

        private sealed class IsolatedWebRootEnvironment(IWebHostEnvironment inner, string webRootPath) : IWebHostEnvironment
        {
            public string WebRootPath { get; set; } = webRootPath;
            public IFileProvider WebRootFileProvider { get; set; } = inner.WebRootFileProvider;
            public string ApplicationName { get; set; } = inner.ApplicationName;
            public IFileProvider ContentRootFileProvider { get; set; } = inner.ContentRootFileProvider;
            public string ContentRootPath { get; set; } = inner.ContentRootPath;
            public string EnvironmentName { get; set; } = inner.EnvironmentName;
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing && Directory.Exists(webRoot))
            {
                try { Directory.Delete(webRoot, recursive: true); } catch (IOException) { }
            }
        }
    }
}
