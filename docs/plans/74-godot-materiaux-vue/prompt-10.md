# Prompt 10 — Unreal lit les valeurs de la description (lots 05 et 06)

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-description.md](contrat-description.md), [contrat-inventaire.md](contrat-inventaire.md) (lots 05 et 06, colonne Unreal).

- Objectif : les scripts d'import Unreal appliquent `describe_stage(id)["values"]` : `grass` (style, teinte, luminance maximale, rétroéclairage), `soilOverrides`, `walls`, `streakStrength`, `familiesMinQuality`, `roadLook`, `multilayer`, `slabs`, `fountainJets`, `lights`, `vegetationAlphaFloor`. Chaque valeur va au paramètre équivalent de la colonne Unreal de l'inventaire (même nombre, l'échelle propre au moteur est une constante du script, jamais une seconde valeur de contenu) ; sans équivalent : inscrite dans `UnrealNotRead` avec `[moteur] …`.
- Fichiers de départ : `tools/unreal/rg_grass.py` (~314-440 : paramètres `Tint`, `ScaleOffset`), `rg_ground_import.py` (`fill_multilayer` ~144, application des paramètres ~212-250), `rg_ground_materials.py` (`build_multilayer` ~160), `rg_materials.py`, `rg_scene.py` (inchangé).
- Contraintes : comme le prompt 09 (Unreal non lancé, `py_compile`, aucun `json.load` de contenu, seule la table `UnrealNotRead` du scénario C est modifiable). Un lot vide ou entièrement `[moteur]` est `Fait`, le dire au compte rendu.
- Scénarios d'itération : `RG_ONLY=Unreal lit la description|frontière|architecture`.
- Critère de sortie : C vert (chaque clé de `roles` et de `values` en code ou dans `UnrealNotRead` justifiée) ; `py_compile` vert sur chaque fichier modifié. Essai en jeu à lister : Unreal réimporté, Road Atlanta (herbe, terre) et Sebring (dalles).
