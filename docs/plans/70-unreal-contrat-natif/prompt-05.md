# Prompt 05 — Finalisation

Modèle : Haiku, thinking low

Contrats à lire : [contrat-bascule.md](contrat-bascule.md).

- Objectif : contrôle des restes, documentation, validation complète, archivage. Pas de nouvelle fonctionnalité.
- Restes : pour chaque ligne du contrat, grep des constantes déplacées dans `Source/RacingGame` ; une constante de règle restante se signale et se corrige par un sous-agent `sonnet`.
- Documentation : `src/clients/RacingGame.Client.Unreal/README.md` (HUD, écrans, émissions, caméras de rejeu, capot et arrière : « publié par l'hôte ») ; `docs/portage-moteur.md` (section client Unreal) si elle décrit un calcul déplacé.
- Validation : `./tools/unreal/prepare.ps1`, puis suite headless complète et `./tools/verify-quick.ps1 -Client all` depuis la racine du worktree.
- Archivage : checklist de fin de plan de `docs/plans/README.md`. Compte rendu : essais en jeu restants sous Unreal (Porsche 992 Cup, Imola, sec puis pluie, rejeu avec `-rgreplaycams=1`), après `./tools/unreal/prepare.ps1` sans rien d'absent.
