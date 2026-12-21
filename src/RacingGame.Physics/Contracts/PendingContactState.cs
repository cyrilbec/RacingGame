using System.Numerics;

namespace RacingGame.Physics.Contracts;

/// <summary>Absolute state of the contact a car holds until its next step: velocity changes (world frame), position shift and the presence flag.</summary>
public readonly record struct PendingContactState(Vector3 LinearVelocity, Vector3 AngularVelocity, Vector3 PositionShift, bool HasContact);
