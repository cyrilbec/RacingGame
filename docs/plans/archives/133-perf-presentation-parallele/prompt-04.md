# Prompt 04 — Réglage PresentationThreading

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-conception.md](contrat-conception.md) (section A), [contrat-preuves.md](contrat-preuves.md) (critères 4 et 6).

- Objectif : ajouter le réglage de rendu `PresentationThreading` (rang 121), décidé par l'hôte, sans effet de comportement (le pipeline vient au prompt 05).
- Fichiers de départ : `src/RacingGame.Host.Contract/HostRenderData.cs` (`HostRenderSetting`), `src/RacingGame.Host/Options/RenderSettingTable.cs` (`RenderSettingTable.AppliedByHost`, `Effective`, `PresetValue`, `Rows`), `src/RacingGame.Launcher/OptionHelp.cs`, `src/RacingGame.Host/Options/OptionCatalog.RenderRules.cs`, `src/RacingGame.Host.Native/include/rg_frame_view.h` (sortie de `HeaderGenerator`), `tests/RacingGame.Host.Tests/Rendu/RenduReglagesScenarios.cs`. Modèle à copier : tout fichier qui cite `MirrorCadence` (`rg -l MirrorCadence src tests`), moins les `case` de client (réglage appliqué par l'hôte).
- Étapes :
  1. Ajouter la valeur 121 à l'énumération, la ligne de `RenderSettingTable` (groupe, libellé « Présentation en parallèle », choix 0 « Synchrone » et 1 « Parallèle (une image de retard) »), l'entrée dans `AppliedByHost` et `Effective` (préréglages Bas 1, Moyen 1, Haut 1, Ultra 0), l'aide (description et coût, textes de la section A) et toute règle de dépendance que `MirrorCadence` a et que ce réglage n'a pas à avoir : aucune.
  2. Régénérer les en-têtes par `HeaderGenerator --write` (grep `HeaderGenerator` dans `tools/README.md` pour la commande) ; vérifier que le diff des en-têtes ne contient que la ligne `RG_HOST_RENDER_SETTING_PRESENTATION_THREADING` (sinon : défaire la régénération et `Bloqué (échec : en-têtes changent hors rang 121)`).
  3. `./tools/test.ps1 -Palier unit,architecture` ; corriger les contrôles de couverture qui échouent à cause du seul nouveau réglage (liste, nombre de réglages, aide). Pas de modification de client.
  4. `./tools/unreal/build.ps1` (compilation et garde-fou de frontière, sans fenêtre) en arrière-plan, attente bornée de 40 min ; un échec qui ne cite aucun fichier modifié ici est préexistant : le signaler.
- Compte rendu : fichiers, résultat du palier, résultat de la compilation Unreal.
- Critère de sortie : critères 4 et 6 remplis. Commit (chemins explicites).
