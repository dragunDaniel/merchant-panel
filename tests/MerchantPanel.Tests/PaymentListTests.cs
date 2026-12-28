using System.Net;

namespace MerchantPanel.Tests;

public class PaymentListTests(PanelFixture panel) : IClassFixture<PanelFixture>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private async Task<string> OpenAsync(string url)
    {
        var browser = await panel.OperatorAsync();
        var response = await browser.GetAsync(url, Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync(Token);
    }

    [Fact]
    public async Task Shows_each_payment_in_the_format_and_time_of_the_merchant()
    {
        var id = panel.Api.AddPayment("RefundPending");

        var html = WebUtility.HtmlDecode(await OpenAsync("/"));

        Assert.Contains($"payments/{id}", html);
        Assert.Contains("ARS 1,500.50", html);
        Assert.Contains("27\u00A0Dec\u00A02026, 22:30", html);
        Assert.Contains("Refund pending", html);
        Assert.Contains("beta", html);
    }

    [Theory]
    [InlineData("status=Declined", "status=Declined&page=1")]
    // The days of the merchant start at 3:00 UTC, and the last one is included.
    [InlineData("from=2026-12-01&to=2026-12-31",
        "from=2026-12-01T03:00:00.0000000Z&to=2027-01-01T03:00:00.0000000Z&page=1")]
    [InlineData("status=Approved&page=3", "status=Approved&page=3")]
    // What the form sends when nothing is chosen, and what someone can write in the address bar.
    [InlineData("status=&from=&to=", "page=1")]
    [InlineData("status=Lost&from=yesterday&to=9999-12-31&page=-2", "page=1")]
    public async Task Filters_reach_the_api(string query, string expected)
    {
        await OpenAsync($"/?{query}");

        Assert.Equal($"/panel/payments?{expected}", panel.Api.Received[^1].Url);
    }

    [Fact]
    public async Task Links_between_pages_keep_the_filters()
    {
        panel.Api.AddPayment();

        var html = WebUtility.HtmlDecode(await OpenAsync("/?status=Approved&page=2"));

        Assert.Contains("Page 2 of 3", html);
        Assert.Contains("/?status=Approved&page=1\"", html);
        Assert.Contains("/?status=Approved&page=3\"", html);
    }

    [Fact]
    public async Task Page_past_the_end_leads_to_the_last_one()
    {
        var response = await (await panel.OperatorAsync()).GetAsync("/?status=Approved&page=9", Token);

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.EndsWith("/?status=Approved&page=3", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Says_so_when_the_api_does_not_answer()
    {
        panel.Api.IsDown = true;
        try
        {
            Assert.Contains("The payments service is not answering", await OpenAsync("/"));
            Assert.Contains("The payments service is not answering", await OpenAsync($"/payments/{Guid.NewGuid()}"));
        }
        finally
        {
            panel.Api.IsDown = false;
        }
    }
}
