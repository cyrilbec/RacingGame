# Chantier « calibrage-reel » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-12-01)

- **Symptôme** : limite d'adhérence peu lisible au volant (le décrochage arrive sans prévenir ou ne se rattrape pas) ; pas d'autre symptôme précis, l'utilisateur demande un audit complet des trois voitures. En parallèle, chaque retouche d'un paramètre casse des contrôles chiffrés qu'il faut rouvrir un par un.
- **Réussi si** : (mesurable) toutes les cibles `sourced`, `derived` et `validated` des trois voitures sont dans leur bande, mode chantier fermé, `./tools/verify-quick.ps1` complet sans échec ; (en jeu) GT3 R à Imola, pneus slick chauds : à Tosa, Piratella et Rivazza le volant s'allège avant la perte d'adhérence, et une dérive arrière provoquée à la remise des gaz se rattrape au contre-braquage.
- **Priorité** : fidélité physique, puis ressenti ; la durée du chantier et le coût CPU ne sont pas des contraintes (« tous les droits »), dans la limite des règles d'architecture.
- **Périmètre** : sec, mouillé et pluie, retour de force, circuit d'Imola, aides électroniques ; les trois voitures (`2024_porsche_992_gt3_r`, `mercedes_amg_gt3`, `porsche_992_gt3_cup`).
- **Référence de vérité** : données réelles publiées (constructeur, homologation, BoP, télémétrie, temps au tour). Les simulateurs ne sont pas une source.
- **Hors périmètre** : nouveau circuit, nouvelle voiture, audio, rendu, modèle de dégâts.

## Faits établis (2026-12-01)

- Les tests sont les ~300 appels `Run("libellé", …)` de `src/RacingGame.Physics.Headless/Program.cs` (`Run` l.733) ; aucun projet xUnit. Aucun état « attendu en échec » : une validation complète exécute tout.
- Le plan 20 a déjà posé des bandes (`CalibrationTargets.cs`, `docs/calibration-references.md`), mais presque toutes sont marquées « est. » : la recherche web était indisponible. Les derniers commits de `main` ont élargi des bandes aux valeurs mesurées : les contrôles suivent le modèle au lieu du réel.
- Les bandes de la Mercedes sont en dur dans `Program.cs` (`PerformanceBands`, l.417).
- Outils existants : banc `--calibrate` (`CalibrationScenarios`), `HandlingBench` (ISO 4138, ISO 7401), `LapDriver` (`--stage … --lap …`, QSS), `tools/tire_sheet.py`. Absents : mesure de la forme de courbe du pneu, du couple au volant en fonction de a_y, de la progressivité du décrochage.
- Pneu : modèle à brosses (`BrushTireModel`, `BrushForce`, `TrailShape`), pas de Pacejka. Un seul circuit : `imola_2024`.
- Méthode de calibrage déjà écrite et bonne : `docs/vehicle-calibration.md` (ne pas caler sur le chrono, un levier à la fois, plages réelles, séparer la voiture du pilote). Le plan l'applique, il ne la réinvente pas.

## Options étudiées

| Option | Verdict |
|---|---|
| Seuils libres : chaque prompt modifie les seuils qu'il casse | Écartée : c'est l'état actuel ; les seuils dérivent vers le modèle et ne gardent plus le réalisme. |
| Purger les contrôles chiffrés, calibrer, réécrire à la fin | Écartée : aucun garde-fou pendant le chantier, et la réécriture finale recopierait les valeurs mesurées. |
| **Cibles en données et mode chantier** (retenue par l'utilisateur) | Trois classes de contrôles ; les cibles sortent du C# vers un fichier par voiture, sourcé ; pendant le plan les contrôles de réglage rapportent `ECART` sans bloquer ; ils redeviennent bloquants au prompt 19. |

Référence du domaine pour l'ordre de calibrage : Milliken et Milliken, Race Car Vehicle Dynamics (équilibre, gradient de sous-virage, diagramme g-g) ; Pacejka, Tire and Vehicle Dynamics (forme des courbes, chasse pneumatique) ; ISO 4138 (cercle stabilisé), ISO 7401 (transitoire), ISO 19364 (validation d'un modèle de véhicule en virage stabilisé). Ordre : du mesurable vers l'incertain (masses, ligne droite, pneu, grip puis appui, équilibre et transitoire, freinage), circuit en recoupement.

## Décisions

- 2026-12-01 : confiance d'une cible à quatre niveaux (`sourced`, `derived`, `validated`, `estimate`). Une cible `estimate` n'est jamais bloquante ni objet d'ajustement : c'est la leçon du plan 20.
- 2026-12-01 : les cibles de limite (L1 à L12) n'ont pas de source publique sûre ; elles partent en `estimate`, servent de repère au prompt 09 et deviennent `validated` par l'essai en jeu du prompt 11. C'est le seul endroit où le ressenti de l'utilisateur fait foi.
- 2026-12-01 : droit de modifier le solveur, mais seulement sur preuve (cible inatteignable aux deux bornes de la plage réelle du levier), en physique pure, et derrière un bloc de manifeste facultatif dont l'absence redonne l'ancien comportement : les voitures pas encore recalées ne bougent pas.
- 2026-12-01 : exception assumée au critère « identique au bit » : les manifestes livrés changent, les empreintes sont régénérées à chaque prompt.
- 2026-12-01 : mode chantier porté par un fichier marqueur commité plutôt qu'une variable d'environnement : un sous-agent ne peut pas l'oublier, et la validation complète le refuse hors chantier.
- 2026-12-01 : l'index est limité à 4 096 octets pour 21 prompts : les acquis détaillés vont dans `contrat-journal.md`, que les prompts complètent ; l'index ne reçoit qu'une ligne courte par prompt.
- 2026-12-01 : une cible contestée ne bloque pas : elle est notée au journal avec ses faits et arbitrée au prompt 19.

## Pré-mortem (plan fini, résultat décevant : pourquoi ?)

| Cause | Parade |
|---|---|
| Cibles inventées, voiture calée sur des chiffres faux | Prompts 04 et 05 : recherche web, source par cible ; sans outil de recherche, `Bloqué`, jamais d'invention. |
| Chiffres bons, volant toujours illisible | Banc de limite (06), prompt 09 sur la forme de courbe, essai en jeu dès le prompt 11, avant les deux autres voitures. |
| Le mode chantier cache une vraie régression | Règle de tri écrite (contrat-tests), liste des écarts à chaque validation, tout nouvel écart diagnostiqué, revue au prompt 20. |
| Marqueur oublié sur `main` | Prompt 19 le supprime ; la validation complète échoue s'il est présent. |
| Voiture calée sur le chrono | Règle 4 de la procédure : le tour est un recoupement, un QSS hors bande renvoie à l'essai isolé ou au circuit. |
| Retour de force faussé par le nouveau pneu | Prompt 18, essais matériels listés à la finalisation. |
| Circuit faux qui fausse les chronos | Prompt 16 : longueur, dénivelé, vitesses mini réelles par virage. |

## Suite possible

- Deuxième circuit de profil opposé pour séparer moteur et appui (limite notée dans `docs/vehicle-calibration.md`).
