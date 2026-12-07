# Chantier « hote-calcule-client-applique » — index

Orchestrateur : Haiku, thinking low

Objectif : Godot et Unreal reçoivent les mêmes résultats calculés par l'hôte et n'ont plus aucun menu ; `IPresentationServices` disparaît, le contrat du launcher est séparé, la parité contrat ↔ API C est complète.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 79-hote-calcule-client-applique

## Règles communes

- Démarre après le plan 78 (base verte, garde-fous actifs) sur `campagne/clients-68-72`. Une seule montée de version, au prompt 02 : `RG_API_VERSION` 19, `FrameView` 15.
- Le client applique, il ne calcule pas : une donnée manquante est un `Bloqué (contrat : …)` ; aucune dette nouvelle, aucune exception ; les scénarios du prompt 02 ne s'affaiblissent pas.
- Aucun test Godot ni Unreal en jeu par les agents : builds seulement ; l'utilisateur teste à la fin du plan 80.
- Validation : exception au règlement de `AGENTS.md` ; chaque prompt itère sur ses `RG_ONLY` ; banc au prompt 11 ; suite complète au prompt 12.
- Pas de fusion dans `main` ni de push sans demande de l'utilisateur.

## Contrats figés

- [contrat-decisions.md](contrat-decisions.md) : devenir de chaque service de présentation et de menu, par lot.
- [contrat-scission.md](contrat-scission.md) : contrat des clients et contrat du launcher.
- [contrat-champs.md](contrat-champs.md) : champs publiés, commandes, valeurs de référence (écrit au prompt 01).

## Acquis

