using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>Collection des tests qui mesurent des allocations : jamais en parallèle avec un autre test.</summary>
[CollectionDefinition("Allocations", DisableParallelization = true)]
public sealed class AllocationsCollection;

/// <summary>Collection des tests de déterminisme : exécutés l'un après l'autre, jamais en parallèle avec un autre test.</summary>
[CollectionDefinition("Determinisme", DisableParallelization = true)]
public sealed class DeterminismeCollection;

/// <summary>Collection des tests qui chronomètrent un pas sur l'horloge murale (vérification des tours) : jamais en parallèle avec un autre test.</summary>
[CollectionDefinition("Horloge", DisableParallelization = true)]
public sealed class HorlogeCollection;
