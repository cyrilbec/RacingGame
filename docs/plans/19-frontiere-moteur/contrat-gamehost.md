# Contrat — GameHost

Lu par les prompts 01 (complète la section « Inventaire »), 10, 11, 12. Fichiers : `src/RacingGame.Host/GameHost*.cs`, `HostOptions.cs`.

## Décisions figées

- Un `GameHost` par session de conduite (une voiture, une spéciale). Le changement de voiture ou de spéciale passe par `Dispose` puis un nouvel hôte.
- Threads : `GameHost` démarre et possède les threads existants (`RealtimePhysicsLoop`, FFB). `Tick` et `SendAction` sont appelés sur le thread du moteur (principal Godot) uniquement. Aucun verrou ajouté (règle « Threads » de `docs/ARCHITECTURE.md`).
- `Tick` : 0 octet alloué (vérifié par `GC.GetAllocatedBytesForCurrentThread` sur 1 000 appels après 10 appels de chauffe).
- Fréquences par défaut inchangées (physique 1 000 Hz, FFB 360 Hz).
- Ordre de composition identique à `RacingGameRoot._Ready` : l'empreinte du solveur et les rejeux ne changent pas.
- Dégâts (plan 14) : `Create` lit le mode dans `VehicleUserSettings.DamageMode` et le passe à `SessionCompositionRequest.Damage` ; un rejeu impose le mode de son en-tête, comme `SessionComposer` le fait déjà. Pas de champ `HostOptions` dédié.

## Signatures

```csharp
namespace RacingGame.Host;
public sealed record HostOptions
{
    public required IContentStore Content { get; init; }
    public required string UserDataDirectory { get; init; }        // chemin absolu (Godot : GlobalizePath("user://"))
    public required EngineCoordinates Coordinates { get; init; }
    public required string VehicleId { get; init; }
    public required string StageId { get; init; }
    public nint WindowHandle { get; init; }                         // 0 = pas de périphérique exclusif
    public Func<IAudioBackend>? AudioBackendFactory { get; init; }  // null → NullAudioBackend
    public Func<nint, IReadOnlyList<IControlBackend>>? ControlBackendsFactory { get; init; } // reçoit WindowHandle
    public IDriverCommandSource? DriverOverride { get; init; }      // IA, script ; null → périphériques
    public string? ReplayPath { get; init; }
    public float? FuelLoadKg { get; init; }
    public float? DriverMassKg { get; init; }
    // Compléments relevés par le prompt 01 : ajouter ici, pas ailleurs.
}
public enum HostAction : int { ResetAttempt = 0, NextCameraView = 1, /* prompt 01 complète, valeurs explicites */ }
public sealed class GameHost : IDisposable
{
    public static GameHost Create(HostOptions options);  // charge catalogue, VehicleSpecs, StageSetup ; ne démarre rien
    public void Start();                                 // compose (SessionComposer), lance boucle, FFB, audio
    public void Tick(double realDeltaSeconds, ref FrameView view);
    public HostBuffers Buffers { get; }
    public void SendAction(HostAction action);
    public void Dispose();                               // ordre d'arrêt actuel de RacingGameRoot._ExitTree
    // Accès en lecture pour l'interface (menus, HUD) : prompt 01 liste ce qui est nécessaire.
}
```

## Inventaire (rempli par le prompt 01)

Pour chaque responsabilité de `RacingGameRoot`, `ControlsHost`, `PhysicsRunner` et `Client/Assembly/`, donner : membre (fichier ~ligne), destination (`Host`, `Frontend`, reste `Client`), raison en une ligne. Puis la liste exacte des compléments à `HostOptions`, `HostAction` et des accesseurs de `GameHost`, avec types.

_À compléter._
