# Contrat — inventaire des champs `Damage` (écrit au prompt 01)

Lu par les prompts 01 à 06. Le prompt 01 remplace les sections « Mesure » et « Arbitrage » par les lignes mesurées ; les attentes viennent de la base du 6 décembre 2026 (hypothèses, à vérifier, pas à supposer).

## Mesure

Colonnes : `Champ | Table(s) | Godot lit | Unreal lit | Doublon (publié ailleurs) | Écrit par le calcul de la session`. Attendu : dix feuilles (`CrushMeters`, `EngineDamage01`, `CoolantFraction01`, `RackOffsetRad`, `BrokenWheelMask`, `SplitterDetached`, `WingDetached`, `EngineSeized`, `DamageWarning`, `ZoneWeight01`, plus tout champ ajouté par les plans 71 à 73) ; lus par les deux : `ZoneWeight01`, `SplitterDetached`, `WingDetached` ; lus par aucun : les sept autres. Doublons attendus : `EngineDamage01` et `DamageWarning` (`Dashboard.Values`), `RackOffsetRad` (angle des roues avant), `CrushMeters` (`ZoneWeight01` × borne).

## Arbitrage

Une ligne par champ lu par aucun client : issue L ou U (`contrat-regles.md`), la surface d'affichage retenue et la ligne de texte (libellé, unité, nombre de décimales, un seul texte pour les deux clients).

## Surface d'affichage

Par client, la surface existante choisie (Godot : `Gameplay/FfbTelemetryHud.cs` ou `MinimalHud` ; Unreal : `RacingHud.cpp` ou un écran existant), sa bascule existante, la manière de ne rien allouer par image (texte recomposé à changement). Critère : surface qui lit déjà la vue, sans nouvelle touche.

## Dégâts des adversaires

Constat mesuré : champs de `OpponentState` et de `OpponentExtraView`, ce que `OpponentWorkers` calcule, application éventuelle de `DamageMode` aux adversaires.

## Décisions utilisateur

Liste numérotée U1, U2… avec l'énoncé de la décision, ce qu'elle change (API, disposition, banc) et le champ concerné.
