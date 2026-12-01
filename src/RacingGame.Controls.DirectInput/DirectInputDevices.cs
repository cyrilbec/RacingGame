using System.Runtime.InteropServices;

namespace RacingGame.Controls.DirectInput;

/// <summary>Owns native DirectInput 8 interfaces on the calling thread.</summary>
internal sealed unsafe partial class DirectInputDevices : IDisposable
{
    private const uint GameControllerClass = 4;
    private const uint AttachedOnly = 1;
    private const uint AbsoluteAxis = 0x02;
    private const uint Button = 0x0c;
    private const uint AbsoluteAxisMode = 1;
    private const uint NonExclusiveBackground = 0x0a;
    private const int ReleaseSlot = 2;
    private const int AcquireSlot = 7;
    private const int UnacquireSlot = 8;
    private const int PollSlot = 25;
    private const nint RangeProperty = 4; // DIPROP_RANGE
    private const uint PropertyByOffset = 1;
    private static readonly Guid DirectInput8W = new("bf798031-483a-4da2-aa99-5d64ed369700");
    private nint _instance;

    public DirectInputDevices()
    {
        Guid interfaceId = DirectInput8W;
        Check(DirectInput8Create(GetModuleHandle(null), 0x0800, in interfaceId, out _instance, 0), "DirectInput8Create");
    }

    public List<DeviceInfo> Enumerate()
    {
        List<DeviceInfo> devices = [];
        EnumerateCallback callback = (address, _) =>
        {
            DeviceInstance* info = (DeviceInstance*)address;
            devices.Add(new(info->Instance, info->Product, new string(info->InstanceName), new string(info->ProductName)));
            return 1;
        };
        var enumerate = (delegate* unmanaged[Stdcall]<nint, uint, nint, nint, uint, int>)VTable(_instance)[4];
        int result = enumerate(_instance, GameControllerClass, Marshal.GetFunctionPointerForDelegate(callback), 0, AttachedOnly);
        GC.KeepAlive(callback);
        Check(result, "EnumDevices");
        return devices;
    }

    public Device Open(DeviceInfo info)
    {
        nint device = 0;
        Guid id = info.Id;
        var create = (delegate* unmanaged[Stdcall]<nint, Guid*, nint*, nint, int>)VTable(_instance)[3];
        Check(create(_instance, &id, &device, 0), "CreateDevice");
        try
        {
            return new Device(device, info.Name);
        }
        catch
        {
            Call(device, ReleaseSlot);
            throw;
        }
    }

    public void Dispose()
    {
        if (_instance == 0) return;
        Call(_instance, ReleaseSlot);
        _instance = 0;
    }

    internal sealed partial class Device : IDisposable
    {
        private readonly Dictionary<int, int> _axes = [];
        private readonly Dictionary<int, int> _buttons = [];
        private readonly HashSet<int> _actuators = [];
        private readonly Dictionary<(bool Axis, int Code), string> _names = [];
        private readonly int[] _state;
        private nint _device;
        private bool _acquired;
        public string Name { get; }
        public IEnumerable<int> Axes => _axes.Keys;
        public Dictionary<int, int>.KeyCollection Buttons => _buttons.Keys;
        public IEnumerable<int> Actuators => _actuators;

        internal Device(nint device, string name)
        {
            Name = name;
            var functions = VTable(device);
            var enumerate = (delegate* unmanaged[Stdcall]<nint, nint, nint, uint, int>)functions[4];
            List<uint> objects = [];
            EnumerateCallback callback = (address, _) =>
            {
                ObjectInstance* info = (ObjectInstance*)address;
                uint type = info->Type & 0x00ffffff;
                int index = (int)(type >> 8);
                bool isAxis = (type & AbsoluteAxis) != 0;
                var offsets = isAxis ? _axes : _buttons;
                if (offsets.TryAdd(index, objects.Count))
                {
                    objects.Add(type);
                    _names.Add((isAxis, index), new string(info->Name));
                }
                if (isAxis && ((info->Flags & ActuatorFlag) != 0 || (info->Type & ActuatorObjectType) != 0))
                    _actuators.Add(index);
                return 1;
            };
            int result = enumerate(device, Marshal.GetFunctionPointerForDelegate(callback), 0, AbsoluteAxis | Button);
            GC.KeepAlive(callback);
            Check(result, "EnumObjects");
            if (objects.Count == 0)
                throw new InvalidOperationException($"'{name}' exposes no absolute axes or buttons.");

            // DirectInput writes DWORD axes and one-byte buttons into the offsets we supply.
            _state = new int[objects.Count];
            ObjectFormat* formats = stackalloc ObjectFormat[objects.Count];
            for (int i = 0; i < objects.Count; i++)
                formats[i] = new ObjectFormat { Offset = (uint)(i * sizeof(int)), Type = objects[i] };
            DataFormat format = new()
            {
                Size = (uint)sizeof(DataFormat),
                ObjectSize = (uint)sizeof(ObjectFormat),
                Flags = AbsoluteAxisMode,
                DataSize = (uint)(_state.Length * sizeof(int)),
                ObjectCount = (uint)objects.Count,
                Objects = formats
            };
            var setFormat = (delegate* unmanaged[Stdcall]<nint, DataFormat*, int>)functions[11];
            Check(setFormat(device, &format), "SetDataFormat");

            SetCooperativeLevel(device, 0, NonExclusiveBackground);
            _device = device;
        }

