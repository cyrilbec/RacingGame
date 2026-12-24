using System.Runtime.InteropServices;

namespace EngineSound.Sim;

/// <summary>
/// Manette compatible XInput : gâchette droite gaz, gauche frein, RB et LB rapports, X embrayage, Y départ, A démarrage, B détonation.
/// </summary>
public sealed partial class Gamepad
{
    private const ushort Start = 0x1000, Bang = 0x2000, Clutch = 0x4000, Launch = 0x8000, Left = 0x100, Right = 0x200;

    [StructLayout(LayoutKind.Sequential)]
    private struct State
    {
        public uint Packet;
        public ushort Buttons;
        public byte LeftTrigger, RightTrigger;
        public short LeftX, LeftY, RightX, RightY;
    }

    [LibraryImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
    private static partial uint GetState(uint user, out State state);

    private ushort _previous;
    private int _wait;

    public bool Connected { get; private set; }

    public void Poll(DriverInput input, SimulatorAudio sim)
    {
        // Interroger une manette absente est lent : une fois par seconde suffit.
        if (!Connected && --_wait > 0) return;
        _wait = 30;
        bool was = Connected;
        Connected = GetState(0, out State s) == 0;
        if (!Connected)
        {
            if (was) Release(input);
            return;
        }
        input.PadThrottle = Trigger(s.RightTrigger);
        input.PadBrake = Trigger(s.LeftTrigger);
        input.PadClutch = (s.Buttons & Clutch) != 0;
        input.PadLaunch = (s.Buttons & Launch) != 0;
        int pressed = s.Buttons & ~_previous;
        _previous = s.Buttons;
        if ((pressed & Start) != 0) sim.ToggleEngine();
        if ((pressed & Bang) != 0) sim.Pop();
        if ((pressed & Right) != 0) sim.Shift(1);
        if ((pressed & Left) != 0) sim.Shift(-1);
    }

    public void Release(DriverInput input)
    {
        input.PadThrottle = input.PadBrake = 0;
        input.PadClutch = input.PadLaunch = false;
    }

    private static double Trigger(byte value) => value < 20 ? 0 : (value - 20) / 235.0;
}
