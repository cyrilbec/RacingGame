# Prompt 06 — Lot A : porte-clés, pilote, filet

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-decisions.md](contrat-decisions.md), [contrat-champs.md](contrat-champs.md).

- Objectif : lignes du lot 06 : publieurs (0 octet par `Tick`, ordre fixe dans `GameHost.Tick`), Godot lit `FrameView` et applique, Unreal supprime son port (`RacingCarSoftParts.cpp`) et lit `FrameView`.
- Ne pas modifier les scénarios du prompt 02.
- Scénarios d'itération : `RG_ONLY=l'hôte calcule|host gamehost|frontière champs consommés` ; build de la solution et `tools/unreal/build.ps1`.
- Critère de sortie : équivalence et « sans port » verts pour ces trois éléments ; dettes `RG1003`/`RG1005` correspondantes retirées.
