# Chantier « materiaux-generiques » — index

Orchestrateur : Haiku, thinking low

Objectif : remplacer les 18 clés de matériaux propres à Godot par un vocabulaire générique fermé (énumérations du contrat), appliqué par Godot et par l'import Unreal ; un type non traité fait échouer le build.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 80-materiaux-generiques

## Règles communes

- Démarre après le plan 79 sur `campagne/clients-68-72`. Une seule montée de version, au prompt 02 : `RG_API_VERSION` 20.
- Aucune exception, aucune clé de spéciale nouvelle : un effet manquant est un nouveau type du vocabulaire (`Bloqué (décision : …)`).
- Aucun test Godot ni Unreal en jeu par les agents : builds et import en ligne de commande ; l'utilisateur juge le rendu à la fin.
- Validation : exception au règlement de `AGENTS.md` ; chaque prompt itère sur ses `RG_ONLY` ; suite complète au prompt 08.
- Pas de fusion dans `main` ni de push sans demande de l'utilisateur.

## Contrats figés

- [contrat-vocabulaire.md](contrat-vocabulaire.md) : types, énumérations, paramètres, JSON v2, gestionnaires Unreal.
- [contrat-correspondance.md](contrat-correspondance.md) : ancienne clé → nouvelle forme, spéciales concernées.

## Acquis

- Prompt 01 : propriété `StageSceneInfo.Look` ; paramètres de `SurfaceLayer` à plat et nullables, noms du contrat (`At`, `Position`) ; `KeepFullDetail.Nodes` porte des noms de matériaux ; `MinQuality` sur `Streaks` et `WallBlocks` ; valeurs de `GroundStyle` = `grass.style`.
- Prompt 01 : formes exigées : `case Enum.Valeur` dans Godot (switch-expression non compté), `("Enum", "Valeur"):` dans `HANDLERS`, `"Enum": ("Valeur", …)` dans `rg_vocab.py` ; Godot a déjà un `record StageLook` homonyme. Fragment : `frontière : rôles`.
- Prompt 02 : JSON v2 (`content/stages/README.md`), lecture `Frontend/Scene/StageVocabulary.cs`, JSON natif dans l'objet `look`, `rg_vocab.py` (`VOCABULARY`) régénéré par `HeaderGenerator --write` ; `GroundStyle` = `Classic` 0, `Varied` 2 ; API 20.
- Prompt 02 : `Roles`/`Values` = pont temporaire dérivé de `Look` ; à retirer au prompt 07 avec leur lecture (Godot, Unreal, scénarios qui les lisent migrés vers `Look` sans les affaiblir).
- Prompt 02 : qualité des familles portée par les seuls calques `Streaks`/`WallBlocks` ; `WindSway` reçoit `Amplitude` 0,25 et `Frequency` 7 ; `verify_stage_materials.gd` adapté, non exécuté.
- Prompt 03 : Godot lit `Look` ; du pont il ne lit plus que `Road`, `SoilLook`, `HiddenNodes`, `Multilayer`, `VegetationHigh` ; `PontLook` (`FrontiereMateriauxScenarios`) part avec le pont au prompt 07.
- Prompt 03 : sémantique à reprendre dans Unreal : `AlphaMode.Opaque` ne vise que les matériaux mélangés ; `SpecularFactor` 0 met aussi le métal à 0 ; `Anisotropic` et `MinQuality` par entrée ; un `Streaks`/`WallBlocks` sous Ultra active toutes les familles dès High.
- Prompt 04 : gestionnaires dans `tools/unreal/rg_look_import.py` (`HANDLERS`, `StageLook`, compte rendu `stageLook` d'`import-report.json`) ; les calques et comportements suivants s'y ajoutent.
- Prompt 04 : qualité d'un calque = scalaire `MinQuality` (0-3) exposé par son maître, comparé à `RenderQuality` de `MPC_RgWeather` ; le prompt 05 retire de `NON_APPLIQUES` ce qu'il applique.
- Prompt 04 : build et import Long Beach verts ; un avertissement C4701 dans `WiperGeometryTest.cpp`, non touché ; « deux clients » reste rouge pour les prompts 05 et 06.
- Prompt 05 : calques dans `tools/unreal/rg_layer_materials.py`, appliqués avant les réglages `materials` (un re-parentage les effacerait) ; `NON_APPLIQUES` ne garde que eau, drapeaux, herbe, jets.
- Prompt 05 : `build-materials.ps1` puis `import-content.ps1 -Stage <id>` se lancent en agent (≈ 2 min chacun) ; résultats `RG_IMPORT` dans `Saved/Logs/RacingGame.log` ; pas de parallax du sol ni de textures de détail des familles (écart avec Godot).
- Prompt 06 : eau, vent, jets, herbe dans `rg_look_import.py` (`rg_effects_materials.py`, `rg_look_effects.py`) ; `NON_APPLIQUES` supprimé ; jets sans Niagara (acteur `ARacingFountain`, écart au plan) ; ne pas lancer la suite headless pendant un import Unreal (mémoire).
- Prompt 06 : écarts avec Godot : drapeaux non subdivisés, pas de bande de bord de piste sur les multicouches ; rendu non vu, à juger en jeu.
- Prompt 07 : garde-fou du vocabulaire (`check-boundary.ps1 -DossierUnreal`, `HeaderGenerator --check-vocab`, `HANDLERS` vérifié à l'import) ; plus aucune dette admise (`garde-fous-dettes.txt` supprimé) ; pont `Roles`/`Values` réduit à `road`, `soilLook`, `hiddenNodes`, `multilayer`, `vegetation.haut`.
- Prompt 07 : le contrôle « natif : rôles, valeurs et vocabulaire » vérifie l'objet `look` du JSON natif sur les 5 circuits (9a15b98e) ; banc à passer au prompt 08 (`RacingGame.Host` modifié).
- Prompt 08 : suite 522 sans échec, banc 10/10 sans AVERT, build Unreal et `verify-quick -HeadlessOnly` réussis, documentation alignée ; essais en jeu dans `artifacts/campagne/clients/essai-final.md`.

## Prompts

- [Prompt 01 — Scénarios du vocabulaire (en échec)](prompt-01.md) — Fait
- [Prompt 02 — Hôte : types, lecture v2, migration du contenu](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Godot applique le vocabulaire](prompt-03.md) — Fait — dépend de 02 — vague 1, parallélisable avec 04
- [Prompt 04 — Unreal : matériaux, lumières, détail, qualité](prompt-04.md) — Fait — dépend de 02 — vague 1, parallélisable avec 03 — essai en jeu
- [Prompt 05 — Unreal : calques de surface](prompt-05.md) — Fait — dépend de 04 — essai en jeu
- [Prompt 06 — Unreal : sol herbeux, eau, jets, vent](prompt-06.md) — Fait — dépend de 05 — essai en jeu
- [Prompt 07 — Garde-fou du vocabulaire, dettes supprimées](prompt-07.md) — Fait — dépend de 03, 06
- [Prompt 08 — Finalisation](prompt-08.md) — Fait — dépend de 07
