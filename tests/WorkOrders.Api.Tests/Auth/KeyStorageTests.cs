using System.Net;
using WorkOrders.Domain;

namespace WorkOrders.Api.Tests.Auth;

/// <summary>
/// The login cookie is encrypted with the Data Protection keys. A new container starts without
/// the files of the old one, so the keys have to be in a folder that outlives it.
/// </summary>
public sealed class KeyStorageTests(ApiFixture fixture) : IDisposable
{
    private readonly DirectoryInfo _keys = Directory.CreateTempSubdirectory("workorders-keys-");
    private readonly DirectoryInfo _otherKeys = Directory.CreateTempSubdirectory("workorders-keys-");

    public void Dispose()
    {
        _keys.Delete(recursive: true);
        _otherKeys.Delete(recursive: true);
    }

    [Fact]
    public async Task A_new_instance_with_the_same_keys_folder_accepts_the_login()
    {
        var cookie = await LoginOnAnInstanceAsync(_keys);

        Assert.Equal(HttpStatusCode.OK, await AskWhoIAmOnANewInstanceAsync(_keys, cookie));
        Assert.NotEmpty(_keys.GetFiles("key-*.xml"));
    }

    [Fact]
    public async Task A_new_instance_with_other_keys_does_not_accept_the_login()
    {
        var cookie = await LoginOnAnInstanceAsync(_keys);

        Assert.Equal(HttpStatusCode.Unauthorized, await AskWhoIAmOnANewInstanceAsync(_otherKeys, cookie));
    }

    private async Task<string> LoginOnAnInstanceAsync(DirectoryInfo keys)
    {
        var login = await TestLogin.CreateAsync(fixture, Role.Technician);
        await using var factory = ApiWithKeysIn(keys);
        using var client = factory.CreateClient();

        using var response = await client.LoginAsync(login.Email, login.Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return AuthClient.CookieValue(response, "workorders.auth")
            ?? throw new InvalidOperationException("The login set no cookie.");
    }

    private async Task<HttpStatusCode> AskWhoIAmOnANewInstanceAsync(DirectoryInfo keys, string cookie)
    {
        await using var factory = ApiWithKeysIn(keys);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("Cookie", $"workorders.auth={cookie}");

        using var response = await client.GetAsync("/api/auth/me", TestContext.Current.CancellationToken);

        return response.StatusCode;
    }

    private Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> ApiWithKeysIn(DirectoryInfo keys) =>
        fixture.CreateFactory(
            fixture.ConnectionString,
            settings: [("DataProtection:KeysPath", keys.FullName), ("Login:AttemptsPerMinute", "100000"), ("SampleData:Enabled", "false")]);
}
