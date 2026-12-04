using Godot;
using RacingGame.Host;
using NQuaternion = System.Numerics.Quaternion;
using NVector3 = System.Numerics.Vector3;
using NVector4 = System.Numerics.Vector4;

namespace RacingGame.Client.Godot.Gameplay;

/// <summary>
/// Schematic drawing of the suspension fed by the pose the solver publishes (plan 08, contract "dessin du Hub de suspension"):
/// rear view of the front axle, top view and side view, without text. Nothing is computed here beyond the projection of the
/// published points: the linkage, the steering and the compression come from the snapshot. Hidden by default; while hidden no
/// state is read and nothing is drawn. No allocation per frame (fixed buffers).
/// </summary>
internal partial class SuspensionHubView : Control
{
    private const float PanelWidth = 216f, PanelHeight = 170f, Gap = 6f;
    /// <summary>Fixed amplification of the roll and pitch of the body, so that a fraction of a degree is visible.</summary>
    private const float AttitudeGain = 2f;
    private const int SpringTurns = 7;

    private static readonly Color Background = new(0.035f, 0.045f, 0.05f, 0.82f);
    private static readonly Color Ok = new(0.36f, 0.80f, 0.50f), Warn = new(0.95f, 0.68f, 0.30f), Crit = new(0.92f, 0.34f, 0.30f);
    private static readonly Color Body = new(0.17f, 0.23f, 0.27f), Cabin = new(0.13f, 0.19f, 0.23f), Outline = new(0.34f, 0.41f, 0.47f);
    private static readonly Color Tire = new(0.04f, 0.05f, 0.06f), Steel = new(0.66f, 0.74f, 0.80f), Ground = new(0.54f, 0.60f, 0.65f);
    private static readonly Color Joint = new(0.88f, 0.91f, 0.92f), Rim = new(0.76f, 0.82f, 0.85f);

    private enum View { Rear, Top, Side }

    private RacingGame.Host.SuspensionHubView _hub;
    private NQuaternion _attitude = NQuaternion.Identity;
    private bool _hasData;
    private readonly float[] _spin = new float[4];

    private View _view;
    private float _originX, _originY, _scale;

    private readonly Vector2[] _quad = new Vector2[4], _quadLine = new Vector2[5];
    private readonly Vector2[] _zigzag = new Vector2[2 * SpringTurns + 2];
    private readonly Vector2[] _ground = new Vector2[4];
    private readonly Vector2[] _bodyPolygon = new Vector2[4], _cabinPolygon = new Vector2[4], _sidePolygon = new Vector2[9], _sideFill = new Vector2[8];
    private readonly Vector2[] _bodyLine = new Vector2[5];

