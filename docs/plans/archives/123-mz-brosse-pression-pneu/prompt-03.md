# Prompt 03 — Squelettes et scénarios d'abord

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-brosse.md](contrat-brosse.md), [contrat-pression.md](contrat-pression.md), [contrat-variante.md](contrat-variante.md), [contrat-reference.md](contrat-reference.md).

- Objectif : poser les signatures du contrat sans logique, puis écrire les scénarios qui fixent le comportement attendu. Ils doivent compiler et échouer.
- Squelettes :
  - `Components/Tires/DiscreteBrushModel.cs` : constructeur complet avec validation de `elementCount` ; `Step` renvoie `default` ; `ReleaseCarcass` ne fait rien.
  - `Components/Tires/TirePressureLaw.cs` : chaque fonction renvoie `double.NaN`.
  - `TireModelKind` et `PhysicsModelSpecs.TireModel` (contrat-variante) ; propriétés de pression internes de `PhysicsModelAxleSpecs` (contrat-pression) ; `TireTangentInput.PressureRatio` (paramètre facultatif en dernier, 0 par défaut).
  - Ni le parser ni `VehicleSimulator` ne changent.
- Scénarios : `src/RacingGame.Physics.Headless/BrosseDiscretiseeScenarios.cs`, enregistrés dans `Registres/TireStateChecks.cs`. Libellés exacts :
  - « brosse discrétisée : adhérence stationnaire et chasse » (propriétés du contrat-brosse, raideurs de la Porsche 992 GT3 R avant, carcasse incluse, 2 s à 20 m/s) ;
  - « brosse discrétisée : cadences 400 à 4 000 Hz » (tolérances de « Réglé par le prototype ») ;
  - « brosse discrétisée : marche arrière » (chasse de signe opposé) ;
  - « brosse discrétisée : cas de référence du prototype » (tous les cas de contrat-reference, avec sa tolérance) ;
  - « brosse discrétisée : finitude » (grille de contrat-brosse) ;
  - « brosse discrétisée : ondulation de Mz » (seuil de « Réglé par le prototype ») ;
  - « brosse discrétisée : copie d'état au bit » (100 pas, copie des quatre tableaux, 100 pas sur chacune des deux instances : sorties identiques au bit) ;
  - « brosse discrétisée : zéro allocation » (`GC.GetAllocatedBytesForCurrentThread` sur 1 000 `Step` = 0) ;
  - « pression : lois MF 6.1 » (tableau de contrat-pression) ;
  - « pression : couple de colonne et pression (Porsche 992 GT3 R) ». Deux voitures construites en mémoire avec `TireModel = DiscreteBrush` et les coefficients du contrat, `ColdPressureBar` à 1,45 puis 1,95 bar. Cercle de 24 m à 15 m/s pendant 5 s, avec les aides existantes de `FfbPhysicalScenarios` ou `FfbTextureReport`. Le couple de colonne moyen sur la dernière seconde doit varier de −25 % à −3 %.
- Scénarios d'itération : `RG_ONLY=brosse discrétisée|pression :`. Tous doivent échouer, sauf « copie d'état au bit », « zéro allocation » et « finitude », qui peuvent déjà passer sur le squelette. `RG_ONLY=Empreinte` doit passer sans changement.
- Critère de sortie : compilation sans avertissement nouveau, échecs attendus listés dans le compte rendu, puis commit. Ces fichiers de scénarios deviennent intouchables pour les prompts 04 à 08.
