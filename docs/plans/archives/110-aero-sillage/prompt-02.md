# Prompt 02 — Calculer le champ de sillage

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-sillage.md](contrat-sillage.md).

- Objectif : écrire la fonction pure du champ de sillage et `AeroWakeSettings` dans `RacingGame.Physics` (nouveau fichier `Simulation/AeroWakeField.cs`), sans brancher le solveur ni la session.
- Entrées : états des meneurs (position, vitesse air, `A`, `SCx`), point d’échantillonnage, réglages ; sortie : déficit combiné. Aucune allocation, aucune dépendance à l’ordre autre que l’indice.
- Fichiers de départ : `src/RacingGame.Physics/Contracts/AeroSpecs.cs` (`AeroWake` ~15, `AeroValidation`).
- Ne pas modifier les scénarios du Prompt 01 ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d’itération : `RG_ONLY=aérodynamique : sillage`.
- Critère de sortie : cas numériques du champ verts ; les scénarios solveur et session restent en échec attendu.
