# Prompt 17 — Types de configuration et tableau de bord

Modèle : Sonnet, thinking medium (jumeaux de types et écrans ; scénarios nommés)

Contrats à lire : [contrat-chargement.md](contrat-chargement.md), [contrat-frameview.md](contrat-frameview.md).

- Objectif et périmètre : retirer du client les derniers types de configuration et l'accès au tableau de bord.
  - Jumeaux dans `Host` : `WiperSpecs`, `VehicleWipersConfiguration`, `DashboardDisplayConfiguration`.
  - Client : écrans de tableau de bord, `VehicleWiper`, `VehicleView.Cockpit`, `VehicleView.Dashboard`, `VehicleView.Wheels` lisent ces jumeaux, `SessionInfo` et `FrameView`.
  - Tests d'abord : « frontière : équivalence configuration et tableau de bord » : valeurs des jumeaux égales aux valeurs relevées puis figées ; état du tableau de bord et des essuie-glaces identique avant et après.
- Fichiers de départ : `src/RacingGame.Client/Vehicle/VehicleWiper.cs`, `Vehicle/VehicleView*.cs` ; trouver les écrans de tableau de bord par grep des types ci-dessus dans `src/RacingGame.Client`.
- Ne pas toucher à `ControlsHost.cs`, aux écrans de commandes, `ForceFeedbackPanel.cs` (plan 23).
- Cliquet : après ce prompt, aucune ligne `…|Session`, `…|Frontend`, `…|Physics` ne reste ; vérifier la liste. Il ne doit jamais augmenter.
- Scénarios d'itération : `RG_ONLY=frontière|configuration` ; fin de prompt : headless complet, build client.
- Critère de sortie : ces lignes disparaissent du cliquet, scénarios verts, empreinte inchangée, 0 octet par `Tick`.
