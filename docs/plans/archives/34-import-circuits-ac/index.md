# Chantier « import-circuits-ac » — index

Orchestrateur : Haiku, thinking low

Objectif : une commande unique convertit un mod de circuit Assetto Corsa en package complet (comme Imola, cartes de gomme et de drainage comprises), avec tests, rapport d'audit et guide ; Sebring (layout `raceday`, textures en pleine définition) est livré avec. Branche `feature/import-ac-tracks`.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 34-import-circuits-ac

## Règles communes

- Mod de test : `C:\Projets\RacingGame-ressources\ac_tracks\rt_sebring` (lecture seule, ne jamais le copier dans `src/`). Les KN5 sont énormes : ne jamais les ouvrir ni les lister autrement que par l'outil.
- Aucun `.glb`, `.png`, `.jpg` de circuit importé dans un commit.
- Validation, exception : les prompts 02 et 04 qui ne touchent que `tools/assetto_corsa/*.py` se valident par les tests unittest de l'outil ; les autres suivent `AGENTS.md`. Godot complet au dernier prompt seulement (le prompt 01 fait un import Godot ciblé de mesure).

## Contrats figés

- [contrat-fixture.md](contrat-fixture.md) : mini-mod AC synthétique et tests unittest avec valeurs attendues.
- [contrat-rapport.md](contrat-rapport.md) : option `--report` (JSON) et textes des avertissements.
- [contrat-commande.md](contrat-commande.md) : rangement des textures hors git et script `import-ac-track.ps1`.

## Acquis

- Prompt 01 : Sebring raceday 44 s, RAM 2,05 Gio, textures d'origine. Gomme : « Tour IA invalide : spin » (RubberBaselineTool.cs:106) → prompt 04.
- Prompt 02 : 11 tests ; 5 passent, 6 échouent comme prévu (`--report`, avertissements). Défaut pour 03 : point-to-point ajoute 2 passages de repli.
- Prompt 03 : `--report`, avertissements, `checkpointsMeters == []` ; 11 tests unittest et headless verts.
- Prompt 04 : aucun défaut de l'outil ; gomme Sebring hors outil (tour IA en spin) → `-SkipMaps` au prompt 07.
- Prompt 06 : `import-ac-track.ps1` en place ; essai mini-mod code 0 ; refus sans `-Force` code 1. Cartes et Godot pas encore essayés (prompt 07).
- Prompt 08 : guide `docs/import-circuit-assetto-corsa.md` ; liens et tailles Sebring à jour. Validation headless non faite (demande de l'utilisateur).
- Prompt 07 : Sebring importé (route 5843 m, 1 avertissement, GLB 803 Mio, terrain 16 Mio, import 64 s). Gomme corrigée (marge au mur du tour de référence, `RacingLine.Constant`).
- Prompt 05 : textures hors git (`.gitignore`, `sync-assets.ps1`) ; `CATALOGUE.md` régénéré ; headless vert. Timing « boucle pilote » sous charge, passe seul.

## Prompts

- [Prompt 01 — Mesure de l'outil actuel sur Sebring](prompt-01.md) — Fait
- [Prompt 02 — Mini-mod synthétique et tests de l'import](prompt-02.md) — Fait
- [Prompt 03 — Rapport, avertissements et instances dans l'outil](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Correctifs de l'import relevés sur Sebring](prompt-04.md) — Fait — dépend de 01, 03
- [Prompt 05 — Rangement des textures de circuit hors git](prompt-05.md) — Fait
- [Prompt 06 — Commande unique d'import](prompt-06.md) — Fait — dépend de 03, 05
- [Prompt 07 — Conversion de Sebring](prompt-07.md) — Fait — dépend de 01, 04, 06 — essai en jeu
- [Prompt 08 — Documentation de l'import AC](prompt-08.md) — Fait — dépend de 07
- [Prompt 09 — Finalisation](prompt-09.md) — À faire — dépend de 08 — essai en jeu
