# Prompt 05 — Références AMG et Cup

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-cibles.md](contrat-cibles.md).

- Objectif et périmètre : même travail que le prompt 04, pour la Mercedes-AMG GT3 (évolution 2020) et la Porsche 911 GT3 Cup (992). Recherche web obligatoire. Données et documentation seulement : ni code, ni manifeste.
- Outil de recherche web indisponible : `Bloqué (information manquante : recherche web indisponible)`. Ne rien inventer, ni valeur ni URL.
- Fichiers de départ : `src/RacingGame.Physics.Headless/targets/mercedes_amg_gt3.json` et `porsche_992_gt3_cup.json` ; `targets/2024_porsche_992_gt3_r.json` (modèle : mêmes identifiants, mêmes groupes) ; `SPECIFICATIONS.md` des deux voitures sous `src/RacingGame.Client/vehicles/` (titres par grep, puis « Sources » et « Valeurs : réel contre mod »).
- À chercher, par voiture, avec au moins deux sources indépendantes quand elles existent :
  1. Voiture : masse (homologation, BoP 2024 pour l'AMG ; masse réglementaire Carrera Cup pour la Cup), puissance et couple, régime maxi, rapports de boîte et de pont, empattement, voies, répartition des masses, réservoir, pneus (dimensions, pressions, manufacturier), freins, appui et traînée publiés.
  2. Aides : relever pour chaque voiture ce qui est réellement monté et autorisé en course (ABS, antipatinage, niveaux réglables) ; ne rien supposer pour la Cup. Noter le résultat dans `SPECIFICATIONS.md`.
  3. Performances : 0-100, 0-200, 100-200 km/h, vitesse de pointe, décélération et accélération latérale en télémétrie, distance 200-0.
  4. Imola : pole et meilleurs tours (GTWC pour l'AMG, Carrera Cup pour la Cup), vitesses de pointe et vitesses mini par virage si publiées. À défaut, rapport de temps avec la GT3 R sur un même meeting (`derived`, calcul dans `note`).
- À écrire :
  - les deux fichiers de cibles, avec les mêmes groupes et identifiants que la GT3 R ; cibles communes de pneu (L1-L7) reprises de la GT3 R avec leur confiance, sauf donnée propre au pneu de la voiture ; L8-L12 en `estimate` aux bandes de la GT3 R ;
  - les bandes de la Cup ne sont plus déduites de celles de la GT3 par les facteurs 0,86 et 0,83 quand une donnée directe existe ; sinon le calcul reste, écrit dans `note`, confiance `derived` seulement si ses entrées sont `sourced` ;
  - `SPECIFICATIONS.md` de chaque voiture : « Sources » et colonne « réel ».
- Scénarios d'itération : `RG_ONLY="cibles"` ; fin de prompt : headless complet (`AGENTS.md`).
- Critère de sortie : 0 `FAIL` ; chaque cible `sourced` cite une source consultée pendant ce prompt ; les trois fichiers ont les mêmes identifiants pour les groupes communs.
- Acquis proposés : cibles par confiance, `ECARTS`.
