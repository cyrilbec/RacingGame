# Contrat — conception

Lu par les prompts 01 à 10 (chacun sa section). Un prompt peut ajouter, pas renommer.

## A. Tests (prompts 01, 03, 04, 05)

Collection xUnit `Allocations` (non parallèle) déjà définie dans chaque projet de test ; modèle de mesure : `GC.GetAllocatedBytesForCurrentThread()` avant et après, comme `tests/RacingGame.Controls.Tests/ControlsCockpitTests.cs`.

| Projet | Classe | Méthode | Rôle |
|---|---|---|---|
| `tests/RacingGame.Controls.Tests/` | `AllocationsPilotageTests` | `Resolution_identique_a_la_reference` | ancienne `BindingResolver.Resolve` copiée dans le test (référence) comparée à la version courante : `Axis` égal au bit (`BitConverter.SingleToInt32Bits`), `Primary` et `Secondary` : `Binding`, `Device`, `IsDown`, `IsAvailable` égaux, sur au moins 6 jeux d'échantillons (axe seul, bouton seul, appareil absent, appareil non disponible, deux appareils proches, valeurs limites 0,5 et 0,5001) |
| idem | idem | `Resolution_sans_allocation_existante` | écrit au prompt 01 sur l'API existante `BindingResolver.Resolve(profile, samples)` : 0 octet après chauffe attendu ; rouge (octets > 0 dans `rouge.md`), puis `Skip` ; le prompt 03 le bascule sur la surcharge `reuse` (renommé `Resolution_sans_allocation`) et le réactive |
| idem | idem | `Mappeur_sans_allocation` | `DrivingCommandMapper.Map` : 0 octet sur 2 000 appels après chauffe, profil A (volant, pédalier, palettes, boîte séquentielle) et profil B (boîte en H, grille tenue) ; entrées qui varient, chaque séquence d'entrées jouée deux fois en chauffe |
| `tests/RacingGame.Host.Tests/` | `AllocationsHoteTests` | `Image_sans_allocation_en_regime_etabli` | hôte réel Sebring (modèle `HostRun` de `tests/RacingGame.Host.Tests/Faune/OiseauxHoteScenarios.cs`) avec `SimulatedControls = true`, sans `DriverOverride`, `SetFocused(true)`, accélérateur du fixture `pedals` à mi-course ; chauffe 130 images ; puis 1 800 images à 60 i/s virtuelles : somme des octets de `UpdateControls(1/60)` + `Tick(1/60, ref view)` == 0 |

