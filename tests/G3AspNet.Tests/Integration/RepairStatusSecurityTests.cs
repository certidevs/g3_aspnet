using System.Net;
using G3AspNet.Models.Enum;

namespace G3AspNet.Tests.Integration;

/// <summary>
/// Los botones de estado del inicio son atajos: el servidor comprueba rol, propiedad, cambio de
/// estado y token antifalsificación aunque la petición se fabrique a mano.
/// </summary>
public sealed class RepairStatusSecurityTests(AppFactory factory) : IClassFixture<AppFactory>
{
    private static readonly Dictionary<string, string> Home = new() { ["returnUrl"] = "/" };

    private async Task<RepairStatus> StatusAsync(int id) => (await factory.GetRepairAsync(id)).Status;

    private Task<HttpClient> ClientAsync(string account) => account switch
    {
        "admin" => factory.AsAdmin(),
        "mechanic" => factory.AsMechanic(),
        "mechanic2" => factory.AsMechanic2(),
        "customer" => factory.AsCustomer(),
        "customer2" => factory.AsCustomer2(),
        _ => factory.AsUser()
    };

    public static TheoryData<string, string, RepairStatus> ForbiddenRequests()
    {
        var data = new TheoryData<string, string, RepairStatus>();
        var actions = new[]
        {
            ("start", RepairStatus.Pending),
            ("waitforparts", RepairStatus.InProgress),
            ("complete", RepairStatus.InProgress),
            ("deliver", RepairStatus.Completed)
        };

        foreach (var (action, status) in actions)
        {
            // El propietario del vehículo, otro cliente, una cuenta sin rol y un mecánico ajeno.
            foreach (var account in new[] { "customer", "customer2", "user", "mechanic2" })
            {
                data.Add(account, action, status);
            }
        }

        // Entregar es solo de administración, también para el mecánico asignado.
        data.Add("mechanic", "deliver", RepairStatus.Completed);
        return data;
    }

    [Theory]
    [MemberData(nameof(ForbiddenRequests))]
    public async Task OtherRolesAndForeignAccounts_CannotChangeTheStatus(
        string account, string action, RepairStatus status)
    {
        var repair = await factory.CreateRepairAsync("customer", "mechanic", status, 1m);

        var response = await (await ClientAsync(account)).PostForm($"/repairs/{action}/{repair.Id}", Home);

        response.AssertForbidden();
        Assert.Equal(status, await StatusAsync(repair.Id));
    }

    [Theory]
    [InlineData("mechanic", "complete", RepairStatus.Pending)]
    [InlineData("mechanic", "complete", RepairStatus.WaitingParts)]
    [InlineData("mechanic", "waitforparts", RepairStatus.Pending)]
    [InlineData("mechanic", "start", RepairStatus.InProgress)]
    [InlineData("admin", "start", RepairStatus.Completed)]
    [InlineData("admin", "start", RepairStatus.Delivered)]
    [InlineData("admin", "deliver", RepairStatus.InProgress)]
    [InlineData("admin", "deliver", RepairStatus.Delivered)]
    public async Task TransitionsOutsideTheTable_LeaveTheRepairUntouched(
        string account, string action, RepairStatus status)
    {
        var repair = await factory.CreateRepairAsync("customer", "mechanic", status, 1m);

        await (await ClientAsync(account)).PostForm($"/repairs/{action}/{repair.Id}", Home);

        Assert.Equal(status, await StatusAsync(repair.Id));
    }

    [Theory]
    [InlineData("start", RepairStatus.Pending)]
    [InlineData("waitforparts", RepairStatus.InProgress)]
    [InlineData("complete", RepairStatus.InProgress)]
    [InlineData("deliver", RepairStatus.Completed)]
    public async Task AnonymousRequestsAndMissingTokens_AreRejected(string action, RepairStatus status)
    {
        var repair = await factory.CreateRepairAsync("customer", "mechanic", status, 1m);
        var url = $"/repairs/{action}/{repair.Id}";

        var anonymous = await factory.CreateAnonymousClient()
            .PostAsync(url, new FormUrlEncodedContent(Home));
        var withoutToken = await (await factory.AsAdmin()).PostAsync(url, new FormUrlEncodedContent(Home));
        var asGet = await (await factory.AsAdmin()).GetAsync(url);

        Assert.NotEqual(HttpStatusCode.OK, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, withoutToken.StatusCode);
        Assert.False(asGet.IsSuccessStatusCode);
        Assert.Equal(status, await StatusAsync(repair.Id));
    }

    [Theory]
    [InlineData("start", RepairStatus.Pending)]
    [InlineData("waitforparts", RepairStatus.InProgress)]
    [InlineData("complete", RepairStatus.InProgress)]
    public async Task ExternalReturnUrls_AreIgnored(string action, RepairStatus status)
    {
        var repair = await factory.CreateRepairAsync("customer", "mechanic", status, 1m);

        var response = await (await factory.AsMechanic()).PostForm(
            $"/repairs/{action}/{repair.Id}", new() { ["returnUrl"] = "https://example.com/" });

        response.AssertRedirectTo($"/Repairs/Details/{repair.Id}");
    }
}
