using Xunit;

namespace RacingGame.Bench;

/// <summary>Allocations lues par thread : aucun autre test ne tourne en même temps (le banc entier est déjà non parallèle).</summary>
[CollectionDefinition("Allocations", DisableParallelization = true)]
public sealed class AllocationsCollection;

/// <summary>Mesures d'horloge : machine au repos, un test à la fois.</summary>
[CollectionDefinition("Horloge", DisableParallelization = true)]
public sealed class HorlogeCollection;
