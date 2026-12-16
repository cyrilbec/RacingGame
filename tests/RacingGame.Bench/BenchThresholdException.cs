namespace RacingGame.Bench;

/// <summary>Seuil du banc non tenu : propre à la machine, jamais un échec (AVERT sur la sortie du test).</summary>
internal sealed class BenchThresholdException(string message) : Exception(message);
