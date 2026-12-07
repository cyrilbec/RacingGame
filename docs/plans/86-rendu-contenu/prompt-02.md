# Prompt 02 — Socle : déclaration des réglages

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-reglages.md](contrat-reglages.md), [contrat-sondes.md](contrat-sondes.md).

- Objectif : déclarer côté hôte les réglages `F+12` à `F+17` (sauf ceux de S5 si négative : commentaire de rang réservé), visibles dans la page « Graphismes » et relus par `rg_host_render_setting`. Aucun code client.
- Fichiers de départ : `src/RacingGame.Host.Contract/HostRenderData.cs` (`HostRenderSetting`, fin : valeurs explicites, sans déclarer `F` à `F+11`) ; `src/RacingGame.Host/Options/RenderSettingTable.cs` ; scénarios du plan 82 (`src/RacingGame.Physics.Headless/RenduReglagesScenarios.cs`, compte de réglages éventuellement codé en dur dans `src/RacingGame.Physics.Headless/`) ; constantes générées `RG_HOST_RENDER_SETTING_*` (build).
- Trou de rangs `F` à `F+11` si le plan 85 n'est pas intégré : vérifier que le catalogue, le magasin et l'en-tête généré acceptent une énumération à valeurs non contiguës (sinon corriger l'itération pour parcourir `Enum.GetValues`, sans renommer) ; le noter dans les acquis.
- `RG_API_VERSION` inchangé ; si un contrôle exige la montée, +1, noté dans les acquis.
- Garde-fou « rendu : réglages traités par les deux clients » rouge pour ces réglages jusqu'à la synchro (prompt 09) ; ne pas le modifier.
- Scénarios d'itération : `RG_ONLY=rendu :|options|frontière : contrat|garde-fous` ; verts sauf les manques attendus du garde-fou « deux clients ».
- Critère de sortie : build vert, scénarios conformes ; `F` noté dans les acquis.
