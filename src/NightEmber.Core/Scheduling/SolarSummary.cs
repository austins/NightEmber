namespace NightEmber.Core.Scheduling;

/// <summary>
/// Describes estimated solar events and the location source used to calculate them.
/// </summary>
/// <param name="Sunrise">The estimated local sunrise, if one occurs.</param>
/// <param name="Sunset">The estimated local sunset, if one occurs.</param>
/// <param name="Source">A description of the location approximation.</param>
public readonly record struct SolarSummary(DateTime? Sunrise, DateTime? Sunset, string Source);
