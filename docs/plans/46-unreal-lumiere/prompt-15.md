# Prompt 15 — DLSS

Modèle : Sonnet, thinking medium (plugin tiers à découvrir sur place, repli sans plugin à préserver).

Contrats à lire : [contrat-outils.md](contrat-outils.md), [contrat-qualite.md](contrat-qualite.md).

- Préalable : le plugin NVIDIA DLSS pour Unreal 5.8 doit être installé dans le moteur (`<moteur>/Engine/Plugins/Marketplace/`). Chercher `DLSS.uplugin` sous ce dossier et sous `src/clients/RacingGame.Client.Unreal/Plugins/`. Absent : `Bloqué (plugin DLSS absent)`, sans rien modifier.
- Objectif : les trois lignes DLSS de la table de qualité, avec repli automatique sur TSR quand le plugin manque.
- Règles :
  - Aucune dépendance de compilation au plugin : tout passe par `RacingRender::SetCVarOptional`. Les noms des variables se relèvent par `-ListCVars r.NGX`, `-ListCVars r.Streamline` et `-ListCVars t.Streamline`, et leur sens dans la documentation livrée avec le plugin (fichiers `.md` ou `.pdf` de son dossier).
  - `RacingGame.uproject` : chaque plugin NVIDIA activé porte `"Optional": true`. Noms exacts lus dans les fichiers `.uplugin` trouvés.
  - Mode DLSS = résolution interne retenue au prompt 14 (échelle du contrat). DLSS actif : `r.ScreenPercentage` suit ce mode.
  - Reconstruction de rayons : seulement en Ultra, et seulement si la documentation du plugin la déclare compatible avec Lumen ; sinon la laisser coupée et le noter.
  - Génération d'images : réglage `FrameGeneration` (0, 2, 3 ou 4 ; défaut 0) dans `URacingHostSettings` (`RacingHostSettings.h`, lu dans `Config/DefaultGame.ini`), surchargé par `-rgfg=<n>`. Active, elle active aussi Reflex. Elle ne change jamais la résolution interne.
- Fichiers de départ, dans `src/clients/RacingGame.Client.Unreal/` : `RacingGame.uproject` ; `Source/RacingGame/RacingRenderQuality.cpp`, `RacingRender.cpp` (`LogState`, champ `dlss`), `RacingHostSettings.h` et `.cpp`.
- Planches : `-Tag p15 -Stage imola_2024 -State tous -Quality Haut`, puis `-Tag p15-3440 -Quality Haut -Resolution 3440x1440`, puis `-Tag p15-ultra -Quality Ultra`.
- Scénarios d'itération : aucun. `./tools/unreal/build.ps1`, `./tools/unreal/test.ps1`.
- Critère de sortie : `RG_RENDER etat` avec `dlss=1` ; planches valides ; en 3440×1440 Haut, cadence la plus basse ≥ 60 i/s (sinon descendre d'un mode, règle du prompt 14) ; plugin désactivé dans le `.uproject` le temps d'un lancement : le jeu démarre, `dlss=-1`, aucune ligne `Error` (puis le réactiver).
- Acquis à proposer : version du plugin, noms des variables utilisées, cadences TSR (prompt 14) et DLSS, état de la reconstruction de rayons.
- Essai en jeu : netteté en mouvement, et latence ressentie avec `FrameGeneration=2` puis `3`.
