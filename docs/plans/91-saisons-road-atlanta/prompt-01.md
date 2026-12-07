# Prompt 01 — Vérification au démarrage

Modèle : Sonnet, thinking medium

- Objectif : ce plan a été écrit avant l'exécution des plans 86, 87, 89, 90 et de la sonde B ; vérifier qu'il reste exécutable tel quel. Aucun code modifié.
- Vérifier :
  1. plans 86, 87 et 89 archivés et fusionnés dans `main` ; le plan 90, s'il ne l'est pas, n'est pas bloquant (le noter) ;
  2. `docs/plans/etudes/heure-nuit-saisons-sondes.md`, section « Sonde B » : feuillage séparable du bois, branches présentes, outil d'imposteurs réutilisable, représentation des forêts lointaines, injection de la verdeur de l'herbe ; comparer au contrat de contenu et au chiffrage ;
  3. noms présents : `SkyView` (`LocalDayNumber`), `SkyLightModel` (paramètre de trouble), `WeatherLookModel`, `WeatherFxPublisher`, `HostRenderSetting`, rang F+22 libre ;
  4. matériaux de végétation après le plan 86 (`Foliage.gdshaderinc`, matériau de feuillage Unreal, herbe variée) : points d'injection encore valides ;
  5. `AirTemperatureC` n'est lu par aucun fichier de `src/RacingGame.Physics` (`git grep`).
- Écart de nom : le noter. Écart de conception (feuillage non séparable, outil inutilisable, physique qui lit la température, plan 86 non fusionné) : `Bloqué (vérification : <liste>)`, à traiter par `/write-plan 91`.
- Scénarios : aucun.
- Critère de sortie : compte rendu avec les lignes « Acquis » proposées (noms exacts, chiffrage corrigé).
