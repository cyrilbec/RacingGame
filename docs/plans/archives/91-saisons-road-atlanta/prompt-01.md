# Prompt 01 — Vérification au démarrage

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-temperature-physique.md](contrat-temperature-physique.md).

- Objectif : vérifier que le plan reste exécutable tel quel. Aucun code modifié. Plan mis à jour le 2026-12-08 après un premier blocage (température lue par la physique : effet accepté ; `SkyView.LocalDayNumber` absent de la branche, qui n'avait pas reçu le plan 90).
- Vérifier :
  1. `git merge-base --is-ancestor main HEAD` ; sinon `git merge --no-ff main` (message `merge: main (plans 86 à 90) dans feature/saisons-road-atlanta`). Conflit hors `docs/plans/` : `Bloqué (vérification : conflit <fichiers>)`. Puis plans 86, 87, 89 et 90 sous `docs/plans/archives/` ;
  2. `docs/plans/archives/heure-nuit-saisons-sondes.md`, section « Sonde B » : feuillage séparable du bois, branches présentes, outil d'imposteurs réutilisable, représentation des forêts lointaines, injection de la verdeur de l'herbe ; comparer au contrat de contenu et au chiffrage ;
  3. noms présents : `SkyView.LocalDayNumber` et `SkyView.LocalMinutes` (`src/RacingGame.Host.Contract/FrameView.Sky.cs`), `FrameView.CurrentVersion` = 19, `SkyLightModel` (paramètre de trouble), `WeatherLookModel`, `WeatherFxPublisher`, `HostRenderSetting`, rang F+22 libre ;
  4. matériaux de végétation après le plan 86 (`Foliage.gdshaderinc`, matériau de feuillage Unreal, herbe variée) : points d'injection encore valides ;
  5. section « Code existant » du contrat de température : formule, défauts, `DryAirC`, `WeatherTimeline.Dry`, `ToReplay` ; `git grep -n AirTemperatureC -- src/RacingGame.Physics` : seul lecteur, `TrackWaterState` (évaporation). L'effet sur l'évaporation est accepté et n'est pas un écart.
- Écart de nom ou de valeur : le noter (le contrat se corrige à l'orchestration suivante). Écart de conception (feuillage non séparable, outil inutilisable, autre lecteur physique de la température que l'eau, plan 86 absent après fusion) : `Bloqué (vérification : <liste>)`, à traiter par `/write-plan 91`.
- Commit : la fusion seule, s'il y en a une.
- Scénarios : aucun.
- Critère de sortie : compte rendu avec les lignes « Acquis » proposées (noms exacts, chiffrage corrigé, fusion faite ou non).
