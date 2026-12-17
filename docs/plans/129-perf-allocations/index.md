# Chantier « perf-allocations » — index

Orchestrateur : Haiku, thinking low

Objectif : zéro collecte du ramasse-miettes sur 60 s de roulage Godot en régime établi (cockpit, Sebring) et pas de pointe à la création des pavés d'herbe, sans changer physique, FFB, contrat de frontière ni réglage.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 129-perf-allocations

## Règles communes

- Branche `feature/perf-allocations`, base `campagne/perf-affichage`, worktree `RacingGame-slot5` ; aucun push. Prompts en série : un seul worktree, donc une compilation et un Godot à la fois.
- Interdits : physique, FFB, pas de simulation (`ReplayRecorder.GetCommand` compris), `src/RacingGame.Host.Contract/`, en-têtes C, `RenderSettingTable`, `OptionHelp` (plan 128). Besoin d'un réglage ou d'une donnée de contrat : `Bloqué (information manquante)`.
- Tout ce que le plan produit (tests, sorties de mesure) va sous `tests/` ou `artifacts/perf-allocations/` ; preuves : [contrat-preuves.md](contrat-preuves.md). Mesure Godot : `Modèle` inchangé mais `— exclusif machine` (`qwinsta` doit montrer `>console`, aucun autre Godot ouvert, ne jamais en fermer un).
- Validation : exception à `AGENTS.md` sans effet ; ce plan : `./tools/test.ps1 -Palier unit,architecture` après tout C#, `-Only` pour cibler un test ; jamais `verify.ps1`, `verify-quick.ps1` ni la suite headless complète.

## Contrats figés

- [contrat-conception.md](contrat-conception.md) : API à créer, noms des tests, lignes de sonde, constantes et formules du plan.
- [contrat-preuves.md](contrat-preuves.md) : critères, commandes, valeurs attendues, essai final.

## Acquis

