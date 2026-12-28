using System.Net;
using MerchantPanel.Payments;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace MerchantPanel.Tests;

/// <summary>The real panel with its own database. Only the payments API is replaced.</summary>
public sealed class PanelFixture(SqlServerFixture sqlServer) : IAsyncLifetime
{
    public const string JwtKey = "a-key-only-for-tests-with-64-chars-0123456789-0123456789-0123456";
    public const string AdminPassword = "Admin-password-1";
    public const string OperatorPassword = "Operator-password-1";

    private WebApplicationFactory<PaymentsClient> _panel = null!;

    public PaymentsApiStub Api { get; } = new();

    public ValueTask InitializeAsync()
    {
        _panel = new WebApplicationFactory<PaymentsClient>().WithWebHostBuilder(host =>
        {
            host.UseSetting("ConnectionStrings:Panel", sqlServer.NewDatabase());
            host.UseSetting("PaymentsApiUrl", "http://payments");
            host.UseSetting("PanelJwtKey", JwtKey);
            host.UseSetting("AdminPassword", AdminPassword);
            host.UseSetting("OperatorPassword", OperatorPassword);
            host.UseSetting("Logging:LogLevel:Default", "None");
            host.UseEnvironment("Production");
            host.ConfigureTestServices(services =>
                services.AddHttpClient<PaymentsClient>().ConfigurePrimaryHttpMessageHandler(() => Api));
        });
        return ValueTask.CompletedTask;
    }

    /// <summary>A browser with its own cookies. It does not follow redirects, so the tests can see them.</summary>
    public HttpClient NewBrowser() => _panel.CreateClient(new() { AllowAutoRedirect = false });

    public Task<HttpClient> AdminAsync() => SignedInAsync("admin", AdminPassword);

    public Task<HttpClient> OperatorAsync() => SignedInAsync("operator", OperatorPassword);

    public static Task<HttpResponseMessage> SignInAsync(
        HttpClient browser, string userName, string password, string url = "/login") =>
        SubmitAsync(browser, url, "login", ("Input.UserName", userName), ("Input.Password", password));

    public static Task<HttpResponseMessage> SubmitAsync(
        HttpClient browser, string url, string form, params (string Name, string Value)[] fields) =>
        browser.PostAsync(url, new FormUrlEncodedContent(
            fields.Append(("_handler", form)).ToDictionary(f => f.Item1, f => f.Item2)));

    private async Task<HttpClient> SignedInAsync(string userName, string password)
    {
        var browser = NewBrowser();
        var response = await SignInAsync(browser, userName, password);
        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        return browser;
    }

    public async ValueTask DisposeAsync() => await _panel.DisposeAsync();
}
