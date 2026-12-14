# Contrat — extraction d'un composant

Lu par les prompts 04 à 09. Un prompt peut ajouter, pas renommer.

## Invariants (égalité au bit)

- `fingerprints/solver-m1.json` et `fingerprints/composants-m1.json` inchangés : `RG_ONLY="Empreinte du mode nouveau|caractérisation des composants"`. Jamais `--update-fingerprints` ; dérive = `Bloqué (dérive d'empreinte : <voiture ou variante>, <fichier>)`, l'arbre reste en l'état.
- Mêmes expressions, même ordre des opérations, mêmes `float` et `double`, mêmes appels `MathF`/`Math` : ni factorisation, ni hissage de sous-expression, ni constante précalculée. Une constante nommée est un `const float` de même littéral (`0.3f` reste `0.3f`).
- Aucun scénario ni seuil modifié, sauf : (a) `JsonContextScenarios.Expected`, clés `vehicle:*`, si et seulement si le nouveau champ de configuration (valeur par défaut, bits inchangés) est la seule cause de l'échec ; signalé en acquis ; (b) l'ajout de scénarios.
- Zéro allocation dans le pas : `RG_ONLY="zéro allocation|instantané"`.

## Forme

- Un composant : `internal sealed class <Nom>Model` (avec état) ou `internal static class <Nom>Model` (pur), dans `Components/<Domaine>/`, espace de noms du dossier. Entrées par paramètres `in` ou par une `readonly struct` ; il ne lit ni `VehicleSimulator` ni un autre composant. Ni interface, ni méthode virtuelle, ni délégué créé dans le pas ; un délégué construit une fois à la composition (`WheelTorqueDistributor`) reste admis.
- Variante : énumération fermée dans `Contracts/` et `switch` vers des classes `static` (forme de `RampLimitedSlip`).
- Un état propre au composant : tableaux préalloués à la composition, `Reset`, `Save(ref StateWriter)`, `Load(ref StateReader)` appelés à la place exacte des écritures remplacées dans `VehicleSimulator.State` : mêmes octets, même `StateSizeBytes`. `PhysicsModelState` reste le bloc unique du mode ; le composant reçoit ses tableaux par le constructeur et se reconstruit quand `_modelState` est remplacé.
- `VehicleSimulator*.cs` garde l'ordre des étapes, le châssis, le transfert des efforts et la publication. Supprimer ensuite méthode ou champ privé sans lecteur (grep).

## Coût du pas

- Avant de modifier : `RG_ONLY="coût du pas par voiture"` avec `--bench`, machine au repos, deux fois (`2024_porsche_992_gt3_r` à 1 000 Hz, `indycar_2026_road` à 2 000 Hz ; moyenne et 99e centile). Après : mêmes mesures, même session.
- Seuil : +3 % sur la moyenne ou le 99e centile, confirmé par deux mesures. Dépassement : essayer `in`, `struct`, `[MethodImpl(MethodImplOptions.AggressiveInlining)]` ; sinon `Bloqué (coût : +x %, <voiture>)`.

## Nouveaux composants

| Prompt | Fichier | Contenu |
|---|---|---|
| 04 | `Components/Drivetrain/DifferentialModel.cs` | différentiels d'essieu et central, constantes nommées, `DifferentialKind` (`Contracts/`) |
| 05 | `Components/Brakes/BrakeModel.cs` | couple de frein, frein à main paramétré, disques (température, repli) |
| 06 | `Components/Tires/TireTangentModel.cs` | contact tangent (brosse, carcasse, chasse, torsion) |
| 07 | `Components/Chassis/SuspensionForceModel.cs`, `Components/Steering/SteeringModel.cs` | effort de suspension, géométrie de roue directrice, couple de colonne |
| 08 | `Components/Drivetrain/SpoolDifferential.cs` | pont bloqué (témoin) |
