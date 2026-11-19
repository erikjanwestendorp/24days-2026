using System.Net;
using Fleet.Automations.Skoda.Client.Models;

namespace Fleet.Automations.Skoda.Client;

internal sealed class SkodaClientException(
    string message,
    HttpStatusCode statusCode,
    ProblemDetail? problem,
    string? response)
    : HttpRequestException(message, null, statusCode)
{
    public ProblemDetail? Problem { get; } = problem;
    public string? Response { get; } = response;
}