# Prompt 01 — Outil de mesure Unreal et référence avant

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-preuves.md](contrat-preuves.md).

- Objectif : créer `tools/unreal/perf-unreal.ps1` et mesurer Unreal sur le code encore inchangé (référence « avant »). Aucun changement de rendu.
- Fichiers de départ : `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingPerf.cpp` (`RacingPerf::Sample`), `tools/unreal/capture-track-render.ps1` (lancement `-game -windowed -ResX -ResY -session=`, requête de session, `RACINGGAME_USERDATA` temporaire), `src/RacingGame.Host/RenderSettingsFile.cs` (format de `render-settings.json`), `tools/README.md`.
- `RacingPerf::Sample` : ajouter à la ligne `RG_PERF` `cpu_jeu_ms`, `cpu_rendu_ms`, `cpu_rhi_ms` (moyennes sur la fenêtre de `GGameThreadTime`, `GRenderThreadTime`, `GRHIThreadTime`, cycles convertis par `FPlatformTime::ToMilliseconds`). Garder les champs existants : `jeu_ms` et `rendu_ms` y sont des latences Reflex.
- Script : paramètres `-Stage sebring`, `-Vehicle porsche_992_gt3_cup`, `-Quality Haut`, `-Resolution 3440x1440`, `-Seconds 40`, `-Set "nom=valeur|…"` (mêmes noms que `perf-ablation.ps1 -Set`, `render.set.<nom>`), `-Tag`. Il lance `prepare.ps1`, refuse (code 1, message) si `qwinsta` n'affiche pas `>console`, écrit dans un dossier utilisateur temporaire une `render-settings.json` (qualité et réglages imposés) et une requête de session, lance le jeu avec `-abslog=<artifacts/perf-unreal/<tag>.log>` (source des lignes `RG_PERF`) et sans `-rgcapture` (`Sample` est coupé hors ligne) ; la vue cockpit est forcée de façon déterministe par la requête de session (chercher le champ ou l'option existant) ; impossible = `Bloqué (information manquante : vue cockpit non forçable)`, jamais une vue variable.
- Il ignore les deux premières fenêtres de 5 s, puis écrit dans `artifacts/perf-unreal/<tag>.txt` et affiche une ligne `PERF-UNREAL image_ms=… p99_ms=… gpu_ms=… ecran_pct=… cpu_jeu_ms=… cpu_rendu_ms=… cpu_rhi_ms=… vue=cockpit` (médianes des fenêtres), arrête le jeu qu'il a lancé, restaure l'environnement, code 1 sans fenêtre mesurée.
- Ajouter une entrée à `tools/README.md` (paramètres, exigence d'affichage et de session console).
- Mesure : `./tools/unreal/build.ps1` d'abord, puis `./tools/unreal/perf-unreal.ps1 -Tag 128-avant-haut` seul. Ajouter par `Add-Content` à `E:\Projets\RacingGame\artifacts\campagne\perf-affichage\mesures.md` une section « 128 — Unreal avant (Haut) » avec la ligne.
- Critère de sortie : build sans erreur ; ligne `PERF-UNREAL` aux champs non nuls ; session non console = `Bloqué (information manquante : session non console)`.
