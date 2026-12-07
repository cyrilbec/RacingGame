# Prompt 05 — Rejeu choisi par le launcher, rétroviseurs par action

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-decisions.md](contrat-decisions.md), [contrat-scission.md](contrat-scission.md).

- Objectif : lignes du lot 05 du contrat. Launcher : sélecteur de fichier de rejeu sur la page « Partie » (Avalonia), écrit `SessionStart.ReplayPath` ; hôte : verdict de compatibilité à la création (code de `IHostReplays.TryPrepare`), erreur rendue au client par `SessionInfo` ou événement ; rétroviseur : action de contrôle (`ControlActionKind`) traitée par `VehicleSettingsSession` (`src/RacingGame.Controls/VehicleSettingsSession.cs` l.103-224), envoyée par Godot (`Controls/ControlsHost.cs:115`) comme toute action.
- Unreal : rien à ajouter si la touche passe déjà par l'hôte ; sinon la même action.
- Scénarios d'itération : `RG_ONLY=rejeu|rétroviseur|garde-fous` ; un scénario headless « rejeu refusé » (fichier incompatible → erreur publiée) est ajouté ici.
- Critère de sortie : build vert ; le launcher compile ; scénario « rejeu refusé » vert.