    public SuspensionHubView()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(3f * PanelWidth + 2f * Gap, PanelHeight);
        Visible = false;
    }

    /// <summary>Shows or hides the drawing; hidden, <see cref="Present"/> does nothing.</summary>
    internal void SetShown(bool shown)
    {
        if (Visible == shown) return;
        Visible = shown;
        if (shown) QueueRedraw();
    }

    internal void Present(in FrameView view, double delta)
    {
        if (!Visible) return;
        _hub = view.Dynamics.Hub;
        _hasData = true;
        _attitude = AmplifiedAttitude(in view.Dynamics.Hub.OrientationIso);
        float spinDt = RacingGame.Client.Godot.Vehicle.VehicleView.SpinSeconds(in view.Replay, (float)Math.Clamp(delta, 0.0, 0.1));
        if (view.Dynamics.HasWheelSpeeds != 0)
            for (int wheel = 0; wheel < 4; wheel++)
                _spin[wheel] = (_spin[wheel] + view.Wheels[wheel].AngularSpeedRadPerSec * spinDt) % MathF.Tau;
        QueueRedraw();
    }

    /// <summary>Roll and pitch of the body without its heading, the angle multiplied by <see cref="AttitudeGain"/>.</summary>
    private static NQuaternion AmplifiedAttitude(in NQuaternion orientation)
    {
        NVector3 forward = NVector3.Transform(NVector3.UnitX, orientation);
        float heading = MathF.Atan2(forward.Y, forward.X);
        NQuaternion level = NQuaternion.CreateFromAxisAngle(NVector3.UnitZ, -heading) * orientation;
        if (level.W < 0f) level = new NQuaternion(-level.X, -level.Y, -level.Z, -level.W);
        float sinHalf = MathF.Sqrt(level.X * level.X + level.Y * level.Y + level.Z * level.Z);
        if (sinHalf < 1e-6f) return NQuaternion.Identity;
        float angle = 2f * MathF.Atan2(sinHalf, level.W);
        return NQuaternion.CreateFromAxisAngle(new NVector3(level.X, level.Y, level.Z) / sinHalf, angle * AttitudeGain);
    }

    private static Color LoadColor(float compression01) => compression01 > 0.9f ? Crit : compression01 > 0.5f ? Warn : Ok;

    private Vector2 P(NVector3 chassisPoint)
    {
        NVector3 a = NVector3.Transform(chassisPoint, _attitude);
        return _view switch
        {
            View.Rear => new Vector2(_originX - a.Y * _scale, _originY - a.Z * _scale),
            View.Top => new Vector2(_originX - a.Y * _scale, _originY - a.X * _scale),
            _ => new Vector2(_originX + a.X * _scale, _originY - a.Z * _scale)
        };
    }

    public override void _Draw()
    {
        if (!_hasData) return;
        for (int panel = 0; panel < 3; panel++)
        {
            float left = panel * (PanelWidth + Gap);
            DrawRect(new Rect2(left, 0f, PanelWidth, PanelHeight), Background);
            _originX = left + PanelWidth * 0.5f;
            switch (panel)
            {
                case 0: _view = View.Rear; _originY = 108f; _scale = 96f; DrawRear(); break;
                case 1: _view = View.Top; _originY = PanelHeight * 0.5f; _scale = 33f; DrawTop(); break;
                default: _view = View.Side; _originY = 98f; _scale = 43f; DrawSide(); break;
            }
        }
    }

    // ---- dimensions of the body, from the wheels and the spring tops of the snapshot ---------------------------------

    private void BodyExtent(out float frontX, out float rearX, out float halfWidth, out float bottom, out float top)
    {
        frontX = MathF.Max(_hub.Wheels[0].WheelCenter.X, _hub.Wheels[1].WheelCenter.X);
        rearX = MathF.Min(_hub.Wheels[2].WheelCenter.X, _hub.Wheels[3].WheelCenter.X);
        float wheelbase = frontX - rearX;
        frontX += 0.30f * wheelbase * 0.5f;
        rearX -= 0.30f * wheelbase * 0.5f;
        halfWidth = MathF.Max(MathF.Abs(_hub.Wheels[0].WheelCenter.Y), MathF.Abs(_hub.Wheels[2].WheelCenter.Y)) - 0.05f;
        float springTop = 0.25f * (_hub.Wheels[0].SpringInner.Z + _hub.Wheels[1].SpringInner.Z + _hub.Wheels[2].SpringInner.Z + _hub.Wheels[3].SpringInner.Z);
        bottom = springTop - 0.9f * _hub.WheelRadiusMeters;
        top = springTop + 0.2f * _hub.WheelRadiusMeters;
    }

    // ---- tyre, spring, joints ----------------------------------------------------------------------------------------

    /// <summary>Tyre as a rectangle in the plane (axle, up) or (axle, forward): corners centre +- axis * half width +- other * radius.</summary>
    private void DrawTire(NVector3 center, NVector3 axis, NVector3 other, Color outline, float width)
    {
        NVector3 u = axis * _hub.TireHalfWidthMeters, v = other * _hub.WheelRadiusMeters;
        _quad[0] = P(center - u - v);
        _quad[1] = P(center + u - v);
        _quad[2] = P(center + u + v);
        _quad[3] = P(center - u + v);
        DrawColoredPolygon(_quad, Tire);
        for (int i = 0; i < 4; i++) _quadLine[i] = _quad[i];
        _quadLine[4] = _quad[0];
        DrawPolyline(_quadLine, outline, width, true);
    }

    private void DrawSpring(Vector2 from, Vector2 to, Color color)
    {
        Vector2 delta = to - from;
        float length = delta.Length();
        Vector2 normal = length > 1e-3f ? new Vector2(-delta.Y, delta.X) / length : Vector2.Zero;
        _zigzag[0] = from;
        for (int i = 0; i < SpringTurns; i++)
        {
            float a = (i + 0.25f) / SpringTurns, b = (i + 0.75f) / SpringTurns, side = (i & 1) == 0 ? -6f : 6f;
            _zigzag[1 + 2 * i] = from + delta * a + normal * side;
            _zigzag[2 + 2 * i] = from + delta * b - normal * side;
        }
        _zigzag[^1] = to;
        DrawPolyline(_zigzag, color, 3f, true);
    }

    private void DrawJoint(NVector3 point)
    {
        Vector2 p = P(point);
        DrawCircle(p, 3f, Tire);
        DrawArc(p, 3f, 0f, MathF.Tau, 10, Joint, 1.2f);
    }

    private void DrawLink(NVector3 from, NVector3 to, Color color, float width) => DrawLine(P(from), P(to), color, width, true);

    private void DrawArm(NVector3 inner0, NVector3 inner1, NVector3 outer, Color color, float width)
    {
        DrawLink(inner0, outer, color, width);
        DrawLink(inner1, outer, color, width);
    }

    private void DrawBody(float frontX, float rearX, float halfWidth, float bottom, float top, float cabinTop)
    {
        if (_view == View.Top)
        {
            _bodyPolygon[0] = P(new NVector3(frontX, halfWidth, 0f));
            _bodyPolygon[1] = P(new NVector3(frontX, -halfWidth, 0f));
            _bodyPolygon[2] = P(new NVector3(rearX, -halfWidth, 0f));
            _bodyPolygon[3] = P(new NVector3(rearX, halfWidth, 0f));
            float cabinFront = frontX - 0.42f * (frontX - rearX), cabinRear = rearX + 0.22f * (frontX - rearX), cabinHalf = halfWidth * 0.78f;
            _cabinPolygon[0] = P(new NVector3(cabinFront, cabinHalf, 0f));
            _cabinPolygon[1] = P(new NVector3(cabinFront, -cabinHalf, 0f));
            _cabinPolygon[2] = P(new NVector3(cabinRear, -cabinHalf, 0f));
            _cabinPolygon[3] = P(new NVector3(cabinRear, cabinHalf, 0f));
        }
        else
        {
            const float x = 0f;
            _bodyPolygon[0] = P(new NVector3(x, halfWidth, bottom));
            _bodyPolygon[1] = P(new NVector3(x, -halfWidth, bottom));
            _bodyPolygon[2] = P(new NVector3(x, -halfWidth, top));
            _bodyPolygon[3] = P(new NVector3(x, halfWidth, top));
            _cabinPolygon[0] = P(new NVector3(x, halfWidth * 0.72f, top));
            _cabinPolygon[1] = P(new NVector3(x, -halfWidth * 0.72f, top));
            _cabinPolygon[2] = P(new NVector3(x, -halfWidth * 0.48f, cabinTop));
            _cabinPolygon[3] = P(new NVector3(x, halfWidth * 0.48f, cabinTop));
        }
        DrawColoredPolygon(_bodyPolygon, Body);
        for (int i = 0; i < 4; i++) _bodyLine[i] = _bodyPolygon[i];
        _bodyLine[4] = _bodyPolygon[0];
        DrawPolyline(_bodyLine, Outline, 1.5f, true);
        DrawColoredPolygon(_cabinPolygon, Cabin);
        for (int i = 0; i < 4; i++) _bodyLine[i] = _cabinPolygon[i];
        _bodyLine[4] = _cabinPolygon[0];
        DrawPolyline(_bodyLine, Outline, 1f, true);
    }

    // ---- rear view of the front axle ---------------------------------------------------------------------------------

    private void DrawRear()
    {
        ref readonly SuspensionHubWheelView left = ref _hub.Wheels[0];
        ref readonly SuspensionHubWheelView right = ref _hub.Wheels[1];
        BodyExtent(out float frontX, out float rearX, out float halfWidth, out float bottom, out float top);
        // Ground through the two contacts: it rises under a wheel that rides a bump.
        _ground[0] = new Vector2(_originX - PanelWidth * 0.5f, P(left.Contact).Y);
        _ground[1] = P(left.Contact);
        _ground[2] = P(right.Contact);
        _ground[3] = new Vector2(_originX + PanelWidth * 0.5f, _ground[2].Y);
        DrawPolyline(_ground, Ground, 2f, true);

        DrawBody(frontX, rearX, halfWidth, bottom, top, top + 0.75f * _hub.WheelRadiusMeters);
        for (int i = 0; i < 2; i++)
        {
            ref readonly SuspensionHubWheelView wheel = ref _hub.Wheels[i];
            NVector3 axis = NVector3.Normalize(wheel.WheelAxis);
            NVector3 up = NVector3.UnitZ - axis * axis.Z;
            up = up.LengthSquared() > 1e-6f ? NVector3.Normalize(up) : NVector3.UnitZ;
            Color load = LoadColor(wheel.Compression01);
            DrawTire(wheel.WheelCenter, axis, up, Outline, 1.5f);
            if (wheel.Guided != 0)
            {
                DrawLink(wheel.LowerOuter, wheel.UpperOuter, Steel, 4f);
                NVector3 upperInner = (wheel.UpperInner0 + wheel.UpperInner1) * 0.5f, lowerInner = (wheel.LowerInner0 + wheel.LowerInner1) * 0.5f;
                DrawLink(upperInner, wheel.UpperOuter, Steel, 2.5f);
                DrawLink(lowerInner, wheel.LowerOuter, Steel, 2.5f);
                DrawSpring(P(wheel.SpringInner), P(wheel.SpringOuter), load);
                DrawJoint(upperInner);
                DrawJoint(lowerInner);
                DrawJoint(wheel.UpperOuter);
                DrawJoint(wheel.LowerOuter);
            }
            else
            {
                DrawSpring(P(wheel.SpringInner), P(wheel.SpringOuter), load);
                DrawDashedLine(P(wheel.WheelCenter - NVector3.UnitZ * _hub.WheelRadiusMeters), P(wheel.WheelCenter + NVector3.UnitZ * _hub.WheelRadiusMeters), Steel, 1f, 4f);
            }
            DrawCircle(P(wheel.WheelCenter), 2.5f, Steel);
        }
        // Roll centre, under the body on the centreline.
        if (!float.IsNaN(left.RollCenterHeightMeters))
        {
            Vector2 mark = P(new NVector3(0f, 0f, left.RollCenterHeightMeters));
            DrawArc(mark, 5f, 0f, MathF.Tau, 14, Ok, 1.5f);
            DrawLine(mark + new Vector2(-9f, 0f), mark + new Vector2(9f, 0f), Ok, 1f);
            DrawLine(mark + new Vector2(0f, -9f), mark + new Vector2(0f, 9f), Ok, 1f);
        }
    }

    // ---- top view ----------------------------------------------------------------------------------------------------

    private void DrawTop()
    {
        BodyExtent(out float frontX, out float rearX, out float halfWidth, out float bottom, out float top);
        DrawBody(frontX, rearX, halfWidth, bottom, top, top);
        // Rack, tie rods and lower wishbones.
        ref readonly SuspensionHubWheelView frontLeft = ref _hub.Wheels[0];
        ref readonly SuspensionHubWheelView frontRight = ref _hub.Wheels[1];
        if (frontLeft.Guided != 0 && frontRight.Guided != 0)
        {
            DrawLink(frontLeft.TieRodInner, frontRight.TieRodInner, new Color(0.10f, 0.14f, 0.17f), 9f);
            DrawLink(frontLeft.TieRodInner, frontRight.TieRodInner, Steel, 4f);
        }
        for (int i = 0; i < 4; i++)
        {
            ref readonly SuspensionHubWheelView wheel = ref _hub.Wheels[i];
            if (wheel.Guided == 0) continue;
            DrawLink(wheel.TieRodInner, wheel.TieRodOuter, Steel, 2.5f);
            DrawJoint(wheel.TieRodInner);
            DrawJoint(wheel.TieRodOuter);
            DrawArm(wheel.LowerInner0, wheel.LowerInner1, wheel.LowerOuter, new Color(0.42f, 0.50f, 0.55f), 2f);
        }
        for (int i = 0; i < 4; i++)
        {
            ref readonly SuspensionHubWheelView wheel = ref _hub.Wheels[i];
            NVector3 axis = NVector3.Normalize(new NVector3(wheel.WheelAxis.X, wheel.WheelAxis.Y, 0f));
            float side = axis.Y >= 0f ? 1f : -1f;
            NVector3 forward = new(side * axis.Y, -side * axis.X, 0f);
            DrawTire(wheel.WheelCenter, axis, forward, LoadColor(wheel.Compression01), 2.5f);
        }
        // Arrow towards the front.
        Vector2 tip = new(_originX, 8f);
        DrawColoredPolygon(ArrowPoints(tip), Ground);
    }

    private readonly Vector2[] _arrow = new Vector2[3];

    private Vector2[] ArrowPoints(Vector2 tip)
    {
        _arrow[0] = tip;
        _arrow[1] = tip + new Vector2(-6f, 12f);
        _arrow[2] = tip + new Vector2(6f, 12f);
        return _arrow;
    }

    // ---- side view ---------------------------------------------------------------------------------------------------

    private void DrawSide()
    {
        BodyExtent(out float frontX, out float rearX, out float halfWidth, out float bottom, out float top);
        float length = frontX - rearX, cabinTop = top + 0.85f * _hub.WheelRadiusMeters;
        // Ground through the contacts of the left wheels.
        ref readonly SuspensionHubWheelView front = ref _hub.Wheels[0];
        ref readonly SuspensionHubWheelView rear = ref _hub.Wheels[2];
        _ground[0] = new Vector2(_originX - PanelWidth * 0.5f, P(rear.Contact).Y);
        _ground[1] = P(rear.Contact);
        _ground[2] = P(front.Contact);
        _ground[3] = new Vector2(_originX + PanelWidth * 0.5f, _ground[2].Y);
        DrawPolyline(_ground, Ground, 2f, true);

        // Silhouette: nose, bonnet, windscreen, roof, tail.
        _sidePolygon[0] = P(new NVector3(rearX, 0f, bottom));
        _sidePolygon[1] = P(new NVector3(rearX, 0f, top));
        _sidePolygon[2] = P(new NVector3(rearX + 0.20f * length, 0f, top + 0.08f * _hub.WheelRadiusMeters));
        _sidePolygon[3] = P(new NVector3(rearX + 0.36f * length, 0f, cabinTop));
        _sidePolygon[4] = P(new NVector3(rearX + 0.64f * length, 0f, cabinTop));
        _sidePolygon[5] = P(new NVector3(rearX + 0.78f * length, 0f, top + 0.06f * _hub.WheelRadiusMeters));
        _sidePolygon[6] = P(new NVector3(frontX, 0f, top - 0.1f * _hub.WheelRadiusMeters));
        _sidePolygon[7] = P(new NVector3(frontX, 0f, bottom));
        _sidePolygon[8] = _sidePolygon[0];
        for (int i = 0; i < 8; i++) _sideFill[i] = _sidePolygon[i];
        DrawColoredPolygon(_sideFill, Body);
        DrawPolyline(_sidePolygon, Outline, 1.5f, true);

        for (int slot = 0; slot < 2; slot++)
        {
            int index = slot * 2;
            ref readonly SuspensionHubWheelView wheel = ref _hub.Wheels[index];
            Vector2 center = P(wheel.WheelCenter);
            float radius = _hub.WheelRadiusMeters * _scale;
            // Tyre as a ring, so that the spring stays visible.
            DrawArc(center, radius - 3f, 0f, MathF.Tau, 28, Tire, 7f, true);
            DrawArc(center, radius - 7f, 0f, MathF.Tau, 28, Rim, 1.5f, true);
            for (int spoke = 0; spoke < 5; spoke++)
            {
                float angle = _spin[index] + spoke * MathF.Tau / 5f;
                DrawLine(center, center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (radius - 9f), new Color(0.29f, 0.35f, 0.40f), 1.5f, true);
            }
            DrawSpring(P(wheel.SpringInner), P(wheel.SpringOuter), LoadColor(wheel.Compression01));
            DrawCircle(center, 4f, Steel);
            DrawCircle(P(wheel.SpringInner), 3f, Joint);
            if (wheel.Guided == 0) continue;
            DrawArm(wheel.LowerInner0, wheel.LowerInner1, wheel.LowerOuter, new Color(0.42f, 0.50f, 0.55f), 1.5f);
            DrawArm(wheel.UpperInner0, wheel.UpperInner1, wheel.UpperOuter, new Color(0.42f, 0.50f, 0.55f), 1.5f);
            if (slot != 0) continue;
            // Pivot axis through the two ball joints, down to the ground: its foot and the caster trail follow the pitch.
            Vector2 lower = P(wheel.LowerOuter), upper = P(wheel.UpperOuter), contact = P(wheel.Contact);
            Vector2 direction = upper - lower;
            if (MathF.Abs(direction.Y) > 1e-3f)
            {
                float t = (contact.Y - lower.Y) / direction.Y;
                Vector2 foot = lower + direction * t;
                DrawDashedLine(upper + direction * -0.4f, foot, Warn, 1.5f, 5f);
                DrawArc(foot, 4f, 0f, MathF.Tau, 12, Warn, 1.5f);
                DrawCircle(contact, 3.5f, Joint);
                DrawLine(new Vector2(contact.X, contact.Y + 9f), new Vector2(foot.X, contact.Y + 9f), Warn, 1.5f, true);
            }
        }
    }
}
