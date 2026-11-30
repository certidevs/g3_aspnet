using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using G3AspNet.Localization;
using G3AspNet.Models.Enum;
using Microsoft.AspNetCore.Identity;

namespace G3AspNet.Tests.Integration;

/// <summary>Los avisos que ve el usuario (Identity, formularios y validación en el navegador) están en español.</summary>
public sealed partial class SpanishMessagesTests(AppFactory factory) : IClassFixture<AppFactory>
{
    [GeneratedRegex(@"\b(the|field|is required|must|is not|invalid|passwords?|already taken|incorrect|parameter|value)\b",
        RegexOptions.IgnoreCase)]
    private static partial Regex English();

    // Textos de error: los mensajes junto a cada campo, el resumen y los que se envían al navegador.
    [GeneratedRegex("""class="[^"]*field-validation-error[^"]*"[^>]*>(?<text>.*?)</span>""", RegexOptions.Singleline)]
    private static partial Regex FieldErrors();

    [GeneratedRegex("""class="[^"]*validation-summary-errors[^"]*"[^>]*>(?<text>.*?)</div>""", RegexOptions.Singleline)]
    private static partial Regex SummaryErrors();

    [GeneratedRegex(@"data-val-[a-z]+=""(?<text>[^""]*)""")]
    private static partial Regex ClientMessages();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Tags();

    private static List<string> Messages(string html, params Regex[] patterns) => patterns
        .SelectMany(pattern => pattern.Matches(html))
        .Select(match => Tags().Replace(match.Groups["text"].Value, " ").Trim())
        .Where(text => text.Length > 0)
        .ToList();

    private static void AssertSpanish(IEnumerable<string> messages) =>
        Assert.All(messages, message => Assert.DoesNotMatch(English(), message));

