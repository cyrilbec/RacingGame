namespace RacingGame.Audio;

/// <summary>
/// Frottement sec qui fait chanter une pièce élastique : un bloc tenu par un ressort est entraîné par la surface qui glisse, colle,
/// se tend, puis repart. Le frottement baisse quand la vitesse monte, ce qui entretient l'oscillation ; elle meurt seule quand la
/// pression ou la pente ne suffisent plus. Même principe que l'embrayage de <see cref="PipeEngine"/>. Sans allocation.
/// </summary>
/// <param name="scale">Vitesses caractéristiques du frottement, rapportées à celles de la gomme : bien moins pour une plaquette.</param>
internal struct StickSlip(int rate, double scale = 1)
{
    private const double Fall = .12, Pull = .8;
    private readonly double _dt = 1.0 / rate, _hold = .15 * scale, _from = 1.5 * scale, _rest = scale;
    private double _x, _v;

    public void Clear() => _x = _v = 0;

    /// <summary>
    /// Avance d'un échantillon et rend la vitesse du bloc, rapportée à celle du glissement (de -1 à 1 environ). <paramref name="press"/> :
    /// pression rapportée à la charge normale ; <paramref name="damping"/> : amortissement réduit de la pièce.
    /// </summary>
    public double Step(double hz, double slideMps, double press, double damping)
    {
        double w = 2 * Math.PI * hz, over = slideMps - _v, size = Math.Abs(over);
        double level = Math.Max(.2, 1 - Fall * Math.Log(1 + size / _from)), grip = over / (size + _hold), force = w * Pull * press;
        // La partie raide (la surface qui retient le bloc) est prise en implicite : stable même quand il colle.
        double stiff = force * level * _hold / ((size + _hold) * (size + _hold));
        _v = (_v + _dt * (force * level * grip - w * w * _x + stiff * _v)) / (1 + _dt * (2 * damping * w + stiff));
        _x += _dt * _v;
        return _v / (Math.Abs(slideMps) + _rest);
    }
}
