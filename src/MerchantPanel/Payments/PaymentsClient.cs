using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace MerchantPanel.Payments;

/// <summary>The payments API did not answer, or its answer made no sense.</summary>
public class PaymentsUnavailableException(Exception cause) : Exception("The payments API is not available.", cause);

/// <summary>
/// Calls the payments API for the signed-in user. Each request carries a token with the name and role of
/// that user, so the API checks the permission too. The token never reaches the browser.
/// </summary>
public class PaymentsClient(
    HttpClient http, IHttpContextAccessor context, SigningCredentials signingKey, ILogger<PaymentsClient> logger)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public Task<PaymentPage> ListAsync(PaymentFilter filter, int page)
    {
        var url = QueryHelpers.AddQueryString("panel/payments", new Dictionary<string, string?>
        {
            ["status"] = filter.Status?.ToString(),
            ["from"] = filter.From is { } from ? Display.StartOfDayUtc(from).ToString("O") : null,
            // The API leaves out the end of the range, so the last day ends where the next one starts.
            ["to"] = filter.To is { } to ? Display.StartOfDayUtc(to.AddDays(1)).ToString("O") : null,
            ["page"] = page.ToString(),
        });
        return SendAsync(HttpMethod.Get, url, async response =>
            await ReadAsync<PaymentPage>(response.EnsureSuccessStatusCode()));
    }

    /// <returns>Null if the payment does not exist.</returns>
    public Task<Payment?> FindAsync(Guid id) =>
        SendAsync(HttpMethod.Get, $"panel/payments/{id}", async response =>
            response.StatusCode == HttpStatusCode.NotFound
                ? null
                : await ReadAsync<Payment>(response.EnsureSuccessStatusCode()));

    /// <summary>Asks for a refund. The status of the payment tells whether it was confirmed.</summary>
    /// <returns>The reason if the refund was refused, or null.</returns>
    public Task<string?> RefundAsync(Guid id) =>
        SendAsync(HttpMethod.Post, $"panel/payments/{id}/refund", async response =>
        {
            if (response.StatusCode == HttpStatusCode.Conflict)
            {
                return (await ReadAsync<ProblemDetails>(response)).Detail;
            }

            response.EnsureSuccessStatusCode();
            return null;
        });

    private async Task<T> SendAsync<T>(HttpMethod method, string url, Func<HttpResponseMessage, Task<T>> read)
    {
        try
        {
            using var request = new HttpRequestMessage(method, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken());
            using var response = await http.SendAsync(request);
            return await read(response);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogError(e, "{Method} {Url} failed", method, url);
            throw new PaymentsUnavailableException(e);
        }
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<T>(Json) ?? throw new JsonException("Empty answer.");

    private string CreateToken()
    {
        var user = context.HttpContext!.User;
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "merchant-panel",
            Audience = "payment-orchestrator",
            Expires = DateTime.UtcNow.AddMinutes(1),
            Claims = new Dictionary<string, object>
            {
                ["name"] = user.Identity!.Name!,
                ["role"] = user.FindAll(ClaimTypes.Role).Select(c => c.Value).ToArray(),
            },
            SigningCredentials = signingKey,
        });
    }

    public static SigningCredentials SigningKey(string key) =>
        new(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256);
}
