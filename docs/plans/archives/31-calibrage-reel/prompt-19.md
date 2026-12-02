# Prompt 19 — Fermeture du chantier

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-tests.md](contrat-tests.md), [contrat-cibles.md](contrat-cibles.md), [contrat-journal.md](contrat-journal.md).

- Objectif et périmètre : rendre tous les contrôles bloquants à nouveau. À la fin, le marqueur de chantier est supprimé et la suite headless passe sans `FAIL`, avec des contrôles qui gardent le réalisme (cibles sourcées) et non l'état du modèle. Aucun recalage de voiture ici, sauf correction d'un écart résiduel court ; aucune fonctionnalité.
- Fichiers de départ :
  - `artifacts/verification/ecarts.txt` après un `./tools/verify-quick.ps1 -HeadlessOnly` lancé en début de prompt.
  - `docs/plans/31-calibrage-reel/tri-controles.md` (colonne « Issue » à remplir).
  - Journal : sections « Cibles contestées » et « Écarts restants et renvois ».
  - `src/RacingGame.Physics.Headless/Program.cs` (`RunTuned`), `targets/*.json`, `fingerprints/chantier-calibrage.marker`.
  - `tools/verify_*.gd` : contrôles Godot par véhicule, pour l'étape 5.
- À faire, dans cet ordre :
  1. Cibles contestées : pour chacune, recherche web d'une source de plus ; soit la cible est confirmée (l'écart devient un travail de l'étape 3), soit elle est corrigée avec sa source, soit elle redescend en `estimate`. Jamais d'élargissement sans source.
  2. Chaque `ECART` reçoit une des quatre issues du contrat (atteint, rattaché, réexprimé, supprimé), inscrite dans `tri-controles.md`. Préférer « réexprimé » : un contrôle qui dérive sa valeur attendue du manifeste (par exemple vitesse de pointe attendue = f(puissance, SCx) à 3 % près) ne cassera plus au prochain réglage.
  3. Écart résiduel d'une cible bloquante : reprendre l'étape de la procédure concernée si la correction tient en moins de six mesures ; sinon la cible reste hors bande, le contrôle reste bloquant et le prompt rend `Bloqué (échec : cible <id> <voiture> non atteinte, mesure …)`.
  4. Artefacts appris ou de référence : régénérer selon « Commandes de régénération » (empreintes, carte de gomme, autres), supprimer les `_scales.txt` périmés.
  5. Contrôles Godot : relever par `Select-String` les littéraux liés à une voiture dans `tools/verify_*.gd` ; les traiter par la même règle (rattachés aux cibles ou réexprimés). Ne pas lancer Godot ici (prompt 21).
  6. Supprimer le marqueur. `RunTuned` reste dans le code (prêt pour un prochain chantier) et vaut alors `Run`.
  7. `docs/regles-agents.md`, « Scénarios et seuils » : trois lignes sur les classes de contrôles et l'ouverture d'un chantier de réglage.
- Scénarios d'itération : `RG_ONLY` sur les libellés traités ; fin de prompt : headless complet (`AGENTS.md`), marqueur absent.
- Critère de sortie : marqueur absent ; headless complet 0 `FAIL` ; aucune ligne `ECART` ; `tri-controles.md` sans issue vide ; nombre de contrôles par issue dans le compte rendu.
