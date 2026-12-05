# Prompt 11 — Aspect du béton et rubans

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-budget.md](contrat-budget.md), [contrat-rubans.md](contrat-rubans.md), [contrat-materiaux.md](contrat-materiaux.md).

- Objectif : béton de Sebring convaincant : joints en creux avec mastic et arêtes écaillées (rubans), teinte variant d'une dalle à l'autre, réparations d'enrobé (`kind: patch`, générateur à graine fixe), grain et normales fins, taches d'huile dans les stands.
- Créer `Track/RoadRibbons.cs`, son shader et `verify_ribbons.gd` (contrat).
- Fichiers de départ : `Track/RoadDecal.gdshader`, `Track/SkidMarkRenderer.cs` (maillage en ruban), `Track/AcMultilayer.gdshader`, `Track/AsphaltDetail.gdshaderinc`, `Assembly/RacingGameRoot.cs` (~175, accroche des champs).
- Contrôles : `verify_ribbons.gd`, `verify_wet_track.gd`, `RG_ONLY=frontière|architecture` ; vues `beton-*` sec et mouillé (flaques toujours alignées, pas de scintillement).
- Critère de sortie : planche `sf-p11` ; rubans par type et `gpu_ms` dans « Acquis ».
