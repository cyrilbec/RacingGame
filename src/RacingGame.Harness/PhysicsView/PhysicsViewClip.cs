using System.Text.Json;

namespace RacingGame.Harness.PhysicsView;

/// <summary>Un canal : <paramref name="Width"/> nombres par image, à la suite, arrondis à <paramref name="Digits"/> décimales à l'écriture.</summary>
public sealed record PhysicsViewChannel(int Width, int Digits, List<float> Values);

/// <summary>Tour lancé enregistré : circuit, temps au tour, instant de la ligne de départ dans l'enregistrement. <c>Careful</c> : pilote prudent, celui à la limite n'ayant pas fini.</summary>
public readonly record struct PhysicsViewLapInfo(string Stage, double Seconds, float StartSeconds, bool Careful = false);

/// <summary>Enregistrement d'une manœuvre : canaux par image et points fixes de la suspension. Unités SI, repère ISO 8855 (X avant, Y gauche, Z haut).</summary>
public sealed class PhysicsViewClip(string vehicle, PhysicsViewManeuver maneuver)
{
    /// <summary>Version du format, lue par la page : à changer avec tout canal renommé ou retiré.</summary>
    public const int Version = 1;
    public const int Hz = 100;

    private readonly Dictionary<string, PhysicsViewChannel> _channels = new(StringComparer.Ordinal);

    public string Vehicle => vehicle;
    public PhysicsViewManeuver Maneuver => maneuver;
    /// <summary>Commentaires ; ceux d'un tour de circuit s'écrivent après coup, d'après ce qui s'est passé.</summary>
    public IReadOnlyList<PhysicsViewStep> Steps { get; internal set; } = maneuver.Steps;
    /// <summary>Tour de circuit : circuit, temps au tour et instant du passage sur la ligne de départ. Nul pour une manœuvre.</summary>
    public PhysicsViewLapInfo? Lap { get; internal set; }
    public int Frames { get; internal set; }
    public float KerbStart { get; internal set; } = float.NaN;
    public IReadOnlyDictionary<string, PhysicsViewChannel> Channels => _channels;

    internal void Add(string name, int digits, params ReadOnlySpan<float> values)
    {
        if (!_channels.TryGetValue(name, out PhysicsViewChannel? channel))
            _channels[name] = channel = new PhysicsViewChannel(values.Length, digits, new List<float>(values.Length * 1200));
        if (channel.Width != values.Length) throw new InvalidOperationException($"Canal « {name} » : {values.Length} valeurs au lieu de {channel.Width}.");
        channel.Values.AddRange(values);
    }

    /// <summary>Valeur <paramref name="index"/> du canal à l'image <paramref name="frame"/>.</summary>
    public float Value(string name, int frame, int index = 0)
    {
        PhysicsViewChannel channel = _channels[name];
        return channel.Values[frame * channel.Width + index];
    }

    /// <summary>Récrit les valeurs d'un canal à l'image <paramref name="frame"/>.</summary>
    internal void Set(string name, int frame, params ReadOnlySpan<float> values)
    {
        PhysicsViewChannel channel = _channels[name];
        for (int i = 0; i < values.Length; i++) channel.Values[frame * channel.Width + i] = values[i];
    }

    public void Write(Stream output)
    {
        using Utf8JsonWriter json = new(output, new JsonWriterOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        json.WriteStartObject();
        json.WriteNumber("version", Version);
        json.WriteString("vehicle", vehicle);
        json.WriteString("maneuver", maneuver.Id);
        json.WriteNumber("hz", Hz);
        json.WriteNumber("frames", Frames);
        json.WriteStartArray("steps");
        foreach (PhysicsViewStep step in Steps)
        {
            json.WriteStartObject();
            json.WriteNumber("t", step.Seconds);
            json.WriteString("title", step.Title);
            json.WriteString("text", step.Text);
            if (step.Mark is { } mark) json.WriteString("mark", mark);
            json.WriteEndObject();
        }
        json.WriteEndArray();
        if (float.IsFinite(KerbStart)) WriteKerb(json);
        if (Lap is { } lap)
        {
            json.WriteStartObject("lap");
            json.WriteString("stage", lap.Stage);
            json.WriteNumber("seconds", Math.Round(lap.Seconds, 3));
            json.WriteNumber("start", Math.Round((decimal)lap.StartSeconds, 3));
            json.WriteBoolean("careful", lap.Careful);
            json.WriteEndObject();
        }
        json.WriteStartObject("channels");
        foreach ((string name, PhysicsViewChannel channel) in _channels)
        {
            json.WriteStartObject(name);
            json.WriteNumber("n", channel.Width);
            json.WriteStartArray("v");
            // Une valeur non finie (grandeur absente) devient null : la page l'affiche comme indisponible, jamais comme zéro.
            foreach (float value in channel.Values)
                if (float.IsFinite(value)) json.WriteNumberValue(Math.Round((decimal)value, channel.Digits));
                else json.WriteNullValue();
            json.WriteEndArray();
            json.WriteEndObject();
        }
        json.WriteEndObject();
        json.WriteEndObject();
    }

    private void WriteKerb(Utf8JsonWriter json)
    {
        const float step = .05f;
        json.WriteStartObject("kerb");
        json.WriteNumber("start", KerbStart);
        json.WriteNumber("step", step);
        json.WriteNumber("inner", PhysicsViewTrack.KerbInnerEdge);
        json.WriteNumber("outer", PhysicsViewTrack.KerbOuterEdge);
        json.WriteStartArray("heights");
        for (float along = 0f; along <= PhysicsViewTrack.KerbLength; along += step)
            json.WriteNumberValue(Math.Round((decimal)PhysicsViewTrack.Height(along, PhysicsViewTrack.KerbInnerEdge), 4));
        json.WriteEndArray();
        json.WriteEndObject();
    }
}
