# Prompt 09 — Lot D : météo, sillage, bas-côtés, herbe

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-decisions.md](contrat-decisions.md), [contrat-champs.md](contrat-champs.md).

- Objectif : lignes du lot 09 : Godot lit `WeatherLookView` ; sillage publié (Unreal retire sa sélection) ; carte des bas-côtés par tampon ; placements d'herbe publiés et lus par les deux clients.
- Ne pas modifier les scénarios du prompt 02.
- Scénarios d'itération : `RG_ONLY=l'hôte calcule|météo|sillage|herbe|bas-côtés` ; build de la solution et `tools/unreal/build.ps1`.
- Critère de sortie : équivalence et « sans port » verts ; dettes retirées ; les quatre rouges transitoires du prompt 02 (« champs consommés » Godot et Unreal, « client de référence ») sont verts, sans modification de ces contrôles (`RG_ONLY` les inclut : `frontière : champs consommés|client de référence`).
