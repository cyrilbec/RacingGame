# Prompt 01 — Simulation du film d'eau (classe et shader de pas)

Modèle : Sonnet, thinking medium (shader et ping-pong de viewports : un écart d'un pas de rétroaction se voit à l'écran).

Contrats à lire : [contrat-film.md](contrat-film.md).

- Objectif et périmètre : créer la classe `WaterFilm` et le shader `WaterFilmStep.gdshader` décrits dans le contrat. Rien d'autre : pas de branchement sur les véhicules (prompt 02).
- Fichiers de départ : `src/RacingGame.Client/Vehicle/` (dossier où créer `WaterFilm.cs` et `WaterFilmStep.gdshader`). Référence de style : `src/RacingGame.Client/Vehicle/VehicleSurfaceMaterials.cs` (création de `ShaderMaterial`, noms de uniforms en `StringName`).
- Scénarios d'itération : aucun `RG_ONLY` (pas de scénario headless pour le rendu). Contrôle : `dotnet build src/RacingGame.Client -c Debug` sans erreur.
- Critère de sortie : `WaterFilm.Create`, `Step`, `Texture` et `Reset` existent avec les signatures du contrat ; le shader compile dans le build (inclus via `.gdshader`, sa compilation réelle se vérifie au prompt 04). Deux viewports en ping-pong : la lecture ne porte jamais sur le viewport écrit à ce pas. Aucun fichier hors `src/RacingGame.Client/Vehicle/`.
- Ne pas modifier les autres fichiers du client ni les shaders de carrosserie (prompts 02 et 03).
