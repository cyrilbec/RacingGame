# Prompt 02 — Maîtres de sol et re-parentage

Modèle : Sonnet, thinking medium.

Contrats à lire : [contrat-sols.md](contrat-sols.md) (« Maîtres de sol », « Re-parentage »).

- Objectif et périmètre : `M_RgMultilayer`, `M_RgGroundSimple`, classement des matériaux de la spéciale et re-parentage à l'import, Imola et Sebring. — essai en jeu
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Track/AcMultilayer.gdshader`, `StageMaterials.cs`, `StageMaterials.Families.cs` (références), `content/stages/README.md` (formats), `tools/unreal/import_content.py`, `tools/unreal/build_materials.py`.
- Scénarios d'itération : `build-materials.ps1`, `import-content.ps1 -Stage <id>`, `capture-track-render.ps1 -Tag p02-<id> -Stage <id> -State tous`.
- Critère de sortie : journal `RG_IMPORT sols` sans manque injustifié ; contrôle à l'œil sur `vibreur` et `aerien` : couches de sol visibles ; sols plus sombres en `pluie` qu'en `sec`.
