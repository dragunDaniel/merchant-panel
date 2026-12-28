using System.Net;

namespace MerchantPanel.Tests;

public class SignInTests(PanelFixture panel) : IClassFixture<PanelFixture>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/")]
    [InlineData("/payments/3f0c1c1e-0000-0000-0000-000000000000")]
    public async Task Without_a_session_every_page_asks_to_sign_in(string url)
    {
        var response = await panel.NewBrowser().GetAsync(url, Token);

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.StartsWith("/login?", response.Headers.Location!.PathAndQuery);
        Assert.Empty(panel.Api.Received);
    }

    [Theory]
    [InlineData("/login", "/")]
    [InlineData("/login?ReturnUrl=%2Fpayments%2F1", "/payments/1")]
    [InlineData("/login?ReturnUrl=https%3A%2F%2Fevil.example", "/")]
    [InlineData("/login?ReturnUrl=%2F%2Fevil.example", "/")]
    public async Task Signing_in_leads_to_the_requested_page_of_the_panel(string url, string destination)
    {
        var response = await PanelFixture.SignInAsync(
            panel.NewBrowser(), "operator", PanelFixture.OperatorPassword, url);

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal(new Uri(new Uri("http://localhost"), destination),
            new Uri(new Uri("http://localhost"), response.Headers.Location!));
    }

    [Theory]
    [InlineData("operator")]
    [InlineData("nobody")]
    public async Task Wrong_password_and_unknown_user_get_the_same_answer(string userName)
    {
        var browser = panel.NewBrowser();

        var response = await PanelFixture.SignInAsync(browser, userName, "not-the-password");

        var html = await response.Content.ReadAsStringAsync(Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Wrong user name or password", html);
        Assert.DoesNotContain("not-the-password", html);
        Assert.Equal(HttpStatusCode.Found, (await browser.GetAsync("/", Token)).StatusCode);
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account()
    {
        // The other tests of this class use the operator.
        for (var i = 0; i < 5; i++)
        {
            await PanelFixture.SignInAsync(panel.NewBrowser(), "admin", "not-the-password");
        }

        var response = await PanelFixture.SignInAsync(panel.NewBrowser(), "admin", PanelFixture.AdminPassword);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("the account is locked", await response.Content.ReadAsStringAsync(Token));
    }

    [Fact]
    public async Task Signing_out_ends_the_session()
    {
        var browser = await panel.OperatorAsync();
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/", Token)).StatusCode);

        await PanelFixture.SubmitAsync(browser, "/", "sign-out");

        Assert.Equal(HttpStatusCode.Found, (await browser.GetAsync("/", Token)).StatusCode);
    }
}
