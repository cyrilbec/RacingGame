# Prompt 17 — Passages sous les ponts

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : sous les ponts et le tunnel : obscurité progressive crédible, luminaires allumés, sous-faces détaillées, reflets propres sur route mouillée, aucune fuite de lumière ni pluie sous toiture.
- Stations des ouvrages : géométrie au-dessus de l'axe (inventaire, `route.json`, `far_height.bin`).
- Moyens : sondes de reflet intérieures, lumières sans ombre en petit nombre (clé `lights` de `materials_look.json` : position, couleur, portée, en fragment), famille `beton`.
- Fichiers de départ : `Track/RoadReflectionProbes.cs`, `Assembly/WorldEnvironmentBuilder.cs` (~38-80), `Track/FarHeightField.cs`.
- Contrôles : `python -I -m json.tool` sur chaque JSON modifié ; python -I -m unittest discover -s tools/content/trackside -p "test_*.py" ; `verify_stage_materials.gd` (Godot, un seul processus à la fois) ; si du code C# change : `dotnet build src/clients/RacingGame.Client.Godot` puis `RG_ONLY=frontière|architecture` (un seul `dotnet` à la fois).
- Critère de sortie : stations, lumières et classes dans « Acquis ».
