namespace Fleet.Automations.Vehicles;

/// <summary>
/// Output of <see cref="SaveVehicleSnapshotAction"/>.
/// </summary>
public sealed class SaveVehicleSnapshotOutput
{
    /// <summary>Key of the Vehicle node.</summary>
    public Guid ContentKey { get; set; }

    /// <summary>Name of the Vehicle node.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>The VIN, normalised to upper case.</summary>
    public string Vin { get; set; } = string.Empty;

    /// <summary>Whether the node was created in this run.</summary>
    public bool Created { get; set; }

    /// <summary>Whether anything was saved; <c>false</c> when the snapshot matched the node.</summary>
    public bool Saved { get; set; }

    /// <summary>Whether the node was published in this run.</summary>
    public bool Published { get; set; }
}
