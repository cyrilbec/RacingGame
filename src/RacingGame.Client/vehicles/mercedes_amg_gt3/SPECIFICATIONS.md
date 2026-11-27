# Mercedes-AMG GT3 Evo — Spécifications

> Squelette M0 : la physique est une copie **provisoire** de la Porsche 992 GT3 R, remplacée par M3/M6. Chaque lot remplit sa section.

## Références constructeur

_À remplir (M3)._

## Modèle GLB et nœuds

_À remplir (M1)._

## Modèle et réglages RacingGame

_À remplir (M3)._

## Aérodynamique

_À remplir (M6)._

## Écran du tableau de bord et réglages du cockpit

_À remplir (M3 : cockpit ; M5 : écran)._

## LED du tableau de bord

_À remplir (M5)._

## Masses non suspendues et pneus

_À remplir (M3)._

## Ralenti

_À remplir (M3)._

## Audio

**Provenance.** Banque `audio/rss_gtm_mercer_v8.bank` (170 Mo, FMOD Studio, même format 80/70 que la Porsche), versionnée via Git LFS (`.gitattributes`, décision D2). Les dossiers `sound/Mercedes AMG GT3/` ne sont pas suivis par Git ; seul le `.bank` du paquet est utilisé. Les `Master.bank` (43,8 Mo) et `Master.strings.bank` (128 Ko) sont des copies identiques (octet à octet) de celles de la Porsche, dont les 29 GUID de bus, VCA et instantanés sont communs (d'après le plan, non relus ici).

**Inventaire** (`tools/fmod_bank_inspect --instances`, sortie dans `artifacts/mercedes-amg-gt3/bank_inventory.json`) : 19 événements, les 11 rôles de `studioEvents` se chargent et créent une instance (0 erreur). Bornes relevées : `rpms` 0–20000 (`engineExt`), `rpms` 0–15000 (`engineInt`), `drivetrain_speed` 0–350 (`transmission`), `speed` 0–500 (`wind`), identiques aux défauts. Aucun `studioParameters` n'est donc déclaré ; les noms de paramètres sont ceux par défaut.

**Bloc `audio`.** `bank`, `studioMasterBanks` (strings puis Master), `studioEvents` (GUID de `GUIDs.txt`, table de M2). `studioCabinVibrationGain` 6 et `cabinVibration` sont repris de la Porsche, **estimation non mesurée sur la Mercedes, à régler en jeu** (le V8 et la masse diffèrent). Le réglage du crissement (`slipStart01`, `gripStart01`, `minTireSpeedMps`, `minTireLoadNewtons`, `smoothingSeconds`, `minDistanceMeters`, `maxDistanceMeters`) n'est pas déclaré : ce sont les défauts documentés, comme pour la Porsche. Le bloc `audio.wipers` est ajouté par M4.

**Pas de turbo.** Le V8 atmosphérique n'a pas d'événement `turbo` ni de `physics.engine.turbo` ; les événements `tractioncontrol_*`, `gear_grind`, `horn`, `door`, `wheel` et `bodywork` ne sont pas branchés, comme pour la Porsche.

**Vérification.** `RacingGame.Physics.Headless` : le scénario `StudioAudioScenarios` vérifie désormais, pour chaque package qui déclare une banque, les deux Master banks, les 11 rôles et un fichier réel (pas un pointeur Git LFS non tiré). Essais restants en jeu : niveau du moteur et des vibrations, crissement, et vérification de la lecture réelle dans Godot (`tools/verify_*` non exécutés ici).

## Attribution du modèle

_À remplir (M1)._
