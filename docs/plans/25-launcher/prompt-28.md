# Prompt 28 — Revue du diff

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-lien.md](contrat-lien.md), [contrat-entrees.md](contrat-entrees.md), [contrat-controles.md](contrat-controles.md), [contrat-natif.md](contrat-natif.md).

- Objectif et périmètre : lire `git diff main...HEAD` et corriger : règle d'affichage, borne ou logique de commande hors de `Host` (launcher ou clients) ; constante recopiée au lieu d'être référencée ; jeton interdit dans un client ou le launcher ; écriture de réglages possible sans le verrou ; verrou non rendu sur un chemin d'erreur (pause, reprise, rupture, `Dispose`, création native ratée) ; message du tube traité hors du thread principal, ou allocation par `Tick` sans message ; Échap capturable ou transmis aux liaisons pendant une pause ; force du volant non nulle en pause ; `KeyboardPoller` actif hors premier plan ; `rg_host_options` désaligné entre `rg_host.h`, `RgHostOptions` et Unreal ; fichier de plus de 500 lignes ; chemin `src/RacingGame.Client` ou `src/RacingGame.Unreal` restant.
- Ne pas modifier les fichiers de scénarios ni leurs seuils ; un attendu faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=options|lien|entrées|contrôles|natif|frontière|architecture` ; fin de prompt : mêmes scénarios.
- Critère de sortie : corrections commitées ou écarts listés dans le compte rendu.
