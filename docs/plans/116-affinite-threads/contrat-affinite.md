# Contrat — utilitaire d'affinité de thread

Lu par les prompts 01 à 05. Un prompt peut ajouter un membre, pas en renommer.

## Symbole de compilation

`src/Directory.Build.props`, nouveau `PropertyGroup` :

```xml
<PropertyGroup Condition="'$(Configuration)' != 'ExportRelease' And '$(RgShippingBuild)' != 'true'">
  <DefineConstants>$(DefineConstants);RG_THREAD_CHECKS</DefineConstants>
</PropertyGroup>
```

`tools/native/publish-host.ps1` passe `-p:RgShippingBuild=true` à son `dotnet publish` (propriété globale, transmise aux projets référencés).

## Type

Fichier `src/RacingGame.Session/Threading/ThreadAffinity.cs`, espace `RacingGame.Session.Threading`.

```csharp
[Flags] public enum ThreadRole { None = 0, Main = 1, Simulation = 2, OpponentWorker = 4, ForceFeedback = 8,
    DirectInput = 16, DirectInputDiscovery = 32, Background = 64, Dsp = 128,
    SimulationOrWorker = Simulation | OpponentWorker }

public sealed class ThreadAffinityException(string message) : InvalidOperationException(message);

public static class ThreadAffinity
{
    public static bool ChecksEnabled { get; }            // true si RG_THREAD_CHECKS (#if), sinon false
    public static ThreadRole Current { get; }            // rôle du thread appelant ([ThreadStatic]) ; None sans symbole
    [Conditional("RG_THREAD_CHECKS")] public static void Enter(ThreadRole role);
    [Conditional("RG_THREAD_CHECKS")] public static void Exit();
    [Conditional("RG_THREAD_CHECKS")] public static void Assert(ThreadRole allowed, [CallerMemberName] string member = "");
    [Conditional("RG_THREAD_CHECKS")] public static void Record(ThreadRole allowed, [CallerMemberName] string member = "");
    [Conditional("RG_THREAD_CHECKS")] public static void ThrowRecorded();
}
```

## Règles

- `Enter(role)` : `role` doit avoir un seul bit (sinon `ArgumentException`). Si `Current` vaut `None` ou `role`, `Current = role` ; sinon `ThreadAffinityException("<thread> : rôle <Current> déjà déclaré, <role> refusé")`.
- `Exit()` : `Current = None`.
- `Assert(allowed, member)` : passe si `Current == None` ou `(Current & allowed) != 0` ; sinon `ThreadAffinityException($"{member} : attendu {allowed}, appelé depuis {Current}")`.
- `Record(allowed, member)` : même test ; en cas d'échec, sans lever ni allouer, garde le premier couple (membre, rôle) dans des champs statiques écrits par `Interlocked.CompareExchange` (chaînes `member` = littéraux, pas d'allocation). Pour les rappels natifs (DSP).
- `ThrowRecorded()` : si une violation est gardée, l'efface et lève `ThreadAffinityException` avec son message.
- Aucune allocation dans `Assert`, `Record`, `Enter`, `Exit` hors chemin d'échec ; aucun verrou.
- Sans `RG_THREAD_CHECKS`, les appels disparaissent à la compilation des appelants ; `ChecksEnabled` vaut `false`.
- Si `DeterminismAnalyzer` (`RG2009`) refuse un membre utilisé, ajouter la ligne `RacingGame.Session;RacingGame.Session.Threading.ThreadAffinity;diagnostic d'affinité, sans effet sur la simulation` à `src/determinisme-adaptateurs.txt`.
