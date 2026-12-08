# Prompt 02 — Socle : déclaration des réglages

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-reglages.md](contrat-reglages.md), [contrat-sondes.md](contrat-sondes.md).

- Objectif : déclarer côté hôte les réglages `F` à `F+11` du contrat (sauf ceux dont la sonde est négative : commentaire de rang réservé), visibles dans la page « Graphismes » du launcher, relus par `rg_host_render_setting`. Aucun code client dans ce prompt.
- Fichiers de départ : `src/RacingGame.Host.Contract/HostRenderData.cs` (`HostRenderSetting`, fin) ; `src/RacingGame.Host/Options/RenderSettingTable.cs` (groupe, libellé, choix ; `AppliedByHost`) ; scénarios du plan 82 (`src/RacingGame.Physics.Headless/RenduReglagesScenarios.cs`, et le compte de réglages éventuellement codé en dur : rechercher le nombre de valeurs de `HostRenderSetting` dans `src/RacingGame.Physics.Headless/`) ; en-tête généré `rg_frame_view.h` (constantes `RG_HOST_RENDER_SETTING_*`, régénéré par le build).
- Noter `F` dans le compte rendu (acquis) : il fixe les rangs du plan 86 (`F+12` à `F+17`), à ne pas utiliser.
- `RG_API_VERSION` inchangé ; si un contrôle exige la montée, +1 et le noter dans les acquis.
- Le garde-fou « rendu : réglages traités par les deux clients » devient rouge (aucun client ne traite encore ces réglages) : attendu jusqu'à la synchro (prompt 09). Ne pas modifier ce garde-fou ni ses attentes.
- Scénarios d'itération : `RG_ONLY=rendu :|options|frontière : contrat|garde-fous` ; tous verts sauf la ligne attendue du garde-fou « deux clients » (vérifier que ses seuls manques sont les nouveaux réglages).
- Critère de sortie : build vert, scénarios ci-dessus conformes, choix du launcher relus à l'identique (scénario existant du plan 82 sur l'aller-retour `render-settings.json`, étendu aux nouveaux noms si sa liste est fermée).
