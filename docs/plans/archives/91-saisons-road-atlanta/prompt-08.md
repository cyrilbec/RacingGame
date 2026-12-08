# Prompt 08 — Godot : végétation et herbe selon la saison

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-contenu-saisons.md](contrat-contenu-saisons.md), [contrat-vue-saisons.md](contrat-vue-saisons.md).

- Objectif : appliquer `SeasonView` dans Godot selon le contrat (feuillage, palettes, pousse, maillage nu, herbe).
- Fichiers de départ (client Godot) : `Track/Vegetation.gdshader`, `Track/Foliage.gdshaderinc`, `Track/VegetationImpostor.gdshader`, `Track/VegetationField.cs`, `Track/VegetationField.Look.cs`, `Track/GrassBlades.gdshader`, `Track/GrassCommon.gdshaderinc`, `Track/AcMultilayer.gdshader` (herbe des textures AC) ; uniformes par essence posés sur le matériau de chaque essence.
- Mode 0 ou F+22 coupé : rendu identique à aujourd'hui (paramètres neutres).
- Scénarios : `RG_ONLY=frontière` (champs lus par Godot) ; compilation C#.
- Critère de sortie : compilation verte. Essai : Road Atlanta les 15 janvier, 15 avril, 15 juillet et 25 octobre, à 14:00.
