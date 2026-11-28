# Prompt 07 — Validation complète et cohérence de la doc

Modèle : Haiku, thinking low

Validation complète : `./tools/verify-quick.ps1` (`AGENTS.md`, « Validation »). Grep des reliquats : `MudProfile`, `GravelProfile`, `SnowProfile`, `IceProfile`, `SurfaceType.Mud`, `SurfaceType.Snow`, `SurfaceType.Ice`, `LateralPlowDrag`, `Digging`. Relecture des sections de doc touchées. Compte rendu : contrôles, échecs et essais en jeu restants :
- sortie dans le gravier d'Imola à 150 km/h ;
- roue dans l'herbe ;
- échouage dans le sable ;
- vibreur sous la pluie ;
- débris après une sortie, et leur balayage ;
- retour de force sur le Moza.

Fin de prompt : passer ce prompt à `Fait` dans l'index, commit, puis déplacer le dossier du plan avec `git mv` vers `docs/plans/archives/`, corriger les liens, et commit (`docs/plans/README.md`, « Fin de prompt et fin de plan »).
