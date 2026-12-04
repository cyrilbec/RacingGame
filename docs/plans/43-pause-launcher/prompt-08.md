# Prompt 08 — Finalisation

Modèle : Haiku, thinking low

- Objectif et périmètre : finalisation seulement (pas de fonctionnalité). Validation complète (`AGENTS.md`) : suite headless complète puis `./tools/verify-quick.ps1` complet ; `./tools/native/publish-host.ps1` et `./tools/unreal/build.ps1` si Unreal est présent (l'API C n'a pas changé : le client Unreal doit encore compiler ; absent : validation partielle signalée) ; corrections éventuelles (code délicat : sous-agent `sonnet` demandé explicitement) ; archivage du plan (`docs/plans/README.md`, « Fin de prompt et fin de plan »).
- Porte d'essai (règle commune) : Moza R12, Porsche 911 GT3 Cup, Imola, depuis le launcher. Échap : launcher plein écran devant le jeu, sans clignotement ; ABS + 1 et gain FFB − 10 % ; « Reprendre » : Godot au premier plan, décompte, volant repris sans action, ABS et gain appliqués ; bouton « réglages FFB » du volant : page Retour de force ; launcher fermé de force pendant la pause : Échap reprend dans Godot. Puis Godot seul (F5) : pause autonome du plan 25.
- Critère de sortie : validation complète verte, essai confirmé, plan archivé, essais restants listés dans le compte rendu.
