using System.Diagnostics;
using System.Runtime.InteropServices;

namespace RacingGame.Controls.DirectInput;

internal sealed unsafe partial class DirectInputDevices
{
    // Windows SDK dinput.h, DirectInput 8 interfaces and structures.
    private const uint ActuatorFlag = 0x00000001;
    private const uint ActuatorObjectType = 0x01000000;
    private const uint ForceFeedbackCapability = 0x00000100;
    private const uint ConstantForceEffectType = 1;
    private const uint ExclusiveForeground = 0x05;
    private const uint CartesianObjectOffsets = 0x12;
    private const uint UpdateDuration = 0x00000001;
    private const uint UpdateTypeSpecificParameters = 0x00000100;
    private const uint StartEffect = 0x20000000;
    private const uint NoTrigger = uint.MaxValue;
    private const uint StopAllEffects = 2;
    private const int NominalForce = 10_000;
    private const int EffectRestarted = 4;
    private const nint AutoCenterProperty = 9; // DIPROP_AUTOCENTER is an integer resource, not a GUID pointer.
    private const uint LeaseMicroseconds = 50_000;
    private const int CreateEffectSlot = 18;
    private const int EnumEffectsSlot = 19;
    private const int DeviceForceCommandSlot = 22;
    private const int SetEffectParametersSlot = 6;
    private const int StopEffectSlot = 8;
    private const int UnloadEffectSlot = 11;
    private static readonly long LeaseRenewInterval = Stopwatch.Frequency / 50;
    private static readonly Guid ConstantForce = new("13541c20-8e33-11d0-9ad0-00a0c9a06e35");

    internal sealed partial class Device
    {
        private nint _effect;
        private bool _exclusive;
        private bool _effectMayBePlaying;
        private uint? _previousAutoCenter;
        private long _renewAfter;

        public bool HasForceFeedback
        {
            get
            {
                DeviceCapabilities capabilities = new() { Size = (uint)sizeof(DeviceCapabilities) };
                var getCapabilities = (delegate* unmanaged[Stdcall]<nint, DeviceCapabilities*, int>)VTable(_device)[3];
                Check(getCapabilities(_device, &capabilities), "GetCapabilities");
                return (capabilities.Flags & ForceFeedbackCapability) != 0;
            }
        }

        public bool CanSendConstantForce => _actuators.Count > 0 && HasForceFeedback && SupportsConstantForce();

        public int OpenConstantForce(nint window, int? preferredActuator)
        {
            if (!HasForceFeedback || _actuators.Count == 0)
                throw new NotSupportedException($"'{Name}' exposes no DirectInput force-feedback actuator.");
            if (!SupportsConstantForce())
                throw new NotSupportedException($"'{Name}' does not expose GUID_ConstantForce.");

            int actuator = preferredActuator ?? (_actuators.Count == 1 ? _actuators.Single()
                : throw new NotSupportedException($"'{Name}' has no unambiguous force-feedback actuator."));
            if (!_actuators.Contains(actuator))
                throw new NotSupportedException($"'{Name}' does not expose actuator {actuator}.");
            Unacquire();
            SetCooperativeLevel(_device, window, ExclusiveForeground);
            _exclusive = true;
            DisableAutoCenter();
            Check(Call(_device, AcquireSlot), "Acquire force-feedback wheel");
            _acquired = true;

            Guid type = ConstantForce;
            uint axisOffset = (uint)(_axes[actuator] * sizeof(int));
            int direction = 0; // A single Cartesian axis has no separate direction vector.
            int magnitude = 0;
            EffectParameters parameters = new()
            {
                Size = (uint)sizeof(EffectParameters),
                Flags = CartesianObjectOffsets,
                DurationMicroseconds = LeaseMicroseconds,
                Gain = NominalForce,
                TriggerButton = NoTrigger,
                AxisCount = 1,
                Axes = &axisOffset,
                Direction = &direction,
                TypeParametersSize = sizeof(int),
                TypeParameters = &magnitude
            };
            nint effect = 0;
            var create = (delegate* unmanaged[Stdcall]<nint, Guid*, EffectParameters*, nint*, nint, int>)VTable(_device)[CreateEffectSlot];
            Check(create(_device, &type, &parameters, &effect, 0), "CreateEffect(GUID_ConstantForce)");
            if (effect == 0) throw new InvalidOperationException("DirectInput returned no constant-force effect.");
            _effect = effect;

            // Establish that the driver accepts the finite duration while the magnitude is zero.
            CheckEffectUpdate(UpdateMagnitude(0, UpdateDuration), "Set finite constant-force duration");
            return actuator;
        }

        public float SendConstantForce(float normalized)
        {
            int magnitude = (int)(Math.Clamp(normalized, -1f, 1f) * NominalForce);
            long now = Stopwatch.GetTimestamp();
            bool renew = !_effectMayBePlaying || now >= _renewAfter;
            _effectMayBePlaying = true;
            // Update live where supported and restart periodically to renew the finite effect.
            CheckEffectUpdate(UpdateMagnitude(magnitude, renew ? StartEffect : 0), "Update constant force");
            if (renew) _renewAfter = now + LeaseRenewInterval;
            return (float)magnitude / NominalForce;
        }

