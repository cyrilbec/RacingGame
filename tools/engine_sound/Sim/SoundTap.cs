namespace EngineSound.Sim;

/// <summary>
/// Dernières millisecondes du son joué, pour la forme d'onde et le spectre : tampon circulaire mono écrit par le thread audio,
/// recopié par l'interface. Les deux copies sont courtes et sous verrou, sans allocation.
/// </summary>
public sealed class SoundTap
{
    public const int Length = 16384;
    private readonly float[] _ring = new float[Length];
    private readonly object _gate = new();
    private int _at;

    /// <summary>Ajoute un tampon stéréo entrelacé.</summary>
    public void Write(float[] stereo)
    {
        lock (_gate)
            for (int i = 0; i + 1 < stereo.Length; i += 2)
            {
                _ring[_at] = .5f * (stereo[i] + stereo[i + 1]);
                _at = (_at + 1) % Length;
            }
    }

    /// <summary>Recopie les derniers échantillons, le plus récent à la fin.</summary>
    public void Read(float[] into)
    {
        int count = Math.Min(into.Length, Length);
        lock (_gate)
        {
            int from = (_at - count + Length) % Length, first = Math.Min(count, Length - from);
            Array.Copy(_ring, from, into, 0, first);
            Array.Copy(_ring, 0, into, first, count - first);
        }
    }
}
