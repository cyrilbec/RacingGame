# Prompt 16 — Finalisation

Modèle : Haiku, thinking low

- Objectif : documentation, validation complète, archivage.
- Documentation : `docs/ARCHITECTURE.md` (option `simulation.tracksidePhysics`, genre `Debris`), README du générateur dans `tools/content/trackside/` s'il existe (classification, `--families mobile`, profil `sign-panel`), README du client Unreal (objets mobiles).
- Validation : suite headless complète, puis `./tools/verify-quick.ps1` complet (`-Client all`) ; banc 2 000 Hz sur chaque circuit doté d'un manifeste (`--stage`), `AVERT` signalé et confirmé au repos. Une correction de code délicate : sous-agent `sonnet` demandé explicitement.
- Archivage : procédure de `docs/plans/README.md`, « Fin de prompt et fin de plan ».
- Critère de sortie : tout vert, plan archivé. Essai en jeu à demander, Godot et Unreal, sur les 4 circuits : plot projeté (voiture peu ralentie), panneau intact à basse vitesse puis cassé avec éclats à haute vitesse, poteau ou mur dur sans casse, objets remis en place au redémarrage, option coupée = plus aucun objet mobile.
