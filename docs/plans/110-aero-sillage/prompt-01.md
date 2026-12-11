# Prompt 01 — Écrire les scénarios aéro

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-sillage.md](contrat-sillage.md), [contrat-vol-vent.md](contrat-vol-vent.md), [contrat-calibrage-aero.md](contrat-calibrage-aero.md).

- Objectif : écrire les scénarios headless de tous les cas numériques des trois contrats, avec leurs valeurs et tolérances, avant le code. Ils échouent tant que le code manque ; noter la cause attendue de chaque échec.
- Scénarios : champ de sillage (tableau, combinaison, bornes x ≤ 0 et x > 150 m) ; facteur d’élément `s_e` = 4 ; partage avant/arrière d’une carte ; air libre identique au bit près en solo ; grille de deux voitures déterministe en série et en parallèle ; 0 allocation par pas avec 32 voitures ; écoulement transversal (563,5 N, vitesse limite 47,573 m/s, symétrie 0°/180°) ; vent advecté (origine, 50 m en aval) ; roue libre A1 sur un véhicule de test à `SCx` connu.
- Fichiers de départ : `src/RacingGame.Physics.Headless/AeroScenarios.cs` (`AeroWake` ~40, ~138), `WindScenarios.cs` (`VerifyModel` ~9), `ParallelismeScenarios.cs`, `Program.cs` (`RunAero` ~726). Nouveau fichier `AeroWakeScenarios.cs` pour le sillage.
- Libellés commençant par « aérodynamique : sillage », « aérodynamique : vol », « vent : advection » et « aérodynamique : roue libre ».
- Scénarios d’itération : `RG_ONLY=aérodynamique|vent` ; les scénarios aéro et vent existants doivent rester verts.
- Critère de sortie : liste des fichiers et libellés, nouveaux scénarios en échec pour la cause attendue, anciens verts.
