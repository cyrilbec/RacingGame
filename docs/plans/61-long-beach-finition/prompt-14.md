# Prompt 14 — Parcs et sols

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : fin des aplats vert menthe et jaunes : pelouse (herbe style 2), allées, dalles et gravier avec grain ; mouchetis autour des couronnes corrigé (alpha de la végétation). Les massifs sont au prompt 15.
- Matériaux des aplats : inventaire (images, couleur) et nom.
- Données en fragment `materials_look` ; alpha : `Track/VegetationField.cs` ou son shader.
- Contrôles : `python -I -m json.tool` sur chaque JSON modifié ; `verify_stage_materials.gd` (Godot, un seul processus à la fois) ; si `VegetationField.cs` change : `RG_ONLY=frontière|architecture` après `dotnet build src/clients/RacingGame.Client.Godot` (un seul `dotnet` à la fois).
- Critère de sortie : matériaux traités dans « Acquis ».
