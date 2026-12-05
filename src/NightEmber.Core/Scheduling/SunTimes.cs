namespace NightEmber.Core.Scheduling;

/// <summary>
/// Contains calculated local sunrise and sunset values.
/// </summary>
/// <param name="Sunrise">The local sunrise, if one occurs.</param>
/// <param name="Sunset">The local sunset, if one occurs.</param>
internal readonly record struct SunTimes(DateTime? Sunrise, DateTime? Sunset);