        public bool StopConstantForce()
        {
            if (!_effectMayBePlaying) return true;
            _effectMayBePlaying = false;
            _ = UpdateMagnitude(0, 0);
            if (Call(_effect, StopEffectSlot) >= 0) return true;

            var sendCommand = (delegate* unmanaged[Stdcall]<nint, uint, int>)VTable(_device)[DeviceForceCommandSlot];
            int stopped = sendCommand(_device, StopAllEffects);
            int unloaded = Call(_effect, UnloadEffectSlot);
            return stopped >= 0 || unloaded >= 0;
        }

        public void UseInputOnly()
        {
            if (!_exclusive) return;
            ReleaseFeedback();
            SetCooperativeLevel(_device, 0, NonExclusiveBackground);
        }

        private bool SupportsConstantForce()
        {
            bool supported = false;
            EnumerateCallback callback = (address, _) =>
            {
                // The GUID follows a DWORD size in DIEFFECTINFOW.
                supported = *(Guid*)(address + sizeof(uint)) == ConstantForce;
                return supported ? 0 : 1;
            };
            var enumerate = (delegate* unmanaged[Stdcall]<nint, nint, nint, uint, int>)VTable(_device)[EnumEffectsSlot];
            int result = enumerate(_device, Marshal.GetFunctionPointerForDelegate(callback), 0, ConstantForceEffectType);
            GC.KeepAlive(callback);
            Check(result, "EnumEffects");
            return supported;
        }

        private int UpdateMagnitude(int magnitude, uint flags)
        {
            EffectParameters parameters = new()
            {
                Size = (uint)sizeof(EffectParameters),
                DurationMicroseconds = LeaseMicroseconds,
                TypeParametersSize = sizeof(int),
                TypeParameters = &magnitude
            };
            var set = (delegate* unmanaged[Stdcall]<nint, EffectParameters*, uint, int>)VTable(_effect)[SetEffectParametersSlot];
            return set(_effect, &parameters, UpdateTypeSpecificParameters | flags);
        }

        private static void CheckEffectUpdate(int result, string operation)
        {
            // Other positive statuses include skipped downloads and parameter truncation.
            if (result is not (0 or EffectRestarted))
                throw new ExternalException($"{operation} failed (0x{result:X8}).", result);
        }

        private void ReleaseFeedback()
        {
            if (_effect != 0)
            {
                StopConstantForce();
                Call(_effect, UnloadEffectSlot);
                Call(_effect, ReleaseSlot);
                _effect = 0;
            }
            Unacquire();
            if (_previousAutoCenter is { } previous)
                SetAutoCenter(previous);
            _previousAutoCenter = null;
            _exclusive = false;
        }

        private void Unacquire()
        {
            Call(_device, UnacquireSlot);
            _acquired = false;
        }

        private void DisableAutoCenter()
        {
            PropertyDword property = NewAutoCenterProperty(0);
            var getProperty = (delegate* unmanaged[Stdcall]<nint, nint, PropertyDword*, int>)VTable(_device)[5];
            if (getProperty(_device, AutoCenterProperty, &property) == 0 && property.Value != 0)
            {
                int result = SetAutoCenter(0);
                if (result == 0) _previousAutoCenter = property.Value;
                else throw new ExternalException($"Could not disable driver auto-centering (0x{result:X8}).", result);
            }
        }

        private int SetAutoCenter(uint value)
        {
            PropertyDword property = NewAutoCenterProperty(value);
            var setProperty = (delegate* unmanaged[Stdcall]<nint, nint, PropertyDword*, int>)VTable(_device)[6];
            return setProperty(_device, AutoCenterProperty, &property);
        }

        private static PropertyDword NewAutoCenterProperty(uint value) => new()
        {
            Size = (uint)sizeof(PropertyDword), HeaderSize = 4 * sizeof(uint), Value = value
        };
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DeviceCapabilities
    {
        public uint Size;
        public uint Flags;
        public uint DeviceType;
        public uint Axes;
        public uint Buttons;
        public uint PointOfViews;
        public uint FeedbackSamplePeriod;
        public uint FeedbackMinTimeResolution;
        public uint FirmwareRevision;
        public uint HardwareRevision;
        public uint DriverVersion;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct EffectParameters
    {
        public uint Size;
        public uint Flags;
        public uint DurationMicroseconds;
        public uint SamplePeriod;
        public uint Gain;
        public uint TriggerButton;
        public uint TriggerRepeatInterval;
        public uint AxisCount;
        public uint* Axes;
        public int* Direction;
        public nint Envelope;
        public uint TypeParametersSize;
        public int* TypeParameters;
        public uint StartDelay;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyDword
    {
        public uint Size;
        public uint HeaderSize;
        public uint Object;
        public uint How;
        public uint Value;
    }
}
