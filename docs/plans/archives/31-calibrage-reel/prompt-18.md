# Prompt 18 — Retour de force

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-procedure.md](contrat-procedure.md), [contrat-limite.md](contrat-limite.md), [contrat-journal.md](contrat-journal.md).

- Objectif et périmètre : vérifier que le couple envoyé au volant reste fidèle après le recalage. Résultat attendu : F1-F3 dans leurs bandes, pas de saturation sur un tour d'Imola au réglage par défaut d'une base de 12 N·m, allègement du volant (L8, L9) transmis sans être écrasé. Comportements touchés : couple de colonne et chaîne de retour de force des trois voitures. Physique pure : aucun effet ajouté.
- Fichiers de départ :
  - `docs/force-feedback.md` (titres par grep, puis sections sur l'échelle de couple et la chaîne de traitement).
  - `src/RacingGame.Physics/VehicleSimulator.Steering.cs` (couple de colonne), `src/RacingGame.ForceFeedback/ForceFeedbackProcessor.cs`, `src/RacingGame.Session/SteeringTorqueSample.cs`.
  - `src/RacingGame.Physics.Headless/FfbPhysicsScenarios.cs`, `FfbPurityScenarios.cs`, `FfbProcessingScenarios.cs`, `FfbRateScenarios.cs`.
  - `vehicle.json` des trois voitures : `physics.steering`.
  - Journal : lignes renvoyées à ce prompt par le prompt 11.
- À faire :
  1. Mesurer par voiture : couple de colonne à 1 g latéral sur R 80 m (F1), couple maximal de l'essai L8 (F2), maximum et 99e centile du couple sur un tour lancé du pilote à Imola (F3). Ajouter ces mesures au banc de limite (`VehicleLimit` ou méthode voisine) et au contrôle `banc de limite : <id>`.
  2. Comparer aux cibles `ffb` (couple réel à la colonne, assistance comprise, relevé au prompt 04). Écart : corriger à la source physique (démultiplication, chasse, déport, assistance de direction du manifeste), pas par un gain.
  3. Chaîne de sortie : avec l'échelle par défaut, le 99e centile du tour ne sature pas 12 N·m et le couple à 1 g dépasse 25 % de la pleine échelle ; sinon proposer la valeur d'échelle par défaut par voiture et l'appliquer si elle est une donnée de manifeste.
  4. Rapport L9 mesuré sur le couple de colonne et sur le couple après traitement, sans filtre de l'essai : écart inférieur à 0,05 (le traitement n'efface pas l'allègement).
  5. Contrôles `Ffb*` en `ECART` : pour chacun, écart dû au recalage (attendu) ou régression de la chaîne (à corriger ici).
- Fréquences du retour de force : impératives, aucune tolérance de cadence n'est élargie.
- Ne pas modifier `targets/*.json` ni les contrôles `Run`.
- Scénarios d'itération : fragments à relever par `Select-String` sur les libellés `Run("…` de `Program.cs` contenant « FFB », « retour de force » ou « volant », plus `banc de limite` ; fin de prompt : headless complet (`AGENTS.md`), conditions de fin du contrat.
- Critère de sortie : F1-F3 bloquantes dans leur bande ou écart au journal ; points 3 et 4 tenus pour les trois voitures ; 0 `FAIL` ; liste des essais matériels restants (base Moza R12) écrite au journal, section « Essais en jeu », pour la finalisation.
