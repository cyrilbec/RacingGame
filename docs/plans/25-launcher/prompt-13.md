# Prompt 13 — Revue du diff

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-options.md](contrat-options.md), [contrat-session.md](contrat-session.md), [contrat-launcher.md](contrat-launcher.md), [contrat-natif.md](contrat-natif.md).

- Objectif et périmètre : lire `git diff main...HEAD` et corriger : règle d'affichage ou borne hors `OptionCatalog` ; constante recopiée au lieu d'être référencée ; jeton interdit dans `Client` ou `Launcher` ; allocation par image quand le panneau est ouvert ; écriture de réglages possible quand le verrou est tenu par un autre processus ; chemin sans guillemets dans `EngineLaunch` ; fichier de plus de 500 lignes ; fichier de réglages écrit hors du dossier de son moteur (Godot et Unreal simultanés) ; `rg_host_options` désaligné entre `rg_host.h`, `RgHostOptions` et Unreal ; verrou de l'hôte natif non libéré sur échec de création ou `Dispose`.
- Ne pas modifier `OptionsScenarios.cs` ni ses valeurs ; un attendu faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=options|natif|frontière|architecture` ; fin de prompt : mêmes scénarios.
- Critère de sortie : corrections commitées ou écarts listés dans le compte rendu.
