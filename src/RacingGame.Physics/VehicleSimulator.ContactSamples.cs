using System.Numerics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics;

// Contacts published step by step for the contact sounds. Diagnostics only: nothing here is read by the solver nor saved with its state.
public sealed partial class VehicleSimulator : IContactSource
{
    private BodyContactSamples _bodyContacts;
    private int _bodyContactCount;

    /// <inheritdoc />
    public void TakeContacts(out ContactSample sample)
    {
        sample = new ContactSample { SpeedMps = _velocity.Length(), BodyCount = _bodyContactCount, Bodies = _bodyContacts };
        _bodyContactCount = 0;
        for (int wheel = 0; wheel < WheelContactSamples.Count; wheel++)
        {
            ref readonly WheelTelemetry w = ref _wheelTelemetry[wheel];
            float tread = MathF.Abs(_wheelAngularSpeed[wheel]) * _specs.WheelRadius(wheel < 2);
            if (!w.HasContact)
            {
                sample.Wheels[wheel] = new WheelContactSample { TreadMps = tread, TreadTemperatureC = _tireTempC[wheel] };
                continue;
            }
            sample.Wheels[wheel] = new WheelContactSample
            {
                LoadNewtons = w.NormalLoadNewtons,
                LongitudinalForceNewtons = w.LongitudinalForceNewtons,
                LateralForceNewtons = w.LateralForceNewtons,
                SlideMps = w.SlideSpeedMps,
                TreadMps = tread,
                Sliding01 = Math.Clamp(w.TireSaturation, 0f, 1f),
                TreadTemperatureC = _tireTempC[wheel],
                WaterDepthMeters = w.WaterDepthMeters,
                Paved01 = w.SurfaceWeights0To3.X + w.SurfaceWeights0To3.Y + w.SurfaceWeights4To6.Z,
                Grass01 = w.SurfaceWeights0To3.Z,
                Gravel01 = w.SurfaceWeights0To3.W,
                Sand01 = w.SurfaceWeights4To6.X + w.SurfaceWeights4To6.Y
            };
        }
    }

    /// <summary>Contacts of a solved manifold, with the speeds they had before the solve.</summary>
    private void NoteBodyContacts(ReadOnlySpan<ChassisContact> contacts, float scale, Vector3 velocity, Vector3 spin, Quaternion inverse)
    {
        foreach (ref readonly ChassisContact contact in contacts)
        {
            if (!(contact.NormalImpulse > 0)) continue;
            Vector3 initial = velocity + Vector3.Cross(spin, contact.Offset);
            float closing = -Vector3.Dot(initial, contact.Normal);
            NoteBodyContact(new BodyContactSample
            {
                Zone = contact.Zone,
                Kind = contact.Ground ? BodyContactKind.Ground : BodyContactKind.Obstacle,
                PointMeters = _position + contact.Offset,
                LocalPointMeters = BodyPoint(Vector3.Transform(contact.Offset, inverse)),
                NormalImpulseNs = contact.NormalImpulse * scale,
                FrictionImpulseNs = contact.TangentImpulse.Length() * scale,
                ClosingMps = MathF.Max(0f, closing),
                SlideMps = (initial + closing * contact.Normal).Length()
            });
        }
    }

    /// <summary>Impulse received from outside the solver. The other body's speed is unknown: the closing speed is the one this impulse stops.</summary>
    private void NoteExternalContact(Vector3 worldPoint, Vector3 impulse)
    {
        float size = impulse.Length();
        if (!(size > 0f) || !float.IsFinite(size)) return;
        Vector3 local = BodyPoint(Vector3.Transform(worldPoint - _position, Quaternion.Inverse(_orientation)));
        NoteBodyContact(new BodyContactSample
        {
            Zone = DamageZoneRules.FromCenter(local),
            Kind = BodyContactKind.External,
            PointMeters = worldPoint,
            LocalPointMeters = local,
            NormalImpulseNs = size,
            ClosingMps = size * InverseContactMass(worldPoint, impulse / size)
        });
    }

    private Vector3 BodyPoint(Vector3 fromCenterOfMass) => fromCenterOfMass + _specs.CenterOfMassFromAxleMidpointMeters + _chassis.CenterOffset;

    /// <summary>One entry per zone and kind: the impulses add up, the rest is averaged by impulse. A ninth pair is dropped.</summary>
    private void NoteBodyContact(in BodyContactSample added)
    {
        for (int i = 0; i < _bodyContactCount; i++)
        {
            ref BodyContactSample known = ref _bodyContacts[i];
            if (known.Zone != added.Zone || known.Kind != added.Kind) continue;
            float share = added.NormalImpulseNs / (known.NormalImpulseNs + added.NormalImpulseNs);
            known.PointMeters = Vector3.Lerp(known.PointMeters, added.PointMeters, share);
            known.LocalPointMeters = Vector3.Lerp(known.LocalPointMeters, added.LocalPointMeters, share);
            known.SlideMps += (added.SlideMps - known.SlideMps) * share;
            known.ClosingMps = MathF.Max(known.ClosingMps, added.ClosingMps);
            known.NormalImpulseNs += added.NormalImpulseNs;
            known.FrictionImpulseNs += added.FrictionImpulseNs;
            return;
        }
        if (_bodyContactCount < BodyContactSamples.MaximumCount) _bodyContacts[_bodyContactCount++] = added;
    }
}
