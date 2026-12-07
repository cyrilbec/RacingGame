# Prompt 02 — Scénarios « contrat d'hôte » (en échec)

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-regles.md](contrat-regles.md), [contrat-inventaire.md](contrat-inventaire.md), [contrat-preuves.md](contrat-preuves.md).

- Objectif : écrire dans `src/RacingGame.Physics.Headless/ContratHoteScenarios.cs` les cinq scénarios de la section « Scénarios » de `contrat-regles.md` (libellés exacts), les enregistrer dans `Program.cs` près de « frontière : références du client » (~383). Le harnais lit des fichiers et la réflexion, sans horloge ni durée.
- Références : fermeture des `ProjectReference` par lecture XML des csproj (`System.Xml.Linq`), tableau de `contrat-regles.md` codé en table ; interdits du csproj (`Compile Include` ou `Link` hors dossier, `Reference`, `HintPath`, `Import`, `InternalsVisibleTo`). Contrat : références compilées lues par `Assembly.GetReferencedAssemblies` après chargement, tolérées : `System.*`, `netstandard`, `mscorlib`. Projets absents (Contract, Probe, Composition, Composition.Native) : échec « projet absent », pas un saut.
- Exceptions : `FrontiereClientScenarios.ReadElsewhere` (~331) et `ZeroAllowed` (~363) passent en `internal` si besoin ; le scénario exige vide ou `[plan NN-slug]` correspondant à un dossier existant de `docs/plans/` (hors `archives/`). Ne retirer ni modifier aucune entrée ici.
- Jetons : réutiliser la liste de « frontière : accès directs » (`FrontiereScenarios.cs` ~49) étendue à `AI`, appliquée aux sources de Contract, Godot, Probe, adaptateur.
- Interfaces : toute `interface` publique de l'assemblage Contract compte exactement un type `sealed` de l'assemblage Host qui l'implémente ; Contract absent = échec.
- Ne pas modifier d'autre scénario ni seuil. Les cinq échouent sur la base, chacun pour la raison de la colonne « Sur la base » de `contrat-preuves.md` ; « interfaces » et « aucune exception » restent rouges jusqu'aux prompts 08 et 13.
- Scénarios d'itération : `RG_ONLY=contrat d'hôte|architecture|frontière : références`. Critère de sortie : cinq libellés présents, cinq échecs motivés (nombre de violations de chacun au compte rendu), « architecture » et « frontière » inchangés verts, commit.
