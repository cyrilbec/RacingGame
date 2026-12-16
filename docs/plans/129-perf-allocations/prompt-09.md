# Prompt 09 — Mesure finale et reliquat

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-preuves.md](contrat-preuves.md) (critères 7 à 10), [contrat-conception.md](contrat-conception.md) (section G).

- Objectif : prouver zéro collecte sur 59 s de roulage, traquer ce qui reste, publier les chiffres de campagne.
- Fichiers de départ : `tools/godot/perf-ablation.ps1`, `tools/godot/nettrace_spikes.cs`, `artifacts/perf-allocations/base.md` (si absent du worktree : relancer la mesure de base sur `campagne/perf-affichage` n'est pas demandé, citer « base non disponible » et se contenter du relevé final).
- Étapes (exclusif machine : `qwinsta` montre `>console`, aucun autre Godot ouvert, jamais en fermer un ; attente bornée sinon `Bloqué (échec : machine occupée)`) :
  1. Compiler (`dotnet build RacingGame.sln -c Debug`), puis `./tools/godot/perf-ablation.ps1 -MainThread -Trace -Seconds 62`, puis `dotnet run tools/godot/nettrace_spikes.cs -- artifacts/perf-ablation/sebring-sec-Haut-fil.nettrace`. Écrire `artifacts/perf-allocations/final.md` (section G).
  2. Reliquat : si une ligne `GC    génération` apparaît ou si un site `RacingGame…` allouant 2 Ko/s ou plus reste au fil principal, le corriger dans le plus petit changement (collection en champ, tampon réutilisé, cache de valeur), dans les fichiers de ce plan seulement (`src/RacingGame.Controls/`, `src/RacingGame.Host/ControlsService*.cs`, `src/RacingGame.Host/GameHost.Recording.cs`, `src/RacingGame.Session/Replay/`, et côté client `Vehicle/WaterFilm.cs`, `Vehicle/VehicleSurface*.cs`, `Track/GrassBlades.cs`, `Track/SkidMarkRenderer.cs`, `Gameplay/MinimalHud.cs`, `Gameplay/ReplayController.cs`, `Vehicle/DashboardScreen.cs`). Un site dans un autre fichier (rétroviseurs, sonde de carrosserie, chargement du décor, réglages de rendu) ou dans du code de Godot (« hors du jeu ») : ne pas le corriger, le lister dans le compte rendu avec son débit. Recompiler, `./tools/test.ps1 -Palier unit,architecture`, remesurer. Deux itérations au plus, sinon `Bloqué (échec : sites restants …)`.
  3. `./tools/godot/perf-ablation.ps1 -GrassJump` (critère 9), puis `./tools/test.ps1 -Palier godot -Only verify_skidmarks` (critère 10 ; fenêtre).
  4. Ajouter une section « perf-allocations » à `E:\Projets\RacingGame\artifacts\campagne\perf-affichage\mesures.md` (chemin absolu, fichier hors dépôt, créé s'il manque) : tableau base / final des critères 7 à 9, `FIL images > 16,7 ms`, image médiane et p99 de la ligne `FIL`, sites restants listés au point 2.
- Ne jamais coller la trace ni plus de 10 lignes de sortie dans le compte rendu ; chiffres clés et chemins.
- Critère de sortie : critères 7, 8, 9 et 10 de `contrat-preuves.md` remplis (valeurs dans `final.md`) ; palier unitaire et architecture vert si du code a changé au point 2. Commit du code éventuellement corrigé.
