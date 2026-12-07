# Prompt 11 — Finalisation

Modèle : Haiku, thinking low

Contrats à lire : [contrat-reglages-82.md](contrat-reglages-82.md).

- Objectif : documentation, validation complète, banc, archivage. Aucune fonctionnalité nouvelle ; une correction de code délicate est confiée à un sous-agent `sonnet`, demandé explicitement.
- Documentation (lignes ciblées, pas de réécriture) :
  - `src/clients/RacingGame.Client.Unreal/README.md` : ligne des particules (l.32-33, parts des bassins) et ligne l.15 (« pas de Niagara ») → Niagara `NS_RgParticles`, voie de production et d'alimentation (Acquis 01 et 06), repli éventuel.
  - `src/RacingGame.Host/README.md` : `ParticlePublisher`, `ParticleLooks`, `rg_host_particle_spawns`, `rg_host_particle_looks`.
  - `tools/README.md` : ligne `verify_tire_emissions.gd` (l.104) si ses attentes ont changé ; `rg_niagara.py` ou le commandlet.
  - Réglages pour le plan 82 : vérifier que chaque « Point d'application » de `contrat-reglages-82.md` existe encore sous ce nom (corriger le contrat sinon) ; il part avec l'archive : citer son chemin d'archive dans le compte rendu, pour le plan 82.
- Validation, depuis la racine du worktree : suite headless complète ; `./tools/verify-quick.ps1 -Client all` (Godot et Unreal ; `-ImportAssets` si des ressources restent à importer) ; banc (`--bench`, un contrôle à la fois, `AGENTS.md`) : l'hôte a changé, un `AVERT` de cadence se signale.
- Archivage : `git mv docs/plans/archives/81-particules-natives docs/plans/archives/`, liens corrigés, `python -I tools/check_plans.py`, commit.
- Critère de sortie : tout vert (ou `AVERT` du banc signalé), plan archivé. Essais en jeu à lister pour l'utilisateur, Godot puis Unreal (`./tools/unreal/prepare.ps1` d'abord, sans rien d'absent) : burnout bitume ; sortie gravier, sable, herbe sèche et boueuse ; flaque sous pluie forte derrière un adversaire ; même allure et même quantité sur les deux moteurs.
