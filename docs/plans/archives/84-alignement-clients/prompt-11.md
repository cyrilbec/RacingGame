# Prompt 11 — Finalisation

Modèle : Haiku, thinking low

Contrats à lire : [contrat-registre-clients.md](contrat-registre-clients.md).

- Objectif : finalisation seule (`AGENTS.md`, « Validation » ; `docs/plans/README.md`, « Fin de prompt et fin de plan »).
- Vérifier : tables `NotRead`, `Derogation` vides pour tous les clients ; aucune occurrence de `SetWeatherBase`, `SetTelemetryVisible`, `person_`, `flag_pole` dans `src/clients`.
- Docs : `docs/ARCHITECTURE.md` (« Frontière client » : registre, couverture, relevé exclu) ; `docs/contrat-client.md` (« Ajouter un moteur » : entrée du registre et lecteur ; vue 16) ; `docs/replay.md` ; READMEs des deux clients s'ils citent les éléments retirés.
- Validation : suite headless complète, puis `./tools/verify-quick.ps1 -Client all` depuis la racine (`-ImportAssets` si besoin). Correction délicate : sous-agent `sonnet`.
- Puis archivage du plan (`git mv` vers `docs/plans/archives/`) et commit.
- Critère de sortie : tout est vert (Unreal absent : `AVERT` signalé). Liste des essais en jeu pour l'utilisateur, dans les deux moteurs, après `./tools/unreal/prepare.ps1` : caméra libre, ciel couvert, panneau de télémétrie, personnages et drapeaux ; rendu d'un rejeu par `tools/godot/render-replay.ps1`.
