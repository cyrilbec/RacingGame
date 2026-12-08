# Prompt 03 — Overlay Unreal

Modèle : Haiku, thinking medium (code de plomberie guidé par un contrat précis).

Contrats à lire : [contrat-overlay.md](contrat-overlay.md).

- Objectif et périmètre : afficher l'overlay décrit dans le contrat, dans le client Unreal, quand `render.perf_overlay` est `true`. Aucun accès hors de l'interface hôte.
- Fichiers de départ :
  - `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingHud.cpp` (HUD existant, dessin de texte).
  - Lecture de l'option : voie notée dans « Acquis » du prompt 01.
- Mesure : temps d'image par `FApp::GetDeltaTime()` moyenné sur 1 s ; CPU/GPU par les stats du moteur seulement si disponibles, sinon `n/d`. Format exact du contrat.
- Ne pas compiler ni lancer Unreal : `./tools/unreal/prepare.ps1` n'est pas demandé ici. Vérifier la syntaxe par lecture seule.
- Scénarios d'itération : `RG_ONLY=frontiere`.
- Critère de sortie : aucun include ou accès hors de l'interface hôte ; overlay affiché seulement si l'option est active.
- Commit avec chemins explicites, sans l'index : `feat(unreal): overlay de performances graphiques`.
- Essai en jeu : `— essai en jeu` (l'utilisateur, après `./tools/unreal/prepare.ps1`).
