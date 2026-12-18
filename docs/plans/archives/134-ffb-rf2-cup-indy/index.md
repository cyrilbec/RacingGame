# Chantier « FFB physique Cup et IndyCar » — index

Orchestrateur : Haiku, thinking low

Objectif : rapprocher comportement et retour de direction de rFactor 2 avec les seules forces physiques.

## Prompt de lancement

> /launch-plan 134-ffb-rf2-cup-indy

## Règles communes

- Séparer la colonne simulée de la sortie matérielle. Aucun signal artificiel.
- Les données sans référence externe restent des estimations.

## Contrats figés

- [contrat-mesures.md](contrat-mesures.md) — mesures, comparabilité et limites.

## Acquis

- Prompt 01 : `FfbPhysicsScenarios.TextureReport` à 1 000 Hz, R98 Cup 96,088 %, IndyCar 92,715 %, inchangés. Lâcher à 50 km/h de 0,026407 et 0,095062 rad. Avant/après dans `docs/force-feedback.md`. Mesures à 243 km/h indisponibles.
- Prompt 02 : `FfbColumnTests` et `FfbPhysicsScenarios.ColumnReport` sur 24 m à chaud, 1 000 Hz. R98 Cup 96,372 %, IndyCar 92,859 %. Erreur maximale de somme 0,0000066 N·m.
- Prompt 02 : Entre le pic de colonne et R98, la contribution latérale extérieure compense la baisse de Mz de 1,80 N·m sur la Cup et 0,87 N·m sur l’IndyCar. Détails et débraquage dans `docs/force-feedback.md`.
- Prompt 03 : `FfbCupTests.CompareWheelRates` à 0,986 g sur 80,34 m, 37,792° au volant, rapport différentiel 17,053. R98 à chaud 96,372 %.
- Prompt 03 : Les raideurs alternatives modifient R98 de moins de 0,24 point. Ressorts et géométrie conservés faute de relevé rFactor 2 Cup. Mesures dans `content/vehicles/porsche_992_gt3_cup/SPECIFICATIONS.md`.
- Prompt 04 : `FfbIndyTests.CompareCasterAndBalance`, rotule X 1,4991 m. Déficit sous 5,53 kN réduit de 16,5 à 14,1 %, faible charge dans la bande, garde au sol et motricité conservées.
- Prompt 04 : R98 à chaud passe de 92,859 à 94,546 %, allègement moins net à vérifier au volant. L8/L9 standard 0,9292/0,8903. Carte aéro conservée.
- Prompt 05 : `FfbDeliveryTests.PhysicalOutput`, lâcher à 50 km/h Cup 0,02773 rad à 0,19 et IndyCar 0,03651 rad à 0,46.
- Prompt 05 : Seul le vibreur de 7 cm écrête à 12 N·m, Cup 2 ms et IndyCar 3 ms. Aucun pas manqué. Délai matériel et ressenti à valider à la jante selon `docs/force-feedback.md`.
- Prompt 06 : 13/13 tests FFB réussis. R98 à chaud Cup 96,372 %, IndyCar 94,546 %. Écart maximal de somme 0,0000066 N·m sur les configurations livrées.
- Prompt 06 : `ReleasedWheel` plafonne à 237,6 km/h. L8/L9 démarrent sans couvertures. Aucun réglage matériel introduit dans le solveur.
- Prompt 07 : 13 tests FFB réussis, contrôle du plan sans erreur ni avertissement avant et après archivage.
- Prompt 07 : R98 à chaud Cup 96,372 % et IndyCar 94,546 %. Essai à effort égal à la jante et référence rFactor 2 Cup encore nécessaires.

## Prompts

- [Prompt 01 — Mesurer les deux directions](prompt-01.md) — Fait
- [Prompt 02 — Décomposer le couple en virage](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Caler la Cup](prompt-03.md) — Fait — dépend de 02 — essai en jeu
- [Prompt 04 — Caler l’IndyCar](prompt-04.md) — Fait — dépend de 03 — essai en jeu
- [Prompt 05 — Contrôler la restitution](prompt-05.md) — Fait — dépend de 04 — essai en jeu
- [Prompt 06 — Revue](prompt-06.md) — Fait — dépend de 05
- [Prompt 07 — Finalisation](prompt-07.md) — Fait — dépend de 06
