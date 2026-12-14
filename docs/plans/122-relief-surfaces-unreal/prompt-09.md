# Prompt 09 — Revue du diff

Modèle : Sonnet, thinking high (revue)

Contrats à lire : [contrat-coeur.md](contrat-coeur.md), [contrat-reglages.md](contrat-reglages.md).

- Objectif : relire `git diff main...HEAD` du chantier et corriger les erreurs avant la finalisation.
- Points à vérifier :
  - physique : `KerbTeethField.TrySample` et `VehicleSimulator.SurfaceProfiles.cs` inchangés ; `SurfaceHeight` = enveloppe d'une ligne ;
  - unités et repère : mètres ↔ centimètres et ISO ↔ Unreal (signe de y) dans `rg_kerb_geometry.py` et la liaison ctypes ; amplitudes Nanite ou POM en cm à partir des constantes en m ;
  - frontière : aucun littéral de relief dans un client (`rg_constants.py` et `PresentationConstants` seulement), aucun client ne lit `kerbs.json`, valeurs Auto identiques en C# et en C++ ;
  - coupure : `-rgrelief=0 -rgkerbs=0` sans coût résiduel dans le code (tessellation, pas de parallaxe, jumeaux chargés seulement si actifs).
- Corriger ce qui est faux, ou le signaler s'il faut une décision. Ne pas modifier les scénarios « dents » ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Contrôles : `RG_ONLY=dents|natif : hauteurs des dents|frontière` ; `./tools/unreal/build.ps1` et `./tools/unreal/test.ps1` si un fichier Unreal est corrigé.
- Critère de sortie : liste des points vérifiés, corrections faites, contrôles verts.
- Acquis à proposer : corrections apportées (fichier, nature), ou « aucune ».
