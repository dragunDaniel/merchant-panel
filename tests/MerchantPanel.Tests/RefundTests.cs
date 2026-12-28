using System.Net;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace MerchantPanel.Tests;

public class RefundTests(PanelFixture panel) : IClassFixture<PanelFixture>
{
    private const string RefundButton = "Refund this payment";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static Task<HttpResponseMessage> RefundAsync(HttpClient browser, Guid id) =>
        PanelFixture.SubmitAsync(browser, $"/payments/{id}", "refund");

    private int RefundsOf(Guid id) => panel.Api.Refunds.Count(r => r.Url.Contains(id.ToString()));

    [Fact]
    public async Task Admin_refunds_a_payment()
    {
        var id = panel.Api.AddPayment();
        var browser = await panel.AdminAsync();
        Assert.Contains(RefundButton, await browser.GetStringAsync($"/payments/{id}", Token));

        var response = await RefundAsync(browser, id);

        // A redirect, so refreshing the result does not send the form again.
        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        var html = await browser.GetStringAsync(response.Headers.Location, Token);
        Assert.Contains("Refunded", html);
        Assert.Contains("re_123", html);
        Assert.DoesNotContain(RefundButton, html);
        Assert.Equal(1, RefundsOf(id));
    }

    [Fact]
    public async Task Operator_sees_the_payment_but_cannot_refund_it()
    {
        var id = panel.Api.AddPayment();
        var browser = await panel.OperatorAsync();

        var html = await browser.GetStringAsync($"/payments/{id}", Token);
        var response = await RefundAsync(browser, id);

        Assert.Contains("ARS 1,500.50", html);
        Assert.DoesNotContain(RefundButton, html);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, RefundsOf(id));
    }

    [Fact]
    public async Task Repeating_a_finished_refund_shows_its_result()
    {
        var id = panel.Api.AddPayment("Refunded");

        var response = await RefundAsync(await panel.AdminAsync(), id);

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
    }

    [Fact]
    public async Task Refund_without_confirmation_can_be_asked_again()
    {
        var id = panel.Api.AddPayment("RefundPending");

        var html = await (await panel.AdminAsync()).GetStringAsync($"/payments/{id}", Token);

        Assert.Contains("has not confirmed this refund yet", html);
        Assert.Contains("Ask again", html);
    }

    [Fact]
    public async Task Rejected_refund_says_why()
    {
        var id = panel.Api.AddPayment();
        panel.Api.RefundResult = "Rejected";
        try
        {
            var response = await RefundAsync(await panel.AdminAsync(), id);

            Assert.Contains("The processor rejected the refund.", await response.Content.ReadAsStringAsync(Token));
        }
        finally
        {
            panel.Api.RefundResult = "Refunded";
        }
    }

    [Fact]
    public async Task Service_that_stops_answering_is_explained()
    {
        var id = panel.Api.AddPayment();
        var browser = await panel.AdminAsync();
        panel.Api.IsDown = true;
        try
        {
            var response = await RefundAsync(browser, id);

            Assert.Contains("the refund may have started", await response.Content.ReadAsStringAsync(Token));
        }
        finally
        {
            panel.Api.IsDown = false;
        }
    }

    [Theory]
    [InlineData("Declined")]
    [InlineData("Failed")]
    [InlineData("Pending")]
    [InlineData("Refunded")]
    public async Task Only_an_approved_payment_offers_a_refund(string status)
    {
        var id = panel.Api.AddPayment(status);

        Assert.DoesNotContain(RefundButton,
            await (await panel.AdminAsync()).GetStringAsync($"/payments/{id}", Token));
    }

    [Theory]
    [InlineData("Sec-Fetch-Site", "cross-site")]
    [InlineData("Origin", "https://evil.example")]
    public async Task Form_sent_from_another_site_does_not_refund(string header, string value)
    {
        var id = panel.Api.AddPayment();
        var browser = await panel.AdminAsync();
        browser.DefaultRequestHeaders.Add(header, value);

        var response = await RefundAsync(browser, id);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, RefundsOf(id));
    }

    [Fact]
    public async Task Unknown_payment_is_not_found()
    {
        var response = await (await panel.AdminAsync()).GetAsync($"/payments/{Guid.NewGuid()}", Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("does not exist", await response.Content.ReadAsStringAsync(Token));
    }

    [Theory]
    [InlineData("admin", "Admin")]
    [InlineData("operator", "Operator")]
    public async Task Requests_to_the_api_carry_the_name_and_role_of_the_user(string userName, string role)
    {
        var id = panel.Api.AddPayment();
        var browser = userName == "admin" ? await panel.AdminAsync() : await panel.OperatorAsync();
        await browser.GetAsync($"/payments/{id}", Token);

        var token = panel.Api.Received.Last(r => r.Url.Contains(id.ToString())).Token;
        // The same checks that the API makes.
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidIssuer = "merchant-panel",
            ValidAudience = "payment-orchestrator",
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(PanelFixture.JwtKey)),
            NameClaimType = "name",
            RoleClaimType = "role",
        });

        Assert.True(result.IsValid, result.Exception?.Message);
        Assert.Equal(userName, result.ClaimsIdentity.Name);
        Assert.Equal([role], result.ClaimsIdentity.FindAll("role").Select(c => c.Value));
        Assert.True(result.SecurityToken.ValidTo < DateTime.UtcNow.AddMinutes(2));
    }
}
