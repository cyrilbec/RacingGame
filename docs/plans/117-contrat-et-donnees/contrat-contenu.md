# Contrat — versions et schémas du contenu

Lu par les prompts 01 et 05 à 09.

## Inventaire (prompt 01)

Script réutilisable `tools/content/inventory_content.py` : pour chaque fichier `content/**/*.json` (hors `*.schema.json`), type = nom de fichier, plus le dossier parent de premier niveau quand le nom est ambigu (`species.json` → `vegetation/species`, `wildlife/species`). Sortie : type, nombre de fichiers, versions présentes (ou « absente »), schéma existant. Option `--json` pour l'outil de validation.

## Version

- Chaque fichier porte `"version": <entier>` en première clé de l'objet racine. Valeur initiale : 1 pour les types qui n'en ont pas ; la valeur actuelle sinon (`materials_look.json` 2).
- Constante par type côté C# : `public const int CurrentVersion` dans le lecteur (ou `ContentVersions.<Type>` si le lecteur est partagé), un seul endroit.
- Lecteur, phase tolérante (prompts 05 à 08) : absence acceptée ; `version > CurrentVersion` → `InvalidDataException("<fichier> : version N inconnue (max M)")`.
- Lecteur, phase exigeante (prompt 09) : absence → `InvalidDataException("<fichier> : champ version manquant")`.
- Utilitaire : `ContentVersion.Read(JsonElement root, string path, int current, bool required)` dans `src/RacingGame.Frontend/Content/ContentVersion.cs` ; `RacingGame.Audio` (qui ne référence pas `Frontend`) a sa copie interne de 10 lignes au plus dans `src/RacingGame.Audio/ContentVersion.cs`, citée par « constantes : source unique » seulement si elle porte une constante.

## Schémas et validateur

- Schémas : `content/schemas/<type>.schema.json` (`/` du type remplacé par `.`), Draft 2020-12 ; existants conservés en place (`content/vehicles/vehicle.schema.json`, `content/surfaces/surfaces.schema.json`), complétés par `version`.
- Règles : `additionalProperties: false` sur tout objet à clés fixes ; `required` = clés présentes dans tous les fichiers du type ; dictionnaires à clés libres par `patternProperties` ou `additionalProperties: {<schéma>}` ; `version` en `const` ; nombres bornés quand une borne physique est évidente (`minimum: 0` pour une longueur), sinon libres.
- Validateur `tools/content/validate_content.py` : table `TYPES = {type: (motif glob, chemin du schéma)}` ; valide tous les fichiers ; JSON de `content/` sans type = erreur ; code de retour 1 au premier échec, message `<fichier> : <chemin JSON> : <erreur>`. Option `--self-test` : pour chaque type, sur le premier fichier en mémoire, trois mutations (clé inconnue à la racine, clé obligatoire retirée, `version` = 99) doivent échouer ; sinon code 1 et nom du type. `validate_vehicle_schema.py` reste et délègue s'il est appelé ailleurs.
- Dépendance : `jsonschema` seul (déjà utilisé).
- Branchement (prompt 09) : `tools/verify.ps1`, étape `documentation`, `python -I tools/content/validate_content.py` puis `--self-test` ; skill `.claude/skills/import-circuit/SKILL.md`, liste des portes automatiques.
