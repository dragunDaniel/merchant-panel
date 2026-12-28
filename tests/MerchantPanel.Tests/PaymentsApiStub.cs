using System.Net;
using System.Text;
using System.Text.Json;
using System.Web;

namespace MerchantPanel.Tests;

public record ReceivedRequest(string Method, string Url, string Token);

/// <summary>
/// Answers like the payments API and keeps what it received. The API has its own tests, in its own
/// repository, against the real processors and database.
/// </summary>
public sealed class PaymentsApiStub : HttpMessageHandler
{
    private readonly Dictionary<Guid, string> _statuses = [];

    public List<ReceivedRequest> Received { get; } = [];
    public IEnumerable<ReceivedRequest> Refunds => Received.Where(r => r.Method == "POST");

    /// <summary>What the API answers to a refund: Refunded, RefundPending or Rejected.</summary>
    public string RefundResult { get; set; } = "Refunded";
    public bool IsDown { get; set; }
    public const int Pages = 3;

    public Guid AddPayment(string status = "Approved")
    {
        var id = Guid.NewGuid();
        _statuses[id] = status;
        return id;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        var url = request.RequestUri!;
        Received.Add(new(request.Method.Method, Uri.UnescapeDataString(url.PathAndQuery), request.Headers.Authorization!.Parameter!));
        if (IsDown)
        {
            throw new HttpRequestException(HttpRequestError.ConnectionError);
        }

        if (url.AbsolutePath == "/panel/payments")
        {
            return Answer(HttpStatusCode.OK, new
            {
                items = _statuses.Keys.Select(Body),
                page = int.Parse(HttpUtility.ParseQueryString(url.Query)["page"]!),
                pages = Pages,
                total = _statuses.Count,
            });
        }

        var id = Guid.Parse(url.Segments[3].TrimEnd('/'));
        if (!_statuses.ContainsKey(id))
        {
            return Answer(HttpStatusCode.NotFound, new { status = 404 });
        }

        if (request.Method == HttpMethod.Post)
        {
            if (RefundResult == "Rejected")
            {
                return Answer(HttpStatusCode.Conflict, new { detail = "The processor rejected the refund." });
            }

            _statuses[id] = RefundResult;
        }

        return Answer(HttpStatusCode.OK, Body(id));
    }

    private object Body(Guid id)
    {
        var status = _statuses[id];
        return new
        {
            id,
            status,
            amountMinor = 150_050,
            currency = "ARS",
            // 1:30 in the morning in UTC is still the day before in Argentina.
            createdAt = "2026-12-28T01:30:00+00:00",
            refundId = status == "Refunded" ? "re_123" : null,
            attempts = new[]
            {
                new { processor = "alpha", status = "NotCharged", chargeId = (string?)null, detail = (string?)"timeout" },
                status is "Approved" or "RefundPending" or "Refunded"
                    ? new { processor = "beta", status = "Approved", chargeId = (string?)"ch_123", detail = (string?)null }
                    : new { processor = "beta", status = "Declined", chargeId = (string?)null, detail = (string?)"insufficient_funds" },
            },
        };
    }

    private static Task<HttpResponseMessage> Answer(HttpStatusCode status, object body) =>
        Task.FromResult(new HttpResponseMessage(status)
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"),
        });
}