        public bool ReadState()
        {
            // A lost acquisition is reported to the owner before a new effect can be started.
            if (!_acquired)
            {
                if (Call(_device, AcquireSlot) < 0) return false;
                _acquired = true;
            }
            if (Call(_device, PollSlot) < 0) return false;
            var getState = (delegate* unmanaged[Stdcall]<nint, uint, int*, int>)VTable(_device)[9];
            fixed (int* state = _state)
                return getState(_device, (uint)(_state.Length * sizeof(int)), state) >= 0;
        }

        public bool HasAxis(int index) => _axes.ContainsKey(index);
        public bool HasButton(int index) => _buttons.ContainsKey(index);
        public int ReadAxis(int index) => _state[_axes[index]];
        public bool IsPressed(int index) => _buttons.TryGetValue(index, out int offset) && (_state[offset] & 0x80) != 0;
        public string GetObjectName(bool axis, int index) => _names[(axis, index)];

        public (int Minimum, int Maximum) GetAxisRange(int index)
        {
            PropertyRange property = new()
            {
                Size = (uint)sizeof(PropertyRange),
                HeaderSize = 4 * sizeof(uint),
                Object = (uint)(_axes[index] * sizeof(int)),
                How = PropertyByOffset
            };
            var getProperty = (delegate* unmanaged[Stdcall]<nint, nint, PropertyRange*, int>)VTable(_device)[5];
            return getProperty(_device, RangeProperty, &property) >= 0 && property.Minimum < property.Maximum
                && property.Minimum != int.MinValue && property.Maximum != int.MaxValue
                ? (property.Minimum, property.Maximum) : (0, 65535);
        }

        public void Dispose()
        {
            if (_device == 0) return;
            ReleaseFeedback();
            Call(_device, ReleaseSlot);
            _device = 0;
        }

        private static void SetCooperativeLevel(nint device, nint window, uint flags)
        {
            var setLevel = (delegate* unmanaged[Stdcall]<nint, nint, uint, int>)VTable(device)[13];
            Check(setLevel(device, window, flags), "SetCooperativeLevel");
        }
    }

    internal readonly record struct DeviceInfo(Guid Id, Guid ProductId, string Name, string Product);

    private static nint* VTable(nint instance) => *(nint**)instance;
    private static int Call(nint instance, int slot) => ((delegate* unmanaged[Stdcall]<nint, int>)VTable(instance)[slot])(instance);

    private static void Check(int result, string operation)
    {
        if (result < 0) throw new ExternalException($"{operation} failed (0x{result:X8}).", result);
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int EnumerateCallback(nint info, nint context);

    [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint GetModuleHandle(string? module);

    [DllImport("dinput8.dll", ExactSpelling = true)]
    private static extern int DirectInput8Create(nint module, uint version, in Guid interfaceId, out nint instance, nint outer);

    // Only the leading fields read by the callbacks are declared here.
    [StructLayout(LayoutKind.Sequential)]
    private struct DeviceInstance
    {
        public uint Size;
        public Guid Instance;
        public Guid Product;
        public uint Type;
        public fixed char InstanceName[260];
        public fixed char ProductName[260];
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ObjectInstance
    {
        public uint Size;
        public Guid ObjectType;
        public uint Offset;
        public uint Type;
        public fixed char Name[260];
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ObjectFormat
    {
        public nint Guid;
        public uint Offset;
        public uint Type;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DataFormat
    {
        public uint Size;
        public uint ObjectSize;
        public uint Flags;
        public uint DataSize;
        public uint ObjectCount;
        public ObjectFormat* Objects;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyRange
    {
        public uint Size;
        public uint HeaderSize;
        public uint Object;
        public uint How;
        public int Minimum;
        public int Maximum;
    }
}
