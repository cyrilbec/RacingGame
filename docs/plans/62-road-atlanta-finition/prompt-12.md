# Prompt 12 — Intégration de la vague 1

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md), [contrat-budget.md](contrat-budget.md).

- Objectif : assembler la vague 1. Traiter chaque `fragments/pNN.demande.md`, fusionner les fragments (`families` concaténées, règles précises avant les générales ; contrôler par script qu'aucune règle ni clé n'est perdue), puis supprimer `fragments/`.
- Dans l'ordre : `dotnet build src/clients/RacingGame.Client.Godot` ; préparation du contrat-budget ; chaîne rejouée (mêmes octets) ; `place_dressing.py` relancé (il écarte les objets de `trackside.json`, absent en vague 1), puis `place_undergrowth.py` (`vegetation.json` final), chacun deux fois (mêmes octets, lignes d'origine inchangées) ; import ; recaler la seule ligne `stage:road_atlanta` de `JsonContextScenarios.cs` (~32).
- Contrôles : `RG_ONLY=dents :|json|frontière|architecture`, `verify_trackside.gd`, `verify_ribbons.gd`, `verify_wet_track.gd`, `verify_stage_materials.gd`, `verify-vegetation.ps1`, `verify_vegetation.gd`, tests Python ; écarts d'emprise p95 < 0,15 m.
- Corriger les erreurs d'intégration (deux essais par cause) ; une famille qui ne passe pas : la retirer et le dire. Prompt de la vague 1 en échec : intégrer le reste.
- Documenter les clés et formats nouveaux dans les README (`content/stages`, `tools/content/trackside`, `Track`).
- Commit de tout ce qui reste non commité par la vague 1 ; ni `.import` ni `.uid` sans rapport avec le chantier.
- Critère de sortie : contrôles verts ou écarts nommés ; instances, triangles retirés et végétation ajoutée par essence dans « Acquis ».