- Prompt 01 : `contrat-champs.md` fait foi (noms, tailles, exports, références) ; Unreal n'a ni voyants ni répétitions, et refait le tirage d'herbe dans un autre ordre que Godot.
- Prompt 01 : filet, voyants, eau du pare-brise et sillage encore calculés côté client ; pose du pilote, peluche, carte des bas-côtés et aspect météo déjà publiés.
- Prompt 02 : API 19, `FrameView` 15 ; types dans `FrameView.HostComputed.cs`, refus dans `GameHost.HostComputed.cs` ; `StageInfo.OverlayReady` inchangé (lot 09) ; Unreal envoie boucle-centre 0 (lot 06).
- Prompt 02 : scénarios « l'hôte calcule : » rouges comme prévu ; 4 anciens contrôles rouges jusqu'au prompt 09 (« champs consommés » Godot et Unreal, « client de référence » ×2), admis par l'orchestrateur sans les modifier.
- Prompt 03 : clients = `IHostFactory` et `IHostRenderSettings` ; launcher = `ILauncherFactory` ; `LoadSessionRequest` résout `--replay` ; 138 dettes retirées (111 restantes).
- Prompt 03 : scripts `verify_vehicle.gd`, `verify_stage_replay.gd`, `hitch_lap.gd`, `verify_dashboard_display.gd`, `verify_imola_stage.gd` cassés par les retraits : à rebrancher au prompt 04 ; `StageCatalog.LoadVisual` reste, à renommer.
- Prompt 04 : scripts `tools/godot` lancent une partie par `--write-session` (`SessionWriter.cs`) puis `Main.tscn`, non exécutés ; `StageCatalog` devenu `StageVisualLoader`.
- Prompt 04 : « l'hôte calcule : Godot » ne cite plus de menu (52 citations de présentation, lots 06-10) ; qualité et affichage restent lus par `IHostRenderSettings`.
- Prompt 05 : `ILauncherSession.ReplayPath` vérifié au lancement (refus affiché, aucun processus) ; scénario « rejeu refusé au lancement » vert.
- Prompt 05 : aucune action de rétroviseur ajoutée : `SetMirrorNamed` ne servait qu'aux scripts de vérification, le réglage reste sur la page Partie.
- Prompt 06 : filet et peluche publiés (`DriverPublisher`), `SettleSoftParts` rempli, port Unreal des pièces souples supprimé ; des volumes de contact inchangés ne recréent plus le pendule ; 26 dettes retirées.
- Prompt 06 : au lot 07, retirer `WindscreenRain` laissera Godot sans lecteur de `Dynamics.Motion.SpecificForce` et `IsValid` : les lire dans le relevé de diagnostic (`FfbTelemetryHud`), comme Unreal (`RacingViewReadout`).
- Prompt 07 : eau, voyants et répétitions tenus par l'hôte (`GameHost.Rehearsals.cs`) ; Godot envoie `SetWindscreen` ; voyants ajoutés à Unreal ; 28 dettes retirées.
- Prompt 07 : force spécifique, vitesse de caisse et gerbe du pare-brise lues par Godot dans `FfbTelemetryHud` seulement ; `verify_*.gd` des voyants, essuie-glaces et pluie non exécutés.
- Prompt 08 : pneus mesurés par l'hôte (`SetTirePoints`, 38 exports), ancres dans `BodyAnchors`, signaux dans la description ; `HostCallbacks.HoodMount` retiré.
- Prompt 08 : deux liens cassés depuis le prompt 04 (`README.md` vers `VehicleCatalog.cs`, `content/stages/README.md` vers `StageCatalog.cs`), à corriger au prompt 09.
- Prompt 09 : sillage, tirages d'herbe et carte des bas-côtés publiés et lus par les clients ; les quatre contrôles transitoires sont verts ; il reste 43 dettes (35 `RG1003`, 4 conversions, 4 FMOD).
- Prompt 09 : `OverlayReady` écrit au `Tick` ; essai Unreal : `./tools/unreal/prepare.ps1 -Force` obligatoire, sinon pas d'herbe sur les cartes déjà importées.
- Prompt 10 : 0 dette, 56 exports (API 19, option `simulated_controls`) ; les clients nomment un dossier de contenu (`IContentSource` au launcher, `OpenDiskContent` retiré) ; œil et pivot en repère moteur dans `VehicleInfo`.
- Prompt 10 : liaisons FMOD dans `RacingGame.Audio.Fmod/Bindings/`, hors règle des 500 lignes comme code tiers (accord de l'utilisateur) ; `verify_*.gd` non exécutés.
- Prompt 11 : diff relu sans correction (contrat relu sur son premier tiers seulement) ; banc 10/10, ni `FAIL` ni `AVERT`.
- Prompt 11 : au prompt 12, réparer `tools/godot/verify_stage_replay.gd` (lit `ReplayController.StepCount`, supprimé) sans l'affaiblir, et les commentaires périmés de `rg_host.h` / `RacingHostApi.h`.
- Prompt 12 : suite headless complète verte (520 contrôles), verify-quick -HeadlessOnly vert, build Unreal réussi ; rejeu corrigé sans `StepCount` (total de pas non publié au client, à décider) ; essai final en jeu à faire par l'utilisateur (`artifacts/campagne/clients/essai-final.md`).

## Prompts

- [Prompt 01 — Inventaire mesuré : champs et commandes](prompt-01.md) — Fait
- [Prompt 02 — Vues vides, versions et scénarios (en échec)](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Contrat du launcher séparé](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Godot sans menu](prompt-04.md) — Fait — dépend de 03 — vague 1, parallélisable avec 05
- [Prompt 05 — Rejeu choisi par le launcher, rétroviseurs par action](prompt-05.md) — Fait — dépend de 03 — vague 1, parallélisable avec 04
- [Prompt 06 — Lot A : porte-clés, pilote, filet](prompt-06.md) — Fait — dépend de 04, 05
- [Prompt 07 — Lot B : pare-brise, voyants, répétitions](prompt-07.md) — Fait — dépend de 06
- [Prompt 08 — Lot C : mesures sur le modèle](prompt-08.md) — Fait — dépend de 07
- [Prompt 09 — Lot D : météo, sillage, bas-côtés, herbe](prompt-09.md) — Fait — dépend de 08
- [Prompt 10 — Fin de IPresentationServices](prompt-10.md) — Fait — dépend de 09
- [Prompt 11 — Revue du diff](prompt-11.md) — Fait — dépend de 10 — exclusif machine (banc)
- [Prompt 12 — Finalisation](prompt-12.md) — Fait — dépend de 11
