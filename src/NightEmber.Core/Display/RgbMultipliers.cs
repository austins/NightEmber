namespace NightEmber.Core.Display;

/// <summary>
/// Contains normalized gamma-ramp multipliers for the red, green, and blue channels.
/// </summary>
/// <param name="Red">The red-channel multiplier.</param>
/// <param name="Green">The green-channel multiplier.</param>
/// <param name="Blue">The blue-channel multiplier.</param>
public readonly record struct RgbMultipliers(double Red, double Green, double Blue);
