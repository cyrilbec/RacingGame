# Chantier « reglages-graphiques » — index

Orchestrateur : Haiku, thinking low

Objectif : régler finement dans le launcher (page « Graphismes ») l'affichage propre à Godot et à Unreal : réglages communs ou réservés à un moteur, publiés par `IHostRenderSettings` et l'API C ; un réglage non traité par un client fait échouer un contrôle.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 82-reglages-graphiques

## Règles communes

- Dépend du plan 81 (fumée et particules natives) : il doit être fusionné dans `campagne/clients-68-72` avant le prompt 01, qui fusionne cette branche ; les réglages de particules s'appuient sur son travail sans le refaire.
- Une seule montée de `RG_API_VERSION`, au prompt 01 : 21 (plan 81) → 22. « Préréglage » partout = rendu d'avant le plan, sauf la densité des particules en Bas et Moyen (table de l'hôte, `contrat-reglages.md`).
- Aucun essai en jeu par les agents (builds, scénarios, test d'automatisation seulement) ; l'utilisateur juge le rendu à la fin (prompt 07).
- Validation : exception au règlement de `AGENTS.md` ; chaque prompt itère sur ses `RG_ONLY` ; les deux scénarios « rendu : » restent rouges de 02 à 05 ; banc au prompt 06 (hôte) ; suite complète au prompt 07.
- Pas de fusion ni de push sans demande de l'utilisateur.

## Contrats figés

- [contrat-reglages.md](contrat-reglages.md) : énumération, choix, applicabilité, fichier, catalogue, launcher, API C.
- [contrat-godot.md](contrat-godot.md) : application par Godot, forme du `switch` exigée.
- [contrat-unreal.md](contrat-unreal.md) : application par Unreal (variables console), forme exigée, test d'automatisation.

## Acquis

- Prompt 01 : `HostRenderSetting` (24 rangs) et `HostRenderSettingValues.Auto` sont dans le contrat ; `rg_host_render_setting` (-1 = préréglage, -2 = erreur), `RG_RENDER_AUTO`, `RG_HOST_RENDER_SETTING_*` et `RG_HOST_RENDER_EFFECT_*` sont générés ; API C 22, 59 exports.
- Prompt 01 : `RenderSettingTable` (`Choices`, `Label`, `Group`, `OptionId`, `AppliesTo`, `IsAllowed`, `Effective`, `GodotOnlyEffects`) et `HostSettings.RenderSetting`/`SetRenderSetting` (champ `settings` de `render-settings.json`) prêts pour le catalogue du prompt 03.
- Prompt 02 : `RenduReglagesScenarios.VerifyCatalog` et `VerifyBothClients` inscrits (« rendu : catalogue par moteur », « rendu : réglages traités par les deux clients »), rouges jusqu'aux prompts 03 à 05.
- Prompt 02 : le scénario clients vérifie que `rg_frame_view.h` définit chaque `RG_HOST_RENDER_SETTING_*` et `RG_HOST_RENDER_EFFECT_*` à son rang ; il n'exige aucun `case` Godot ou Unreal pour les rangs 6, 19, 20 et 22 (`AppliedByHost`).
- Prompt 04 : `RenderSettingsApply` (`Value`, `Percent`, `LandingResolution`, `SoftFade`) lit `Services.Render.RenderSetting` une fois ; `Auto` ne change rien ; `ParticleCollision` = 0 ne crée pas le champ de hauteur `SoilLanding`.
- Prompt 04 : `ParticleSoftFade` et `ParticleCollision` sont lus à la création des émetteurs (pas de changement à chaud).
- Prompt 06 : `EffectsPublisher.ConfigureDensity(%)` divise la masse par particule (pneus et gerbes) ; `ParticlePublisher.ConfigureSprayRange(m)` ; `ParticleLooks.Fill(span, capacité%, éclairage)`.
- Prompt 03 : catalogue `render.set.*` (24 entrées) et groupes `render-image`, `render-light`, `render-world` ; page Graphismes = 4e page du launcher ; `OptionsScenarios.cs` modifié (attente de groupes et d'ids mise au contrat).
- Prompt 05 : `RacingRender::SetSetting/Setting/Percent/ApplySettings` lus avant `ApplyQuality` ; `EEffect` supprimé, remplacé par `RG_HOST_RENDER_EFFECT_*` ; plafonds `MaxTireEmissions` et `MaxSprayParticles` supprimés.
- Prompt 05 : `ParticleCollision` est `User.ParticleCollision` de NS_RgParticles ; `ParticleSoftFade` est un scalaire de MPC_RgWeather. Assets Unreal non régénérés (`build-materials.ps1` et NS_RgParticles à relancer avant l'essai en jeu).
- Prompt 06 : scénario `ParticuleScenarios.Reglages` (« rendu : particules réglées par l'hôte ») vert ; banc non lancé (à faire avant la fin).

## Prompts

- [Prompt 01 — Contrat, magasin et API C des réglages fins](prompt-01.md) — Fait
- [Prompt 02 — Garde-fou : catalogue par moteur et deux clients (en échec)](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Catalogue par moteur et page « Graphismes » du launcher](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Godot applique les réglages fins](prompt-04.md) — Fait — dépend de 02 — vague 1, parallélisable avec 05 — essai en jeu
- [Prompt 05 — Unreal applique les réglages fins](prompt-05.md) — Fait — dépend de 02 — vague 1, parallélisable avec 04 — essai en jeu
- [Prompt 06 — L'hôte applique les réglages de particules](prompt-06.md) — Fait — dépend de 02 — essai en jeu
- [Prompt 07 — Finalisation](prompt-07.md) — À faire — dépend de 03, 04, 05, 06
