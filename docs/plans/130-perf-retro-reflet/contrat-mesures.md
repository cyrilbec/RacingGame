# Contrat — mesures et sondes

Lu par les prompts 02, 05 et 07. Sorties dans `artifacts/perf-retro-reflet/` (hors dépôt). Chiffres et chemins dans les comptes rendus, jamais de journal.

## Conditions

`qwinsta` affiche `>console`. Une autre session peut charger la machine : la tolérer, ne jamais fermer un processus étranger, noter la charge (`(Get-CimInstance Win32_Processor).LoadPercentage`) dans le fichier de résultats. Aucun Godot ou Unreal d'une autre session ouvert par ce plan. Les critères sont des différences au sein d'une même session (série A puis série B de suite). Attente bornée sur tout lancement.

## Outil (prompt 02)

- Ablations de `perf_ablation.gd` valables quel que soit le mode des viewports : « rétroviseurs coupés » (les `SubViewport` enfants du nœud `Mirrors`, forcés à `UPDATE_DISABLED` sur `RenderingServer.frame_pre_draw`, le code du jeu les remettant à `Once`) et « sonde masquée » (`BodyProbe.visible = false`). La ligne `PERF` de chacune donne le gain sur la référence cockpit : c'est le coût du poste.
- `--probe-modes` (`perf-ablation.ps1 -Probe`) : option `godot_body_reflection_refresh=0` imposée (le client ne touche plus la sonde après la première image) ; la sonde est pilotée par le script, 8 s par technique après 3 s de chauffe, mêmes statistiques que `measure_main_thread` (colonne image). Techniques, libellés exacts : `T0 p2`, `T0 p6` (toutes les p images : déplacer la sonde sur le centre de la voiture et `update_mode = ALWAYS`, puis `ONCE` à l'image suivante), `T1 p2`, `T1 p6` (mode `ONCE` fixe, déplacement seul), `libre` (rien), `masquée` (`visible = false`). Ligne : `SONDE <libellé> : image moyenne X ms, médiane X, p99 X, max X`.
- Verdict, écrit en dernière ligne : `VERDICT sonde : T1` si `moyenne(T1 p2) >= moyenne(libre) + 0,2` (la relance rend réellement), `moyenne(T1 p2) <= moyenne(T0 p2) + 0,05` et `p99(T1 p2) <= p99(T0 p2)` ; sinon `VERDICT sonde : T0`.

## Règle de lecture

Gain = différence de la **moyenne** et différence du **p99** de l'image, un seuil chacun (`contrat-preuves.md`) ; jamais la médiane (l'alternance rend les images bon marché majoritaires).

## Séries A et B (prompt 07 ; le prompt 05 n'utilise que la méthode)

- A (« après », préréglage Haut décidé par l'hôte) : `./tools/godot/perf-ablation.ps1 -MainThread -Seconds 30`.
- B (« avant équivalent ») : `./tools/godot/perf-ablation.ps1 -MainThread -Seconds 30 -NoBuild -Set "mirror_cadence=1|mirror_content=0|mirror_shadows=1|godot_body_reflection_refresh=2"`.
- Coût des postes : `./tools/godot/perf-ablation.ps1 -NoBuild -Only "rétroviseurs coupés|sonde masquée"` (gain de chaque ligne, en moyenne et en p99).
- Référence : `artifacts/perf-retro-reflet/avant.md` (prompt 02, base avant le prompt 03), comparée à A en plus de B ; session différente, donc seuils plus larges (`contrat-preuves.md`, ligne 11).
- Relever dans `FIL` : image moyenne, médiane, p99, rendu ; `FIL images > 16,7 ms`. Fichier `apres.md`, section « 130 — après » ajoutée par `Add-Content` à `E:\Projets\RacingGame\artifacts\campagne\perf-affichage\mesures.md`.
- Allocations : `./tools/godot/perf-ablation.ps1 -MainThread -Trace -Seconds 62 -NoBuild` puis `dotnet run tools/godot/nettrace_spikes.cs -- artifacts/perf-ablation/sebring-sec-Haut-fil.nettrace` : lignes `ALLOC`.
