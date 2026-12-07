# Prompt 08 — Lot C : mesures sur le modèle

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-decisions.md](contrat-decisions.md), [contrat-champs.md](contrat-champs.md).

- Objectif : lignes du lot 08 : points bruts du pneu envoyés par les deux clients et mesurés par l'hôte (Unreal retire sa mesure `RacingCarTires.cpp:28`) ; Godot envoie la boîte de caisse et lit les ancres ; indices des signaux du tableau de bord dans la description du véhicule (Unreal retire sa table jumelle).
- Ne pas modifier les scénarios du prompt 02.
- Scénarios d'itération : `RG_ONLY=l'hôte calcule|pneus|caméra|description` ; build de la solution et `tools/unreal/build.ps1`.
- Critère de sortie : équivalence et « sans port » verts pour ces éléments ; dettes retirées.
