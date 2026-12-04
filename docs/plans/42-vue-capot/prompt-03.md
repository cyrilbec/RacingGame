# Prompt 03 — Scénarios du support de caméra (tests d'abord)

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-support-capot.md](contrat-support-capot.md).

- Objectif : écrire les scénarios headless du support avant son code, avec un squelette qui compile.
- Squelette, dans `src/RacingGame.Physics/Presentation/HoodMountDynamics.cs` (`HoodMountSettings` existe déjà) :
  - `HoodMountDynamics`, dont `Step` ne fait rien ;
  - `HoodMountPresentation` ;
  - `src/RacingGame.Host/Presentation/HoodMountSampler.cs`, dont `Sample` renvoie zéro ;
  - `PhysicsSession.ConfigureHoodMount`, qui mémorise les réglages sans rien avancer.
  Les signatures sont exactement celles du contrat.
- Créer `src/RacingGame.Physics.Headless/HoodMountScenarios.cs` et l'enregistrer dans `Program.cs` sous le premier nom du contrat (« réponse, signes, … »). Il couvre :
  - chaque ligne du tableau « Cas de référence », avec sa tolérance ;
  - les butées (`a_cg.X = −500` → `|pitch|` = 2° exactement, vitesse nulle) ;
  - une entrée non finie → état nul ;
  - `Reset` → sommes et pas à 0 ;
  - les sommes : après N pas constants, `PitchSum = N · pitch` à 1e-9 près ;
  - le sampler : premier appel instantané, moyenne exacte de valeurs connues, changement de tentative, `Steps` non croissant ;
  - l'égalité au bit : deux `PhysicsSession` identiques, l'une avec `ConfigureHoodMount`, donnent le même `VehicleState` après 2 000 pas (reprendre la mise en place d'un scénario de session existant, par exemple dans `WiperSystemScenarios.cs`).
- Ces scénarios échouent tant que le prompt 04 n'est pas fait, sauf l'égalité au bit : c'est attendu.
- Pas de test pendant le développement : ne lancer ni build, ni RG_ONLY, ni verify-quick, ni Godot. Le code est écrit par lecture du contrat ; l'utilisateur teste en fin de plan (prompt 10).
- Critère de sortie : fichier de scénarios complet ; liste des cas en échec donnée dans le compte rendu.
