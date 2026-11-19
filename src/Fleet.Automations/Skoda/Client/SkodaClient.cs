using System.Net.Http.Json;
using System.Text.Json;
using Fleet.Automations.Skoda.Client.Models;

namespace Fleet.Automations.Skoda.Client;

internal sealed class SkodaClient(HttpClient httpClient) : ISkodaClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<VehicleResponse> GetVehicleAsync(
        string apiKey,
        string vin,
        CancellationToken cancellationToken = default)
    {
        using var request = CreateRequest(HttpMethod.Get, apiKey, $"api/v1/vehicles/{EscapeVin(vin)}");
        using var response = await httpClient.SendAsync(request, cancellationToken);

        await EnsureSuccessAsync(response, cancellationToken);

        return await response.Content.ReadFromJsonAsync<VehicleResponse>(JsonOptions, cancellationToken)
            ?? throw new InvalidOperationException("The Škoda API returned an empty vehicle response.");
    }

    private static HttpRequestMessage CreateRequest(HttpMethod method, string apiKey, string url)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(url);

        var request = new HttpRequestMessage(method, url);
        request.Headers.Add("X-API-Key", apiKey);
        request.Headers.Accept.ParseAdd("application/json");
        return request;
    }

    private static string EscapeVin(string vin)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(vin);
        return Uri.EscapeDataString(vin);
    }

    private static async Task EnsureSuccessAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
            return;

        // Read the body once as a string and parse the JSON from that - some HttpContent
        // implementations (a real network response chief among them) back a forward-only
        // stream, so reading it a second time after ReadFromJsonAsync already consumed it
        // silently returns empty content instead of the actual body.
        var rawResponse = await response.Content.ReadAsStringAsync(cancellationToken);

        ProblemDetail? problem = null;

        try
        {
            problem = JsonSerializer.Deserialize<ProblemDetail>(rawResponse, JsonOptions);
        }
        catch (JsonException)
        {
            // Fall back to the raw response below.
        }

        throw new SkodaClientException(
            problem?.Detail ?? problem?.Title ?? $"Škoda API request failed with status code {(int)response.StatusCode}.",
            response.StatusCode,
            problem,
            rawResponse);
    }
}