    private static async Task<List<string>> ServerErrorsAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var errors = Messages(await response.HtmlAsync(), FieldErrors(), SummaryErrors());
        Assert.NotEmpty(errors);
        return errors;
    }

    private static Dictionary<string, string> Registration(string username, string email, string password) => new()
    {
        ["Username"] = username,
        ["Email"] = email,
        ["Password"] = password,
        ["ConfirmPassword"] = password
    };

    private Task<HttpResponseMessage> RegisterAsync(Dictionary<string, string> form) =>
        factory.CreateAnonymousClient().PostFormAsync("/account/register", "/account/register", form);

    [Theory]
    [InlineData("/account/login", null)]
    [InlineData("/account/register", null)]
    [InlineData("/users/create", "admin")]
    [InlineData("/profile/edit", "admin")]
    [InlineData("/profile/changepassword", "admin")]
    [InlineData("/profile/twofactor", "admin")]
    [InlineData("/vehicle/create", "admin")]
    [InlineData("/repairs/create", "admin")]
    [InlineData("/repairparts/create", "admin")]
    [InlineData("/spareparts/create", "admin")]
    public async Task BrowserValidationMessages_AreSpanish(string url, string? username)
    {
        var client = username is null ? factory.CreateAnonymousClient() : await factory.AsAdmin();

        var messages = Messages(await (await client.GetAsync(url)).HtmlAsync(), ClientMessages());

        Assert.NotEmpty(messages);
        AssertSpanish(messages);
    }

    [Fact]
    public async Task EditUser_InvalidEmail_ShowsSpanishError()
    {
        var id = await factory.UserIdAsync("user");
        var response = await (await factory.AsAdmin()).PostForm($"/users/edit/{id}", new()
        {
            ["Id"] = id,
            ["DisplayName"] = "Usuario",
            ["Email"] = "no-es-un-email",
            ["Role"] = "User"
        });

        var errors = await ServerErrorsAsync(response);

        AssertSpanish(errors);
        Assert.Contains("El campo Email no es un email válido.", errors);
    }

    [Fact]
    public void IdentityDescriber_TranslatesEveryError()
    {
        var pending = typeof(IdentityErrorDescriber)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(method => method.ReturnType == typeof(IdentityError))
            .Where(method => typeof(SpanishIdentityErrorDescriber)
                .GetMethod(method.Name)!.DeclaringType != typeof(SpanishIdentityErrorDescriber))
            .Select(method => method.Name);

        Assert.Empty(pending);
    }

    [Theory]
    [InlineData("/users/create")]
    [InlineData("/profile/changepassword")]
    [InlineData("/spareparts/save")]
    [InlineData("/vehicle/save")]
    [InlineData("/repairs/create")]
    public async Task EmptyForms_ShowSpanishErrors(string url)
    {
        var response = await (await factory.AsAdmin()).PostForm(url, new()
        {
            // Los campos presentes pero vacíos son los que producen los avisos de tipos numéricos y fechas.
            ["Stock"] = "", ["UnitPrice"] = "", ["Year"] = "", ["OpenedAt"] = "", ["RepairType"] = ""
        });

        AssertSpanish(await ServerErrorsAsync(response));
    }

    [Fact]
    public async Task ValuesThatAreNotNumbersOrDates_ShowSpanishErrors()
    {
        var response = await (await factory.AsAdmin()).PostForm("/repairs/create", new()
        {
            ["VehicleId"] = "abc",
            ["MileageAtEntry"] = "muchos",
            ["OpenedAt"] = "ayer",
            ["RepairType"] = "Inexistente"
        });

        AssertSpanish(await ServerErrorsAsync(response));
    }

    [Fact]
    public async Task Register_WeakPassword_ExplainsTheRulesInSpanish()
    {
        var errors = await ServerErrorsAsync(await RegisterAsync(
            Registration("nueva", "nueva@taller.local", "abcdefgh")));

        AssertSpanish(errors);
        Assert.Contains(errors, error => error.Contains("al menos un número"));
        Assert.Contains(errors, error => error.Contains("al menos un símbolo"));
    }

    [Fact]
    public async Task Register_ShortFields_ShowSpanishLengthErrors()
    {
        var errors = await ServerErrorsAsync(await RegisterAsync(Registration("ab", "otra@taller.local", "a1!")));

        AssertSpanish(errors);
        Assert.Contains(errors, error => error.Contains("El campo Usuario debe tener entre 3 y 50 caracteres."));
        Assert.Contains(errors, error => error.Contains("El campo Contraseña debe tener entre 8 y 100 caracteres."));
    }

    [Theory]
    [InlineData("admin", "libre@taller.local", "El usuario «admin» ya está en uso.")]
    [InlineData("libre", "admin@g3.local", "El email «admin@g3.local» ya está en uso.")]
    [InlineData("con espacios", "espacios@taller.local", "solo puede contener letras")]
    public async Task Register_RejectedByIdentity_ShowsSpanishError(string username, string email, string expected)
    {
        var errors = await ServerErrorsAsync(await RegisterAsync(Registration(username, email, "Nuevo1234!")));

        AssertSpanish(errors);
        Assert.Contains(errors, error => error.Contains(expected));
    }

    [Fact]
    public async Task ChangePassword_WrongCurrentPassword_ShowsSpanishError()
    {
        var response = await (await factory.AsUser()).PostForm("/profile/changepassword", new()
        {
            ["CurrentPassword"] = "NoEsLaMia1!",
            ["NewPassword"] = "Distinta123!",
            ["ConfirmPassword"] = "Distinta123!"
        });

        var errors = await ServerErrorsAsync(response);

        AssertSpanish(errors);
        Assert.Contains(errors, error => error.Contains("La contraseña actual no es correcta."));
    }

    [Fact]
    public async Task AddPart_TooManyUnits_ShowsOnlyTheSpanishMessage()
    {
        var part = await factory.CreateSparePartAsync(stock: 5000);
        var repair = await factory.CreateRepairAsync("customer", "mechanic", RepairStatus.InProgress);
        var admin = await factory.AsAdmin();

        await admin.PostForm($"/repairs/addpart/{repair.Id}",
            new() { ["sparePartId"] = part.Id.ToString(), ["quantity"] = "1001" });
        var html = await (await admin.GetAsync($"/repairs/details/{repair.Id}")).HtmlAsync();

        Assert.Contains("La cantidad no puede superar las 1000 unidades por línea.", html);
        Assert.DoesNotContain("Parameter", html);
    }
}
