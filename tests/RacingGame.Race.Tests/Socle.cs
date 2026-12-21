using System.Reflection;
using RacingGame.Tests.Support;
using Xunit;

[assembly: TestCaseOrderer(typeof(SeededOrder))]
[assembly: TestCollectionOrderer(typeof(SeededOrder))]
[assembly: AssemblyFixture(typeof(InvariantCultureFixture))]

namespace RacingGame.Race.Tests;

/// <summary>Collection des tests qui mesurent des allocations : jamais en parallèle avec un autre test.</summary>
[CollectionDefinition("Allocations", DisableParallelization = true)]
public sealed class AllocationsCollection;