- Prompt 01 : 4 tests (AllocationsPilotageTests ×3, AllocationsHoteTests ×1) ; rouge : résolution 10,3 Mo/2 000 appels, mappeur 17,2 Mo (A) et 20,4 Mo (B)/2 000 appels, hôte 15,05 Mo/1 800 images (≈ 8,4 Ko/image) ; 3 tests sous Skip jusqu'aux prompts 03, 04, 05.
- Prompt 01 : 7 échecs préexistants hors périmètre (Physics.Tests, `ImpactAudioTests` « Caractérisation des composants au bit près », reproduits sur `campagne/perf-affichage`) : à ignorer dans le palier unit, ne pas corriger.
- Prompt 03 : `BindingResolver.Resolve(profile, samples, reuse)` à 0 octet sur 2 000 appels, égal au bit à la référence (6 jeux, 3 profils) ; `DeviceMatcher.ResolveExact` dans le chemin par image ; le prompt 04 appelle la surcharge `reuse` avec une instance conservée dans `DrivingCommandMapper`. Palier complet non rejoué après le dernier correctif du 03 : rejoué au 04, vert (hors 7 `ImpactAudioTests`).
- Prompt 04 : `DrivingCommandMapper.Map` à 0 octet sur 2 000 appels (profils A et B, 17,2 et 20,4 Mo avant) : tampons en champs, variantes de `CommandGates` en tampon, `ControlCatalog.IsAvailable(action, mode)` ; `GatePedals` alloue encore tant qu'une pédale n'est pas armée (voulu).
- Prompt 04 : pièges à éviter : `Enum.HasFlag` boxe en Debug (masque) ; une fermeture capturée à l'entrée d'une méthode alloue même si le lambda n'est pas pris (sortir le lambda) ; prédicats créés une fois au constructeur.
- Prompt 05 : `UpdateControls` + `Tick` à 0 octet sur 1 800 images (832 o/image avant) ; préremplissage du rejeu = clamp(ceil(300·Hz/1024), 16, 64 Mo/(1024·88)) = 293 blocs à 1 000 Hz (26,4 Mo), surcoût de `Compose` ≈ 6 ms ; `ReplayRecorder.ReserveCap` devient une propriété ; durée du palier inchangée (b409b855).
- Prompt 05 : pièges : `GatePedals` copiait les échantillons tant qu'une pédale n'était pas armée (copie en réserve par appareil) ; comparer `ControlDevice` par valeur ; `VehicleSettingsLibrary.Get` copie le record à chaque appel (`VehicleSettingsSession.Selection` en cache).
- Prompt 02 : sondes Godot (`FIL images > 16,7 ms`, `-GrassJump` → lignes HERBE ; `GrassBlades.ForgetCells/PendingCells/TakeWorstProcessMs`) (04b29589). Base (03-05 inclus, machine saturée 94-100 % : temps non comparables, allocations valides) : 1 collecte gen1 (pause 20 ms), 0,6 Mo/s au fil principal ; herbe au saut : pire `_Process` 73 ms en 1 image.
- Prompt 02 : sites d'allocation à traiter (Ko/s) : `VehicleMirrors.Update` 88+43, `VehicleSurfaceMaterials.Update` 51+46+26, `RoadStateTextures.UploadExpandedRubber` 35+21, `VehicleSurfaceState.Present` 33+30+26, `MinimalHud.Present` 23+14+9 ; `WaterFilm` < 1 Ko/s (hypothèse écartée). Palier unit non terminé sous charge (prompt 06 le rejoue).
- Prompt 06 : `WaterFilm` sans allocation (textures en cache) ; `VehicleSurfaceMaterials.ApplySurfaceState`/`Update` convertissent chaque paramètre en `Variant` une fois par appel ; `SkidMarkRenderer.Upload` réutilise tableaux et `ArrayMesh` (remplissage dégénéré, 2 048 sommets par bloc modifié) (79f48bd1). Palier vert hors `ImpactAudioTests`.
- Prompt 06 : non vérifiés sans Godot : `verify_skidmarks.gd` et les allocations Godot → au 09 ; restent à traiter au 09 : `RoadStateTextures.UploadExpandedRubber`, `MinimalHud.Present` (si le 07 ne le couvre pas) ; `VehicleMirrors.Update` relève du plan 130.
- Prompt 07 : `Utf8TextCache` (`Utf8Text32`/`Utf8Text64`, `Changed`) ; libellés réaffectés seulement si la chaîne change dans `DashboardScreen`, `MinimalHud` (vitesse, régime, rapport, carburant, météo, braquage, chrono) et `ReplayController` (73635b46). `MinimalHud.cs` à 500 lignes (limite RG0008).
- Prompt 07 : restent au 09 les textes composés de `MinimalHud.Present` (températures et usure des pneus, AÉRO, fenêtres optimales, P2P/charge) ; allocations Godot non mesurées.
- Prompt 08 : herbe au saut : pire `_Process` 4,71 ms (73 ms avant), 13 images pour compléter, mesuré sous 59-79 % de charge (78799915) ; budget `JumpBudgetMs` = 4 ms (1 ms en roulage), réserve de pavés préchauffée ×1,5, listes recyclées, `StringName` « eye » en cache ; accesseurs de contrôle dans `GrassBlades.Verification.cs` (RG0008).
- Prompt 09 (3 tentatives, 915000fd, 40fbbd46, 99f6f7c3, 8bcbcff0) : textes du HUD recomposés au changement (`MinimalHud.Tyres.cs`, essence) ; `StringName` et `Variant` d'objets conservés (nuages, vent, brume, film d'eau, traces, images de gomme) ; `render-settings.json` relu seulement si date ou taille changent ; rappels de compositeur relayés par `RenderCallbackRelay.gd` (enveloppes `RenderDataRD`/`RenderSceneDataRD` par image supprimées ; image à comparer par capture à la recette). Fil principal 0,6 → 0,1 Mo/s ; herbe au saut 4,70 ms / 14 images ; `verify_skidmarks` 75 quads.
- Prompt 09 : critère 7 NON atteint (≈ 1 gen1 AllocSmall par minute, fil principal) ; restent `VehicleMirrors.Update` 29-47 Ko/s (plan 130), `Utf8Text.Read` 9-11, `VehicleSurfaceMaterials.Update` 4-7 (Variant de `Projection` ; 4 uniformes vec4 refusés, ~0,1 ms), `MinimalHud.PresentTyreTexts` 5. Décision du coordinateur : critère jugé à la recette de campagne après intégration du 130, seuil inchangé. Mesures en session RDP (allocations seules valides) ; gen2 `InducedLowMemory` dues à la RAM saturée par une autre session. « adversaires parallèles : 0 octet par lot » : instable (mesure GC sur tout le processus), non reproduit seul.
- Prompt 10 : docs à jour (`tools/README.md`, `Track/README.md` dont `RenderCallbackRelay.gd`, README de l'hôte et des tests) (1c8f954b) ; check_docs et palier docs verts ; palier unit, architecture vert hors 7 `ImpactAudioTests` préexistants ; critère 5 vérifié. Preuve 4 sans sortie ciblée dans l'index et preuve 8 partielle → rejouées par la recette ; critère 7 reporté à la recette de campagne. Plan non archivé. Suite headless complète non lancée.
- Correctif de recette (preuve 8 refusée : `VehicleSurfaceMaterials` 15 Ko/s, `RoadStateTextures` 4, `HostSettings.RenderFile` 2) : `car_world_to_local` en 3 `vec4` avec `mat4` reconstruit dans le shader (+15 µs/image mesurés sur 31 matériaux, image identique au bruit près, captures Porsche sale et pluie) ; `StringName` de gomme statiques ; `render-settings.json` interrogé toutes les 120 lectures, invalidé aussitôt par le compteur d'écritures `RenderSettingsFile.Generation` (déclaré dans `etat-statique.txt`) (65ffe659). Trace 59 s : 0 ligne ALLOC ≥ 2 Ko/s dans un fichier du plan, fil principal 0,0 Mo/s, 0 pause GC ; restent `VehicleMirrors` (plan 130) et `ScatterPublisher.Build` 2 Ko/s hors plan.

## Prompts

- [Prompt 01 — Sondes C# : tests d'allocation et d'équivalence](prompt-01.md) — Fait
- [Prompt 02 — Sondes Godot et mesure de base](prompt-02.md) — Fait — dépend de 01 — exclusif machine
- [Prompt 03 — Résolution des liaisons sans allocation](prompt-03.md) — Fait — dépend de 01
- [Prompt 04 — Portes de commande et mappeur sans allocation](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Hôte : enregistreur et image sans allocation](prompt-05.md) — Fait — dépend de 04
- [Prompt 06 — Godot : film d'eau, matériaux de carrosserie, traces de pneus](prompt-06.md) — Fait — dépend de 02
- [Prompt 07 — Godot : textes UTF-8 en cache](prompt-07.md) — Fait — dépend de 06
- [Prompt 08 — Godot : herbe étalée et sans allocation](prompt-08.md) — Fait — dépend de 07 — exclusif machine
- [Prompt 09 — Mesure finale et reliquat](prompt-09.md) — Fait — dépend de 05, 08 — exclusif machine
- [Prompt 10 — Finalisation](prompt-10.md) — Fait — dépend de 09
