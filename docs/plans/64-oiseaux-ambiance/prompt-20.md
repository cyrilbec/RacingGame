# Prompt 20 — Finalisation et essai en jeu

Modèle : Haiku, thinking low

- Aucune fonctionnalité nouvelle. Docs : `docs/ARCHITECTURE.md` (« Threads » inchangés, « Chemins de présentation » : `BirdPublisher` dans la liste des publieurs, oiseaux dans la scène statique ; « Modules » : `Frontend` lit `wildlife.json`), README de `Host`, `Session`, `content/stages` (`wildlife.json`), `Client.Godot/Track`, `docs/contrat-client.md` (`rg_host_birds`, objet `birds`), `docs/portage-moteur.md`, README du launcher si les options y sont listées.
- Validation : suite headless complète, banc (`--bench`, machine au repos), `./tools/verify-quick.ps1` complet depuis la racine (`-ImportAssets` si besoin). Correction délicate : sous-agent `sonnet`.
- Archiver le plan (`docs/plans/README.md`), puis demander l'essai en jeu : les cinq circuits, Godot et Unreal (après `tools/unreal/prepare.ps1`), « Oiseaux » Normal, Peu, Aucun.
- Critère de sortie : contrôles verts, docs à jour, plan archivé, liste des essais restants.
