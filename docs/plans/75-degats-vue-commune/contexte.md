# Chantier « degats-vue-commune » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Origine

Règle de l'utilisateur : Godot et Unreal passent par la même interface (`FrameView`, `SessionInfo`, commandes de `RacingGame.Host`). Le plan 73 résorbe les exceptions « transitoires » ; il laisse hors périmètre la classe O (champs lus par aucun client, bloc `Damage`, disposition figée par « host : frameview ») et les dégâts des adversaires. Ce plan les tranche avec une preuve mesurée.

## Fiche de cadrage

- Symptôme : sur la base `campagne/clients-68-72` (6 décembre 2026), sept champs de `DamageView` sont publiés et lus par aucun client : `CrushMeters`, `EngineDamage01`, `CoolantFraction01`, `RackOffsetRad`, `BrokenWheelMask`, `EngineSeized`, `DamageWarning`. Ils sont masqués par `DamageReason` dans `ReadElsewhere` (`FrontiereClientScenarios.cs` ~328, ~354-359). Godot (`Vehicle/VehicleDamageVisualizer.cs` 45-49) et Unreal (`RacingCarDamage.cpp` 39-45) ne lisent que `ZoneWeight01`, `SplitterDetached`, `WingDetached`. Les dégâts des adversaires n'existent nulle part : `OpponentState` (`Session`) ne porte ni `DamageState` ni poids de zone, `OpponentPublisher` publie caisse et roues, `OpponentExtraView` (plan 71) la seule surface.
- Réussi si : un scénario prouve que chaque champ de `Damage` est lu par les deux clients, ou figure dans une liste de décisions utilisateur nommée (jamais silencieuse) ; un second prouve que l'absence de dégâts d'adversaires est documentée et gardée ; `src/RacingGame.Host`, `Physics` et `Session` inchangés (aucune version d'API, aucun banc) ; en jeu, les deux clients affichent les mêmes valeurs après un choc.
- Priorité : une seule interface, puis réversibilité, puis durée.
- Hors périmètre : toute version d'API (v14, v15, v16 réservées) ; retirer un champ ou changer `DamageView` (100 octets, « host : frameview ») ; calculer les dégâts des adversaires ; une fonction nouvelle de rendu (vapeur du radiateur, roue masquée, voyant) ; les classes T et X du plan 73.

## Faits établis (6 décembre 2026)

- Doublons mesurés dans le code : `EngineDamage01` et `DamageWarning` sont aussi des signaux de tableau de bord (`DashboardSignal.EngineDamage01`, `DamageWarning`, indices 27 et 28 de `RacingDashboardScreen.h`, `Dashboard.Values`) ; `RackOffsetRad` est déjà ajouté à l'angle des roues avant publié (`VehicleSimulator.DamageWheels.cs`, `ApplyDamageGeometry`, `PublishDamagedAngles`) ; `ZoneWeight01 = CrushMeters / DamageMaxCrushMeters` (`FrameViewBuilder.FillDamage` ~273-288). Aucun véhicule du dépôt n'a de voyant branché sur `damageWarning` (`docs/degats.md`, « Rendu, audio, tableau de bord, réglage »).
- Surfaces d'affichage existantes qui lisent la vue sans règle : Godot `Gameplay/MinimalHud.Fault.cs` (bandeau de panne, texte composé une fois), `Gameplay/FfbTelemetryHud.cs` (panneau à bascule) ; Unreal `RacingHud.cpp` (~222, panne). Aucune ne montre de dégât.
- `DamageMode` (`Off`, `VisualOnly`, `Full`) ne règle que la voiture du joueur (`SessionCompositionRequest.Damage` → `SimulationSetup.Damage`).
- Le plan 72 ajoute `UnrealNotRead` (champs non lus par Unreal) ; le plan 73 ajoute les scénarios A, B, C et passe les tables en `internal`. Les entrées `Damage.*` y sont probablement listées : le prompt 04 les retire.

## Options étudiées

| Option | Verdict |
|---|---|
| Retirer les sept champs de `DamageView` | Écartée seule : version d'API non réservée, disposition figée, empreintes à régénérer. Reste un point « Décision utilisateur » (U1). |
| Garder sans lecteur, exception permanente nommée | Plus simple mais contredit le but (une interface lue) ; écartée tant qu'un affichage sans règle est possible. |
| Les deux clients affichent les valeurs brutes dans une surface existante (relevé de dégâts) | Retenue : réversible, aucun changement d'hôte, valeurs identiques par construction. Aucune fonction nouvelle de rendu. |
| Fonctions nouvelles (vapeur, roue masquée, voyant) | Hors plan : `Bloqué (décision)` si le prompt 01 conclut qu'un champ n'a pas d'autre usage. |

## Décisions

- Le prompt 01 mesure et arbitre champ par champ ; ses conclusions remplacent les hypothèses ci-dessus dans `contrat-inventaire.md`. Un champ sans consommation possible hors fonction nouvelle ou changement d'API rejoint la table `DecisionUtilisateur` du scénario D (jamais retiré sans accord).
- La table `DecisionUtilisateur` rend une décision en attente visible dans la suite (ligne imprimée), sans rendre le plan impossible à clore ; une entrée dont le champ est lu par les deux clients est périmée (échec).
- Dégâts des adversaires : constat documenté (`docs/degats.md`) et gardé par le scénario E ; leur calcul est la décision U2 (coût du pas, banc obligatoire, empreinte du solveur, version d'API pour publier `ZoneWeights` et `DetachedMask` dans `OpponentExtraView`).
- Pas de Godot lancé par les agents : build du client seulement. Unreal : `tools/unreal/build.ps1` puis `test.ps1` (sans rendu, une seule instance à la fois) ; Unreal absent : `AVERT`, validation partielle.
- Le plan 74 (`feature/godot-materiaux-vue`) est indépendant ; en cas de conflit sur `FrontiereClientScenarios.cs`, la fusion se fait table par table.
