# Prompt 13 — Revue du diff

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-options.md](contrat-options.md), [contrat-session.md](contrat-session.md), [contrat-launcher.md](contrat-launcher.md).

- Objectif et périmètre : lire `git diff main...HEAD` et corriger : règle d'affichage ou borne hors `OptionCatalog` ; constante recopiée au lieu d'être référencée ; jeton interdit dans `Client` ou `Launcher` ; allocation par image quand le panneau est ouvert ; écriture de réglages possible quand le verrou est tenu par un autre processus ; chemin sans guillemets dans `EngineLaunch` ; fichier de plus de 500 lignes.
- Ne pas modifier `OptionsScenarios.cs` ni ses valeurs ; un attendu faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=options|frontière|architecture` ; fin de prompt : headless complet.
- Critère de sortie : corrections commitées ou écarts listés dans le compte rendu.
