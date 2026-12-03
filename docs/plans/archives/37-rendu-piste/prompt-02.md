# Prompt 02 — Préréglages de qualité

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-qualite.md](contrat-qualite.md).

- Objectif : créer `RenderQualitySettings` (client seul), son choix dans le menu, `--quality` pour les captures, et les lignes de la table marquées « 02 ». En Haut, le rendu reste identique à la référence.
- Fichiers de départ :
  - `src/RacingGame.Client/Assembly/WorldEnvironmentBuilder.cs`, en entier : environnement et soleil ;
  - `src/RacingGame.Client/Assembly/WeatherLook.cs` : accesseurs `Environment` et `Sun` à ajouter s'ils manquent ;
  - `src/RacingGame.Client/RacingGameRoot.cs` : appel `WorldEnvironmentBuilder.Add` (~149) ;
  - `src/RacingGame.Client/Vehicle/VehicleSelectionMenu.cs` : réglages météo (~125-190) ;
  - `src/RacingGame.Client/project.godot` : section `[rendering]` (FSR2, MSAA et ombres du plan 36).
- Les valeurs du plan 36 deviennent celles de Haut, sans être recopiées ailleurs. Le préréglage Bas n'utilise pas FSR2 (MSAA 2x).
- Scénarios d'itération : aucun. Fin de prompt : validation de `AGENTS.md`.
- Contrôle :
  - `./tools/capture-track-render.ps1 -Tag 02-qualite -Compare 00-reference` : différence invisible sur la planche et `gpu_ms` à ±5 % ;
  - captures `-Quality Bas -Tag 02-bas` et `-Quality Ultra -Tag 02-qualite-ultra -Compare 00-reference-ultra` sans erreur.
- Critère de sortie :
  - le préréglage choisi dans le menu est relu au lancement suivant ;
  - `--quality` est prioritaire ;
  - le contrat est mis à jour si un nom change (aucun renommage attendu).
- Acquis à proposer : `gpu_ms` en Bas, Haut et Ultra ; nom du fichier de réglage.
