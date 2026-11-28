# Prompt 05 — Documentation, validation complète et archivage

Modèle : Haiku, thinking low

- Relire les sections touchées par les prompts 01 à 04 et corriger les mentions restantes de « 400 Hz par défaut » et d'un « FFB à la fréquence des lots » : remarques de `SimulationRate`, commentaire d'en-tête de `VehicleSimulator`, `docs/force-feedback.md`, `src/RacingGame.Physics/README.md`.
- Lancer `./tools/verify-quick.ps1` complet depuis la racine (`-ImportAssets` si besoin). Si Godot est indisponible, lancer `-HeadlessOnly` et le dire. Échec : vérifier s'il est préexistant (`git stash`) et le signaler sans le corriger ; sinon le corriger, avec un sous-agent `sonnet` si le code est délicat.
- Passer ce prompt à `Fait`, déplacer le dossier du plan avec `git mv` vers `docs/plans/archives/10-frequence-ffb/` et corriger les liens, puis commit.
- Demander l'essai en jeu sur la Moza R12 V2, circuit Porsche. Supprimer d'abord `[simulation] frequency_hz` de `user://simulation.cfg`, ou choisir 2 000 Hz, car un fichier existant garde sa valeur. Points à tester :
  - physique à 2 000 Hz et FFB à 1 000 Hz : hub F8 à 2 000 pas/s, « FFB envoyé 1 000 Hz », 0 pas sauté, pas de lot abandonné ;
  - FFB à 360 Hz contre 1 000 Hz : ressenti des vibreurs et du plat de pneu, absence de grain ou de battement ;
  - options conservées après redémarrage.
