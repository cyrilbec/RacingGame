# Contrat — fantôme du meilleur tour

Lu par les prompts 07 et 08. Le fantôme est une présentation de l'hôte : il ne touche ni la simulation, ni la session, ni le serveur.

## Activation (prompt 07)

- Option `session.ghost` (`OptionCatalog.Session.cs`, bascule, défaut vrai, libellé « Fantôme du meilleur tour », visible si `session.opponents` = 0 et `session.raceLaps` = 0, `InRequest = true`) → `SessionRequest.Ghost` → `HostOptions.Ghost`.
- Actif seulement en contre-la-montre : aucun adversaire, 0 tour de course, option vraie, pas de rejeu.

## Trace (prompt 07)

- `GhostSample` (struct) : `float T` (s, depuis le départ du chrono), `Vector3 Position`, `Quaternion Orientation`, `Vector4 WheelSteerRad`, `Vector4 SuspensionMeters`, `Vector4 WheelSpeedsRadPerSec`.
- `GhostLap` (Host/Features, `IHostFeature`, `IResettableFeature`) : deux tampons préalloués de 54 000 échantillons (15 min à 60 Hz), « en cours » et « meilleur ».
- **Enregistrement**, à chaque `Tick` qui voit un nouveau `PublishedStep` du même essai : si `Stage.IsRunning` et T = `Stage.ElapsedSeconds` ≥ T du dernier échantillon + 1/60 s (ou tampon vide), ajouter un échantillon tiré de `OpponentState.From(in latest.Vehicle)`. Tampon plein : l'essai n'est pas retenu.
- **Fin d'un tour** : au premier `Tick` où `Stage.IsFinished` devient vrai, si `Stage.BestSeconds` == `Stage.ElapsedSeconds` (nouveau meilleur), échanger les tampons, retenir `BestSeconds` et lancer l'écriture du fichier (hors du thread de simulation, une fois par meilleur tour).
- **Nouvel essai** (`Attempt` change) : vider le tampon « en cours ».

## Lecture (prompt 07)

- Temps lu : t = prev.Stage.ElapsedSeconds + blend × (latest.Stage.ElapsedSeconds − prev.Stage.ElapsedSeconds), avec le même `blend` que `OpponentPublisher.Fill`.
- Visible si un meilleur existe, `Stage.IsRunning` est vrai et 0 ≤ t ≤ T du dernier échantillon ; masqué sinon (avant le départ, après l'arrivée).
- Index k avancé de façon monotone tel que T(k) ≤ t < T(k + 1) (remis à 0 au nouvel essai) ; u = (t − T(k)) / (T(k + 1) − T(k)).
- Position, braquage, suspension, vitesses de roues : interpolation linéaire ; orientation : `Quaternion.Slerp`.
- Pose convertie comme `OpponentPublisher` convertit un adversaire (mêmes repères, `EngineCoordinates`), vers une `OpponentView`.
- **Cas** : T(0) = 0, P(0) = (0, 0, 0) ; T(1) = 1/60, P(1) = (1, 0, 0) ; t = 1/120 → P = (0,5 ; 0 ; 0) à 1e-6 près.

## Fichier (prompt 07)

- Chemin : `<UserDataDirectory>/ghosts/{vehicleId}@{stageId}.rgghost` (même base que `GameHost.ReplayDirectory`).
- Format, petit-boutiste : `"RGGH"`, `ushort` version = 1, chaînes `BinaryWriter` de `vehicleId`, `stageId`, `vehicleConfigSha256`, `stageConfigSha256` (les empreintes du replay), `double lapSeconds`, `int count`, puis `count` échantillons (20 `float` chacun dans l'ordre de `GhostSample`).
- Chargé à la composition : rejeté sans erreur, avec une ligne de journal, si un identifiant ou une empreinte diffère, si la version est inconnue ou si le fichier est tronqué. Un meilleur tour chargé sert de référence ; un tour plus lent ne le remplace pas.
- Tests (`tests/RacingGame.Host.Tests`) : aller-retour du fichier ; refus d'une autre empreinte ; tour plus lent ignoré ; cas d'interpolation ; 0 octet alloué par `Tick` en lecture.

## Contrat de frontière (prompt 08)

- `FrameView.Ghost` (`OpponentView`) et `FrameView.GhostVisible` (byte), miroirs dans `rg_frame_view.h`, `CurrentVersion` + 1.
- `GhostLap` remplit `view.Ghost` et `view.GhostVisible`.

## Clients (prompt 08)

- Le fantôme est une seconde instance du modèle de la voiture du joueur, présentée comme un adversaire (même code de pose des roues que `OpponentVehicleView` dans Godot et `ARacingOpponentPawn` dans Unreal), masquée si `GhostVisible` = 0.
- Matériau : tous les maillages reçoivent un matériau translucide unique, bleu pâle (0,6 ; 0,8 ; 1,0), opacité 0,35, non éclairé si possible, sans ombre portée, sans collision, sans phares ni effets (pluie, poussière, traces).
  - Godot : `StandardMaterial3D` avec `Transparency = Alpha`, `ShadingMode = Unshaded`, mis en `MaterialOverride` de chaque `MeshInstance3D`, `CastShadow = Off`.
  - Unreal : un matériau translucide existant du projet (verre des voitures : le retrouver par grep dans `tools/unreal/` et `Source/`), en instance dynamique teintée et réglée à 0,35 ; ombres coupées (`SetCastShadow(false)`). Aucun matériau translucide trouvable : `Bloqué (information manquante : matériau translucide Unreal)`.
- Aucun code propre à un véhicule.
