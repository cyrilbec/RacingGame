# Prompt 04 — Écrivain unique par bloc

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-ecrivains.md](contrat-ecrivains.md), [contrat-interface.md](contrat-interface.md), [contrat-reference.md](contrat-reference.md).

- Objectif et périmètre : résoudre les quatre blocs à écrivains multiples selon le tableau du contrat (`camera` avec directeur et photo, `tyres`, `wipers` et `dashboard` avec leurs répétitions) ; `GameHost.Rehearsals.cs` délègue aux modules ; déclarer `HostFeatures.CoreWriters` ; écrire le scénario « frontière : écrivain unique » (trois volets du contrat).
- Fichiers de départ : `src/RacingGame.Host/FrameViewBuilder*.cs` (`FillCamera`, `FillTyres`, `FillWipers`), `GameHost.Tick.cs` (répétitions `_wiperRehearsalActive`, `_dashboardRehearsal`), `GameHost.Rehearsals.cs`, `GameHost.Photo.cs`, `src/RacingGame.Host/Features/`.
- Contraintes : référence intouchable ; `EcrivainUniqueScenarios.cs` intouchable une fois écrit (zéro exception à la fin du prompt) ; 0 allocation.
- Scénarios d'itération : `RG_ONLY=frontière : écrivain unique|hôte : vue rejouée identique|photo|Camera|répétition|Wiper|Dashboard|frontière`.
- Critère de sortie : scénarios verts ; Acquis : position finale des modules `camera`, `tyres`, `wipers`, `dashboard` dans `All`, contenu de `CoreWriters`.
