# Contexte — vent et végétation (plan 63, rédigé le 2026-12-05)

## Fiche de cadrage

- **Symptôme** : les arbres ne réagissent à aucun vent. Le feuillage ne bouge qu'en Ultra, avec une amplitude fixe ; l'herbe ondule avec ses propres constantes ; la voiture ne subit aucun vent.
- **Besoin** : un vent unique issu de la météo, qui anime la végétation des deux clients selon sa force et sa direction et agit sur l'aérodynamique.
- **Réussi si** : scénarios `vent :` verts (modèle, physique, publication) ; air calme identique au bit ; essai en jeu sur Sebring, `weather.wind` = Orage puis Calme : arbres penchés sous le vent, rafales qui parcourent les rangées, branches distinctes sur les chênes et palmiers, haies agitées au passage d'une voiture, voiture poussée en ligne droite ; chaque effet se coupe depuis le launcher.
- **Réponses de l'utilisateur** : vent déduit de la météo plus option de forçage ; décor **et** voiture ; Godot **et** Unreal ; interrupteurs pour les effets du vent **et** les effets graphiques existants, **tous actifs par défaut**, quel que soit le préréglage ; vent « réaliste modéré » (2 à 5 m/s au sec, 8 à 12 sous forte pluie, 15 à 20 à l'orage) ; solution complète.
- **Hors périmètre** : son du vent, effet sur la pluie et le pare-brise, sillage aérodynamique, végétation couchée au contact, densité de l'air selon la température, calcul de trajectoire IA par vent.

## Faits établis (2026-12-05)

- `AtmosphereSpecs.WindVelocityMps` (ISO 8855 monde, m/s) est figé à la construction du solveur ; `SessionComposer` ne le passe jamais ; les adversaires et les replays l'ignorent. `AerodynamicsModel` en tire la vitesse relative ; seul le corps a un coefficient latéral.
- `WeatherTimeline` n'a pas de vent. `WeatherView` n'en publie pas (`FrameView.CurrentVersion` = 9, `RG_API_VERSION` = 12).
- Godot : `RenderFeature.FoliageWind` = Ultra seul ; `Vegetation.gdshader` balance de 0,15 m ; cartes AC : frémissement seul (`anchor_mode` 0) ; herbe : `GrassBlades.gdshader` constante ; imposteurs immobiles ; `CloudField` : 6 m/s, azimut 45°.
- Modèles : aucun attribut de branche ou de feuille ; `hd_tree` (chênes, pin) et `hd_palm` (palmiers) ; `scrub` et `saw_palmetto` par l'ancien générateur.
- Unreal : vent codé en dur dans `rg_ground_materials.py` (3 cm) et `rg_grass.py` ; HISM coupe le WPO à 60 m ; aucun contrôle de végétation.
- Aucun interrupteur de rendu au catalogue ; le launcher construit ses menus depuis le catalogue.

## Option retenue

Option 2, complète, en incréments essayables : vent hôte et physique, interrupteurs, Godot procédural (A), branches et feuilles par attributs de modèle (B), souffle des voitures, puis Unreal.

Écartées : option 1 (procédural seul : branches rigides) ; option 3 (turbulence spectrale et réponse modale par branche, d'après T. Sousa, *GPU Gems 3*, chap. 16, et Habel et al., 2009 : plus de 20 prompts, gain peu visible en course). Écartées aussi : animation cuite en texture, simulation de ressorts par branche.

## Choix de conception

- Fréquences d'oscillation **constantes** (fréquence propre d'un arbre), seule l'amplitude suit le vent : `TIME` suffit, les vecteurs de mouvement restent justes, aucune phase à intégrer.
- Rafales : composante temporelle déterministe (physique et rendu) plus bruit spatial défilant (rendu seul).
- Un attribut absent (`UV2` nul) retombe sur le mouvement A.
- Les interrupteurs sont un masque d'effets **désactivés** : un effet ajouté plus tard est actif par défaut.
- Sans `WindSettings` (replays anciens, scénarios, IA hors ligne), aucun vent : identique au bit.

## Pré-mortem

| « Décevant parce que… » | Parade |
|---|---|
| rien ne se voit au sec (2 m/s) | options Fort et Orage ; essais en Orage |
| le jeu rame : SDFGI et familles de surfaces (réservés à Ultra) deviennent actifs en Haut | interrupteurs ; prompt 06 le signale ; images/s relevées à l'essai final |
| feuillage qui traîne (FSR2) | fréquences constantes sur `TIME` ; essai du prompt 07 |
| l'IA sort de piste par orage | scénario de tour complet au prompt 04 |
| cartes AC déformées ou décollées | ancrage par composante connexe, prompt 08 |
| conflit avec le plan 61 (washingtonia, `hd_palm`) | prompt 09 : fusionner `main` d'abord si le plan 61 y est |
| Unreal perd `UV2` à l'import | contrôle explicite au prompt 13 |

## Conséquences acceptées

Vent sur la voiture actif par défaut : conduite, FFB et chronos varient avec la météo. Préréglage Bas : tous les effets actifs tant que l'utilisateur ne les coupe pas.
