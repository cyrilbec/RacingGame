# Prompt 24 — Finalisation

Modèle : Haiku, thinking low

- Objectif et périmètre : finalisation seulement (pas de fonctionnalité). Validation complète (`AGENTS.md`) : suite headless complète puis `./tools/verify-quick.ps1` complet ; `./tools/native/publish-host.ps1` et `./tools/unreal/build.ps1` si Unreal est présent (l'API C n'a pas changé : le client Unreal doit encore compiler ; absent : validation partielle signalée) ; corrections éventuelles (code délicat : sous-agent `sonnet` demandé explicitement) ; archivage du plan (`docs/plans/README.md`, « Fin de prompt et fin de plan »).
- Porte d'essai (règle commune) : depuis le launcher, Porsche 911 GT3 Cup, Imola, pluie, lancer Godot ; aucun menu ni écran de réglage dans Godot ; gain FFB changé en roulant par les boutons du volant, valeur affichée au HUD ; Échap : pause ; Échap : décompte puis reprise ; Maj+Échap : quitter ; de retour dans le launcher, le gain est celui réglé en roulant. Puis Godot seul (F5) : dernière partie, même pause. Puis un rejeu : Espace, Page haut, Retour arrière, caméra libre (F9, souris).
- Critère de sortie : validation complète verte, essai confirmé, plan archivé, essais restants listés dans le compte rendu.
