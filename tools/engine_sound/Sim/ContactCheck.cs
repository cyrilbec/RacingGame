using System.Diagnostics;
using RacingGame.Audio;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace EngineSound.Sim;

/// <summary>Contrôle sans périphérique audio des sons de contact : un WAV par essai, dehors, dans l'habitacle et au bord de la piste, et ses mesures.</summary>
public static class ContactCheck
{
    private static readonly string[] Places = ["dehors", "dedans", "bord"];

    public static void Run(Project project, string folder, string id)
    {
        GameVehicle vehicle = GameVehicle.Load(project, id, new PipeRealism(), new EngineIrregularitySpecs());
        object gate = new();
        Parallel.For(0, Places.Length * ContactBench.Names.Count, k =>
        {
            int trial = k / Places.Length, place = k % Places.Length;
            ContactSample[] steps = ContactBench.Run(vehicle, trial, .5, out AudioSurroundings[] walls, out _);
            float[] sound = Render(vehicle, steps, walls, trial, place, out double load);
            // Sans mise à l'échelle ni limiteur : la pression à un mètre, pour comparer à des niveaux réels.
            float[] raw = Render(vehicle, steps, walls, trial, place, out _, 1e6);
            double Db(double pa) => 20 * Math.Log10(pa * 1e6 / 2e-5 + 1e-9);
            string name = $"{trial + 1:00}_{Places[place]}";
            Wav.Write(Path.Combine(folder, name + ".wav"), sound);
            double push = steps.Max(s => { double n = 0; for (int i = 0; i < s.BodyCount; i++) n += s.Bodies[i].NormalImpulseNs; return n; });
            if (Environment.GetEnvironmentVariable("CONTACTS_TRACE") is not null && place == 0)
                File.WriteAllLines(Path.Combine(folder, name + ".csv"), steps.Select((s, i) => FormattableString.Invariant(
                    $"{i},{s.SpeedMps:0.00},{s.Wheels[0].LoadNewtons:0},{s.Wheels[0].SlideMps:0.00},{s.Wheels[0].TreadMps:0.0},{s.Wheels[0].Sliding01:0.00},{s.Wheels[2].LoadNewtons:0},{s.Wheels[2].SlideMps:0.00},{s.Wheels[2].Sliding01:0.00},{s.Wheels[2].LateralForceNewtons:0},{s.BodyCount},{s.Bodies[0].NormalImpulseNs:0.0},{s.Bodies[0].ClosingMps:0.00},{s.Bodies[0].SlideMps:0.00}")));
            lock (gate)
                Console.WriteLine($"{name} {ContactBench.Names[trial],-32} crête {sound.Max(Math.Abs):0.000} ; efficace {Math.Sqrt(sound.Average(v => (double)v * v)):0.0000} ; " +
                    $"{Db(Math.Sqrt(raw.Average(v => (double)v * v))):0} dB, crête {Db(raw.Max(Math.Abs)):0} dB ; glisse max {steps.Max(s => Math.Max(s.Wheels[0].SlideMps, s.Wheels[2].SlideMps)):0.0} m/s ; choc max {push:0} N·s ; charge processeur {100 * load:0.0} %");
        });
    }

    /// <summary>Joue un relevé dans la voix du jeu ; <paramref name="load"/> : temps de calcul rapporté à la durée du son.</summary>
    public static float[] Render(GameVehicle vehicle, ContactSample[] steps, AudioSurroundings[] walls, int trial, int place, out double load, double fullScalePa = 0)
    {
        const int Block = 480;
        ContactQueue queue = new(GameCar.Hz);
        ContactVoice voice = new(ContactAcoustics.From(vehicle.Specs, vehicle.Tuned.Car.OpenCockpit, vehicle.Tuned.Car.TireRoll), fullScalePa > 0 ? vehicle.Contacts with { FullScalePa = fullScalePa } : vehicle.Contacts, AudioOut.Rate, ContactVoice.ShareFor(vehicle.Profile(vehicle.Tuned.Car)));
        voice.Attach(queue);
        voice.SetMaterials(ContactBench.Materials(trial));
        // De trois quarts arrière, à gauche, comme à l'ouverture du simulateur.
        Listening listening = new() { Inside = place == 1, Trackside = place == 2, Headphones = Environment.GetEnvironmentVariable("CONTACTS_SPEAKERS") is null };
        listening.Approach(steps[0].SpeedMps);
        float[] sound = new float[steps.Length * (AudioOut.Rate / GameCar.Hz) * 2];
        long[] spent = new long[(sound.Length + 2 * Block - 1) / (2 * Block)];
        int fed = 0;
        for (int at = 0; at < sound.Length; at += 2 * Block)
        {
            for (int k = 0; k < Block * GameCar.Hz / AudioOut.Rate && fed < steps.Length; k++) queue.TryWrite(in steps[fed++]);
            listening.Advance(steps[Math.Clamp(fed - 1, 0, steps.Length - 1)].SpeedMps * Block / AudioOut.Rate);
            listening.Place(voice, walls[Math.Clamp(fed - 1, 0, walls.Length - 1)]);
            long from = Stopwatch.GetTimestamp();
            voice.BeginBlock(Block);
            for (int i = at; i < Math.Min(sound.Length, at + 2 * Block); i += 2) voice.NextSample(out sound[i], out sound[i + 1]);
            spent[at / (2 * Block)] = Stopwatch.GetTimestamp() - from;
        }
        // Médiane des blocs : une machine occupée par autre chose ne la fausse pas.
        Array.Sort(spent);
        load = Stopwatch.GetElapsedTime(0, spent[spent.Length / 2]).TotalSeconds * AudioOut.Rate / Block;
        return sound;
    }
}
