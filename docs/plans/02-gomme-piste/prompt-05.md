# Prompt 05 — Rendu des traces de glisse

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-session.md](contrat-session.md).

**But.** Rubans noirs réalistes par roue, persistants pendant la session.

**Fichiers.** Nouveaux : `src/RacingGame.Client/Track/SkidMarkRenderer.cs`, `SkidMark.gdshader`, `tools/verify_skidmarks.gd`. Modifiés : `src/RacingGame.Client/RacingGameRoot.cs` (création, `ConfigureSkidMarks`, vidage de la file dans `_Process`), `tools/verify.ps1` (ligne `Invoke-GodotTest 'skidmarks-test' 'verify_skidmarks.gd' @('--skidmarks')`).

**Travail.**
1. Vider `SkidMarkQueue` à chaque image ; convertir avec `CoordinateConverter`.
2. Maillage en anneau : 16 morceaux `MeshInstance3D` de 2 048 quads ; seul le morceau courant est reconstruit ; les plus anciens sont recyclés (capacité totale 32 768 segments). Quad entre deux échantillons d'un même ruban, largeur `WidthMeters`, posé à `+0,01 m` le long de la normale (`+0,02 m` sur vibreur).
3. Shader : transparent, `depth_draw_never`, albédo quasi noir, alpha = intensité × motif de sculpture (3 bandes longitudinales légères), extrémités adoucies, rugosité légèrement plus faible que l'asphalte. Atténuation au-delà de 150 m de la caméra.
4. Remise à zéro seulement au changement de circuit (pas au reset d'essai).

**Vérification.** `verify_skidmarks.gd` : charge Imola, injecte une série d'échantillons synthétiques (ruban continu + ruban haché), vérifie le nombre de quads, l'absence d'erreur, et enregistre une capture dans `artifacts/gomme-piste/skidmarks.png`. Lancer uniquement ce script avec Godot (`Godot_exe/Godot_v4.7.2-stable_mono_win64_console.exe`, cf. `CLAUDE.md`), pas toute la validation.

**Doc.** `src/RacingGame.Client` : README du dossier `Track` ou section du README client ; signaler l'essai en jeu restant (freinage bloqué, ABS, dérive, vibreur).

---
