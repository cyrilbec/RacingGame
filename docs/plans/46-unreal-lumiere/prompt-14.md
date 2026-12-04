# Prompt 14 — Calage des cadences en 3440×1440

Modèle : Sonnet, thinking low (mesures répétées, une seule variable à régler selon une échelle fixée).

Contrats à lire : [contrat-outils.md](contrat-outils.md), [contrat-qualite.md](contrat-qualite.md).

- Objectif : mesurer la cadence de chaque préréglage en 3440×1440 et caler la ligne « Résolution interne » de la table pour tenir les cibles (180, 120, 60 i/s ; Ultra sans cible).
- Mesure : `./tools/unreal/capture-track-render.ps1 -Tag p14-<qualité> -Stage imola_2024 -State tous -Quality <qualité> -Resolution 3440x1440`. Cadence d'une vue = `1000 / image_ms` (`gpu.txt`) ; cadence du préréglage = la plus basse des vues, tous états confondus.
- La fenêtre doit faire 3440×1440 : une ligne `RG_CAPTURE` avec une autre taille invalide la mesure (`Bloqué`, avec la taille relevée).
- Règle de calage, par préréglage Bas, Moyen, Haut :
  1. Mesurer à la valeur de la table.
  2. Cadence ≥ cible × 1,05 : essayer le cran au-dessus de l'échelle ; le garder s'il tient encore la cible × 1,05, sinon revenir.
  3. Cadence < cible × 1,05 : descendre d'un cran et mesurer de nouveau, jusqu'à 50.
  4. Cible manquée à 50 : ne rien changer d'autre (ni Lumen, ni ombres, ni seuil). Rendre `Bloqué (cadence : <qualité> <i/s> à 50 %, vue <nom>)`.
- Ultra : mesurer une fois, ne rien caler.
- Six mesures au plus par préréglage.
- Fichiers de départ : `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingRenderQuality.cpp` (ligne `r.ScreenPercentage` de `ApplyQuality`) ; [contrat-qualite.md](contrat-qualite.md) : reporter les valeurs retenues dans la table (ligne « Résolution interne » et mode DLSS équivalent).
- Scénarios d'itération : aucun. `./tools/unreal/build.ps1`, `./tools/unreal/test.ps1`.
- Critère de sortie : Bas ≥ 180, Moyen ≥ 120, Haut ≥ 60 i/s sur la vue la plus lente, mesurés après calage ; table du contrat à jour.
- Acquis à proposer : par préréglage, résolution interne retenue, cadence la plus basse et sa vue, `gpu_ms` correspondant ; cadence d'Ultra.
