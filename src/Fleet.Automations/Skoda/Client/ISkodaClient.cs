using Fleet.Automations.Skoda.Client.Models;

namespace Fleet.Automations.Skoda.Client;

public interface ISkodaClient
{
    Task<VehicleResponse> GetVehicleAsync(string apiKey, string vin, CancellationToken cancellationToken = default);
}
