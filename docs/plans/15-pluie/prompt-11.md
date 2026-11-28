# Prompt 11 — IA et cohérence du retour de force

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-eau.md](contrat-eau.md).

**But.** Le pilote IA adapte ses vitesses à l'eau de la piste ; le retour de force mouillé reste cohérent avec les mesures existantes.

**Fichiers.** `src/RacingGame.AI/SpeedProfile.cs`, `LapSimulation.cs` (ou l'endroit où le profil de vitesse lit l'adhérence, par grep), l'hôte du pilote IA en session (`src/RacingGame.Session/Driving/`). Nouveau : `src/RacingGame.Physics.Headless/WetAiScenarios.cs`. Existants à garder verts : `FfbDirectDriveScenarios`, `AiDriverScenarios`, `OptimalLapScenarios`.

**Travail.**
1. Facteur d'adhérence par station : moyenne de `(1 − w) + w · ratio_mouillé` sur ± 1 m autour de la trajectoire de l'IA, `ratio_mouillé` tiré du profil mouillé du composé monté. Recalcul toutes les 5 s de temps simulé, hors du pas du solveur, tableau préalloué ; prise en compte de l'aquaplanage (vitesse plafonnée à 0,9 · `v_on` sur les cellules de plus de 1 mm).
2. Sans eau : profil identique au bit près.
3. Retour de force : aucune modification attendue. Ajouter seulement le scénario de cohérence ci-dessous ; si l'écart dépasse le seuil, le signaler sans retoucher les réglages.

**Scénarios (`WetAiScenarios.cs`).**
- Imola, Porsche slick, I 50 à l'équilibre : tour de l'IA sans sortie de piste, entre 8 % et 25 % plus lent que sur le sec ; avec pneus pluie, plus rapide qu'en slick.
- Imola sec : temps au tour identique à l'actuel.
- Retour de force, rayon constant mouillé : couple établi avec 2 mm d'eau uniforme à ± 5 % de la même mesure sur `TarmacWet`.

**Sortie.** scénarios ciblés verts (`RG_ONLY`). Doc : `src/RacingGame.AI/README.md` (adhérence variable), `docs/force-feedback.md` (ligne de cohérence mouillé).

**Hors périmètre.** Trajectoire « pluie » différente de la trajectoire sèche.
