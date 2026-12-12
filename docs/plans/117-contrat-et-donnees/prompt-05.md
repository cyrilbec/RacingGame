# Prompt 05 — Version dans chaque JSON de contenu

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-contenu.md](contrat-contenu.md).

- Objectif et périmètre : `"version": 1` en première clé de chaque fichier des types sans version (Acquis du prompt 01) ; utilitaire `ContentVersion.Read` (Frontend, copie Audio) en phase tolérante ; chaque lecteur C# lit la version et refuse une version future ; chaque générateur Python qui écrit un de ces fichiers écrit aussi `version`.
- Fichiers de départ : lecteurs `src/RacingGame.Frontend/Content/VehicleCatalog.cs` (`ReadManifest`), `Content/StageCatalog.cs`, `Scene/SceneJson.cs`, `Scene/StageVocabulary.cs` (`Read`), `Sky/SeasonData.cs`, `Wildlife/WildlifeData.cs` (`TryLoad`), `src/RacingGame.Audio/AcousticField.cs`, `ImpactSet` (grep dans `src/RacingGame.Audio`) ; générateurs : grep du nom de chaque fichier dans `tools/content/` (écritures `json.dump`).
- Modifier le contenu par script (chargement, insertion en tête, réécriture avec l'indentation et la fin de ligne d'origine) ; diff limité à la ligne ajoutée par fichier.
- Contraintes : contenu lu à l'identique (empreinte du solveur inchangée) ; un script d'import Unreal qui refuserait la clé `version` = `Bloqué (échec : …)` (Unreal hors périmètre).
- Scénarios d'itération : `RG_ONLY=contenu|véhicule|spéciale|architecture : contenu|frontière : vue commune|empreinte` ; puis suite headless complète (tout le contenu est relu).
- Critère de sortie : suite verte ; Acquis : liste des constantes `CurrentVersion` créées (type → symbole), générateurs modifiés.