Prompt 03 : `Resolution_sans_allocation` (même classe, issu de `Resolution_sans_allocation_existante`) : surcharge `Resolve(profile, samples, reuse)` à 0 octet après chauffe, et mêmes valeurs que la référence quand les échantillons changent d'une image à l'autre (aucune valeur de l'image précédente ne survit).

## B. Résolution et mappeur (prompts 03, 04)

- Résultats identiques au bit à l'existant ; l'API publique existante ne change pas. Ajouts autorisés :
  - `public ResolvedControls()` (vide) ; `BindingResolver.Resolve(ControlProfile profile, IReadOnlyList<DeviceSample> samples, ResolvedControls reuse)` remplit `reuse` et le renvoie ; après chauffe, 0 octet ; les actions du profil précédent absentes du nouveau sont retirées.
  - `ResolvedDigital` reste un enregistrement immuable ; ses instances sont conservées par emplacement de liaison et ne sont recréées que si `Binding` ou `Device` changent (4 variantes `IsDown` x `IsAvailable` créées à la demande).
- Interdits dans le chemin par image : LINQ, `foreach` sur une interface (`IReadOnlyList`, `IEnumerable`), fermetures, `ToArray`, `new` de collection, `with`, interpolation de chaîne. Index de boucle sur `List`/tableau, collections de travail en champs, `Clear()`.
- Valeurs nommées à garder : la dernière ligne d'une action gagne (`FastAxisMap` y renvoie en commentaire) ; seuil numérique `raw > 0.5f`.
- `CommandGates` : les surcharges existantes (`HeldGateActions`, `HeldGears`, `ConnectedGearDevices`, `GatePedals`) restent pour les autres appelants ; ajouter des variantes qui écrivent dans des tampons fournis par `DrivingCommandMapper`.

## C. Enregistreur (prompt 05)

- `PrefilledSeconds = 300`, `PrefillBudgetBytes = 64 * 1024 * 1024`.
- `PrefilledBlocks = clamp(ceil(PrefilledSeconds x FrequencyHz / ReplayRecorder.BlockLength), 16, PrefillBudgetBytes / (ReplayRecorder.BlockLength x Unsafe.SizeOf<DriverInputs>()))`, calculé dans `GameHost.Recording.cs` (`PrefillRecorder`) à partir de `composed.Session.Rate.FrequencyHz`.
- `ReplayRecorder.ReserveCap` (aujourd'hui constante 16) devient un paramètre fixé par le préremplissage (au moins la valeur de `PrefilledBlocks`) pour que `Return` garde les blocs rendus après écriture ; `GetCommand` et le format des fichiers ne changent pas.

## D. Textes UTF-8 (prompt 07)

Nouveau fichier `src/clients/RacingGame.Client.Godot/Gameplay/Utf8TextCache.cs` :

```csharp
internal struct Utf8TextCache
{
    private Utf8Text32 _last;
    private string? _text;
    /// <summary>Même instance de chaîne tant que les octets (jusqu'au premier 0) ne changent pas.</summary>
    public string Read(in Utf8Text32 value)
    {
        ReadOnlySpan<byte> now = value;
        if (_text is not null && ((ReadOnlySpan<byte>)_last).SequenceEqual(now)) return _text;
        _last = value;
        return _text = value.Text();
    }
}
```

Un cache par emplacement (`Utf8TextCache[]` dimensionné par `DashElements.MaxElements` dans `DashboardScreen`) ou par champ (`MinimalHud`, `ReplayController`). Un libellé réaffecté à un `Label` seulement si la référence de chaîne change (`!ReferenceEquals`).

## E. Godot : caches (prompt 06)

- `WaterFilm` : deux `ViewportTexture` lues une fois à la création (`_viewports[i].GetTexture()`), propriété `Texture` et `SetShaderParameter(UniformPrev, …)` utilisent le champ.
- `SkidMarkRenderer.Upload` : tableaux de travail par bloc à capacité maximale (`QuadsPerChunk x 4` sommets, `QuadsPerChunk x 6` indices), indices excédentaires dégénérés (tous égaux au sommet 0, aire nulle), `ArrayMesh` du bloc réutilisé (`ClearSurfaces` puis `AddSurfaceFromArrays`) ; `QuadCount` et les listes de sommets restent la source de vérité. Si l'API Godot impose une copie résiduelle, la nommer dans « Acquis » avec son coût mesuré.

## F. Godot : herbe et sondes (prompts 02, 08)

- `GrassBlades` (ajouts publics, pour GDScript) : `void ForgetCells()` (rend tous les pavés vivants à la réserve et remet `_lastAt` à `null` : le `_Process` suivant se comporte comme après un saut de caméra) ; `int PendingCells` (pavés encore manquants après le dernier `Build`) ; `double TakeWorstProcessMs()` (pire durée de `_Process` depuis le dernier appel, remise à 0).
- `perf_ablation.gd` : option `--grass-jump` (drapeau `-GrassJump` de `perf-ablation.ps1`) : 60 images de chauffe, `ForgetCells()`, puis jusqu'à `PendingCells == 0` (600 images au plus) ; ligne `HERBE saut : pire _Process X.XX ms, K images pour compléter, P pavés remplis`. Ligne ajoutée à `measure_main_thread` : `FIL   images > 16,7 ms : N sur M` (colonne « image » en µs > 16 667).
- Constantes d'herbe (client seul) : `BudgetMs = 1.0` inchangé ; `JumpBudgetMs = 4.0` ; réserve de pavés préchauffée à 1,5 fois le nombre de pavés vivants du premier remplissage complet (créés au plus un par image, seulement quand aucun pavé ne manque) ; listes de pavés recyclées (`Stack<List<Slot>>`) au lieu d'une `List<Slot>` neuve par `Fill`.
- Seuils de preuve de l'herbe : pire `_Process` après saut ≤ 6 ms ; herbe complète en ≤ 90 images.

## G. Sortie de mesure

`artifacts/perf-allocations/` : `rouge.md` (prompt 01), `base.md` (prompt 02), `final.md` (prompt 09). Contenu d'un relevé : commande, nombre de collectes par génération, pauses GC (total ms), `ALLOC` par site du jeu (≥ 1 Ko/s) avec fil, `RAFALE pics` (total et avec pause GC), `FIL images > 16,7 ms`, `HERBE saut`.
