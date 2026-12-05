namespace NightEmber.Core.Scheduling;

/// <summary>
/// Represents the coordinates and source label used for solar calculations.
/// </summary>
/// <param name="Latitude">Latitude in degrees.</param>
/// <param name="Longitude">Longitude in degrees.</param>
/// <param name="Source">A human-readable description of the coordinate source.</param>
public readonly record struct SolarLocation(double Latitude, double Longitude, string Source);
