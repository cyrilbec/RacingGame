# Prompt 12 — Finalisation

Modèle : Haiku, thinking low

- Objectif et périmètre : validation complète, grille d'essais en jeu, archivage. Aucune nouvelle fonctionnalité ; une correction de code délicate passe par un sous-agent `sonnet` demandé explicitement.
- Validation : `./tools/verify-quick.ps1` complet depuis la racine (`-ImportAssets` si des ressources restent à importer). En cas d'échec, escalade bornée de `.claude/skills/launch-plan/SKILL.md`.
- Grille d'essais en jeu à rendre à l'utilisateur (Moza R12, Imola, GT3 R, Mercedes puis Cup) :
  - sec, slick : freinage de Tamburello, appui de Rivazza, changement d'appui des Acque Minerali : voiture légèrement sous-vireuse, glissade rattrapable ;
  - 0,5 mm puis 1 mm, pneus pluie : perte d'adhérence progressive, freinages allongés, réponse au volant plus lente ;
  - 2,5 mm : aquaplanage en ligne droite à haute vitesse, retour d'adhérence en ralentissant ;
  - slick sur 1 mm : nettement plus lent et piégeux que le pneu pluie ;
  - Cup (sans ABS ni antipatinage) : nettement moins d'adhérence et d'appui que la GT3 R sur le sec, blocage de roue évitable à la pédale, seuil de blocage bien plus bas sur 1 mm, patinage à la remise des gaz dosable.
- Joindre à la grille les « Estimations non tenues » de `docs/plans/20-calibrage-physique/mesures-finales.md` (à lire avant l'archivage) : ce sont les points à juger en jeu.
- Archivage : `git mv docs/plans/20-calibrage-physique docs/plans/archives/`, corriger les liens qui le citent, `python -I tools/check_plans.py`, commit.
- Critère de sortie : `verify-quick.ps1` complet vert ; grille d'essais dans le compte rendu.
