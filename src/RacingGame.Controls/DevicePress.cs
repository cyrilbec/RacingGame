namespace RacingGame.Controls;

/// <summary>A button or key edge seen on a device, stamped with <c>Stopwatch.GetTimestamp()</c> ticks.</summary>
public readonly record struct DevicePress(DeviceIdentity Device, InputElementId Input, long Timestamp);
