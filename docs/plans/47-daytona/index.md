# Chantier « daytona » — index

Orchestrateur : Haiku, thinking low

Objectif : Daytona, tracé routier `sportscar`, jouable au niveau de Sebring (relevés à 31° corrects, palmiers 3D).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 47-daytona

## Règles communes

- Le mod `C:\Projets\RacingGame-ressources\ac_tracks\rt_daytona` est en lecture seule ; GLB et textures vont au magasin, jamais dans git.
- Worktree neuf : `./tools/content/sync-assets.ps1` avant tout contrôle ; Godot : `RACINGGAME_GODOT` = console du dépôt principal (`C:\Projets\RacingGame\Godot_exe\`).
- Sans la clé `tirePatchFollowsSlope`, physique identique au bit ; Imola et Sebring ne changent pas.
- Échec « json » sur une clé `vehicle:*` : dépend de fichiers locaux ignorés par git ; le signaler, ne jamais la recaler.
- Validation : chaque prompt se limite à ses contrôles ciblés ; suite complète et Godot au prompt 10.

## Contrats figés

- [contrat-import.md](contrat-import.md) : options de l'importeur, correspondance des surfaces, commande et résultat attendu.
- [contrat-contact-pente.md](contrat-contact-pente.md) : interface, algorithme et cas numériques du patch sur dévers.

## Acquis

- Prompt 01 : `import_ac_track.py` accepte `--exclude REGEX` (filtre sur le nom de fichier, avant contact et visuel) et `--tire-follows-slope` ; `import-ac-track.ps1` expose `-Exclude` et `-FollowSlope`.
- Prompt 01 : `surface-maps/daytona.json` créé ; `daytona` ajouté aux `ValidateSet` et listes des 4 scripts de cuisson/capture, et à la doc.
- Prompt 09 : 1 constat corrigé (commentaire de `VehicleSimulator.State.cs`), 5 signalés. Sans la clé, `TrySampleTireContact` est identique au bit à `main`. Signalés : vibreurs chanfreinés 0-60° (montée du patch à valider en jeu) ; jonctions plat/relevé (pli convexe ignoré) ; requêtes de sol non couvertes par le patch (`AerodynamicsModel.GroundClearance` ~14 % à 31°, `Chassis`, traces, départ et grille, `DriverObservation`, `DrivableCorridor`, `GameHost.Terrain`) ; empreintes `stage:imola_2024` et `stage:sebring` recalées (champ exposé, physique inchangée).
- Prompt 08 : `materials_look.json` écrit (regex sur les noms du GLB) ; 5 vues Daytona dans `capture_track_views.json` (départ, relevé 2423 et 2798 m, chicane arrière 3985 m, infield 695 m ; les deux dernières stations sont au choix de l'agent, à ajuster). Planche Haut dans `captures\rendu-piste\p47\`. `FAMILLES daytona` : béton 29, métal 29, pneus 7.
- Prompt 08 : défauts restants hors `materials_look.json` : grillages très pointillés (alpha-hash, `StageMaterials*.cs`), herbes d'accotement en plaques blanches, nuages flous.
- Prompt 07 : 711 arbres dans `content/stages/daytona/vegetation.json` (washingtonia 239, sabal 9, live_oak 245, laurel_oak 218) ; aucun arbre à moins de 23 m de l'axe. `verify_vegetation` vert sur Sebring et Daytona. Essai en jeu à demander.
- Prompt 06 : critère retenu par décision de l'utilisateur : centile 99 du dévers (décalages 0 et ±3 m) ; daytona 31,1° (dans 28-33°), sebring 4,8°. Maximum brut daytona 51,7° à 981,5 m (pic d'une station, non retenu).
- Prompt 06 : différence seconde p99 sebring 21,79 mm ; daytona 5,64 mm hors dévers, 3,97 mm dans les plages > 20°. À essayer en jeu : daytona 2423-3173 m et 4286-5036 m (dévers), 3985 m (89 mm), 695 m, 612 m et 1039 m ; sebring 1863 m et 2933 m.
- Prompt 05 : `"tirePatchFollowsSlope": true` ajouté dans `content/stages/daytona/stage.json` ; Imola et Sebring intacts. Essai en jeu 911 Cup à faire (virage 1, à fond puis mi-vitesse).
- Prompt 04 : algorithme posé dans `TrySampleTireContact` (plan tangent sur l'échantillon 0 si le drapeau est actif et `n.Z > 0.5`, puis `slopeRise` soustrait) ; sans drapeau, le calcul est inchangé. Cas A à E et json verts.
- Prompt 03 : hauteurs mesurées, cas A arrière 0,051207 / avant 0,049138 ; cas C1 arrière 0,045711 / avant 0,044319. Sans algorithme, B et C2 rendent les mêmes hauteurs que A et C1 (échec attendu).
- Prompt 03 : `ITireContactPolicy`, `ImportedTrack.Read(..., tirePatchFollowsSlope)`, `StagePackage.TirePatchFollowsSlope` et la sonde `ProbeTireContact` sont posés ; scénarios dans `TireContactSlopeScenarios.cs`.
- Prompt 02 : route Daytona 5 736,3 m (mode loop), 1 avertissement (`heli_yellow_idling.kn5`, émis avant le filtre `-Exclude` : à corriger côté importeur), GLB ≈ 500 Mio non suivi, départ : spawn 5 m, porte 35 m.
- Prompt 02 : pour un worktree neuf, compiler le client C# (`dotnet build` Debug) et copier le HDR ignoré (`assets/sky/`) avant l'import ; sans cela l'import échoue à « godot » ou « Hauteurs ».
- Prompt 01 : `capture-track-render.ps1` inclut `daytona` dans « tous » sans vues dans `capture_track_views.json` ; un lancement sans `-Stage` échoue tant que le prompt 08 n'a pas ajouté les vues.

## Prompts

- [Prompt 01 — Options d'import et listes de circuits](prompt-01.md) — Fait
- [Prompt 02 — Import de Daytona](prompt-02.md) — Fait — dépend de 01 — essai en jeu
- [Prompt 03 — Plomberie et scénarios du dévers](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Patch de pneu suivant la pente](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Activation sur Daytona](prompt-05.md) — Fait — dépend de 04 — essai en jeu
- [Prompt 06 — Relevé des dévers et du maillage](prompt-06.md) — Fait — dépend de 02
- [Prompt 07 — Palmiers 3D](prompt-07.md) — Fait — dépend de 02 — essai en jeu
- [Prompt 08 — Matériaux et planche de rendu](prompt-08.md) — Fait — dépend de 06, 07 — essai en jeu
- [Prompt 09 — Revue](prompt-09.md) — Fait — dépend de 05, 06, 07, 08
- [Prompt 10 — Finalisation](prompt-10.md) — À faire — dépend de 09 — essai en jeu
