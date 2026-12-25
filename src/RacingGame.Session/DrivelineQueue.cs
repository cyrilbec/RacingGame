using RacingGame.Physics.Contracts;

namespace RacingGame.Session;

/// <summary>Engine and driveline of the player's car, one sample per physics step.</summary>
public sealed class DrivelineQueue(int rateHz) : StepQueue<DrivelineSample>(rateHz);

/// <summary>Tyres and body contacts of the player's car, one sample per physics step.</summary>
public sealed class ContactQueue(int rateHz) : StepQueue<ContactSample>(rateHz);
