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

- Prompt 01 : import raceday 44 s, pic RAM 2,05 Gio, GLB 803 Mio, terrain.bin 16 Mio, materials 81 Mio, 38 images ; textures d'origine (`--max-texture 0`) retenues.
- Prompt 01 : headless `--stage sebring` ok ; drainage ok 3 s ; gomme échoue « Tour IA invalide : spin » (RubberBaselineTool.cs:106, 11 s), à traiter au prompt 04 ; Godot import 182 s, 0 erreur.
- Prompt 01 : un avertissement à l'import « repères de route sans surface de contact (hauteur AI utilisée) ».
- Prompt 02 : fixture et 11 tests en place ; passent test_kn5_roundtrip, test_layouts, test_missing_ai, test_walls, test_instances ; échouent test_loop_timing, test_contact_faces, test_report_schema, test_unknown_keys, test_rotation_warning, test_point_to_point (attendu : `--report` absent et avertissements FOO/BAR/ROTATION non écrits).
- Prompt 03 : `--report` (JSON) ajouté à l'outil ; avertissements ROTATION, clés inconnues et maillages écartés ; point-to-point sans porte intermédiaire donne `checkpointsMeters == []`. Les 11 tests unittest passent ; `verify.ps1` les lance après `check_docs`.
- Prompt 03 : `verify-quick -HeadlessOnly` passe (0 FAIL, 360 PASS, journal `artifacts/verification/quick.log`).
- Prompt 05 : règle par chemin `stages/*/materials/*.png|jpg` dans `.gitignore` et `tools/sync-assets.ps1` ; essai ignoré/suivi vérifié.
- Prompt 05 : `CATALOGUE.md` régénéré (étaient périmé) ; `verify-quick -HeadlessOnly` passe. Un contrôle de timing (boucle pilote, 99,51 ms contre 100 ms) a échoué sous charge pendant le lot, passe seul.
- Prompt 02 : défaut de l'outil pour le prompt 03 : `--mode point-to-point` sur l'arc ajoute 2 passages de repli, alors que le contrat attend `checkpointsMeters == []` ; `obstacles.json` : `center` est un dict {x,y,z}, z = haut.

## Prompts

- [Prompt 01 — Mesure de l'outil actuel sur Sebring](prompt-01.md) — Fait
- [Prompt 02 — Mini-mod synthétique et tests de l'import](prompt-02.md) — Fait
- [Prompt 03 — Rapport, avertissements et instances dans l'outil](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Correctifs de l'import relevés sur Sebring](prompt-04.md) — À faire — dépend de 01, 03
- [Prompt 05 — Rangement des textures de circuit hors git](prompt-05.md) — Fait
- [Prompt 06 — Commande unique d'import](prompt-06.md) — À faire — dépend de 03, 05
- [Prompt 07 — Conversion de Sebring](prompt-07.md) — À faire — dépend de 01, 04, 06 — essai en jeu
- [Prompt 08 — Documentation de l'import AC](prompt-08.md) — À faire — dépend de 07
- [Prompt 09 — Finalisation](prompt-09.md) — À faire — dépend de 08 — essai en jeu
