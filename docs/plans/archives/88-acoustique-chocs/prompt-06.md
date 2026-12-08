# Prompt 06 — Branchement des chocs et du frottement — essai en jeu

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-synthese-chocs.md](contrat-synthese-chocs.md), [contrat-reglages-audio.md](contrat-reglages-audio.md), [contrat-essais-oreille.md](contrat-essais-oreille.md).

- Objectif : les chocs de roue, de carrosserie et le frottement s'entendent en jeu (matière Concrete par défaut, la vraie matière vient au prompt 10), avec interrupteurs et volume de `audio.json`.
- Fichiers de départ : `src/RacingGame.Audio/AudioRuntime.cs` (`Update` ~l.29-70 : filtrage, `Material`, `Gain`, `SetScrape`) ; `src/RacingGame.Audio/AudioContracts.cs` (`AudioDiscreteEvent` l.10, `IAudioBackend` ~l.150, `NullAudioBackend` ~l.176, `RecordingAudioBackend` ~l.193) ; `src/RacingGame.Audio.Fmod/FmodCoreAudioBackend.cs` (synthèses ~l.85-99, `Context`, `ProcessDsp` ~l.399, `Play`, `SetCabinVibration`, libération des poignées) ; `ImpactSynth.cs`, `ScrapeSynth.cs` (prompts 04-05).
- Créer `IImpactMaterialLookup` (`MaterialAt(Vector3)`) et la propriété `AudioRuntime.MaterialLookup`.
- Scénarios : `Run("branchement des chocs : filtrage par réglage, matière, gain, frottement, Studio muet", …)` (fichier `ImpactRoutingScenarios.cs`), avec `RecordingAudioBackend` : `WheelImpactsEnabled = false` → aucun `WheelImpact` joué, les Impacts passent ; `BodyImpactsEnabled = false` → ni Impact ni gain de frottement non nul ; `impactVolumeDb = −6` → `Gain` 0,5012 ; lookup qui rend Armco → `Material` Armco ; cause Ground → Ground ; l'événement `WheelImpact` n'arrive jamais comme `Impact` ; « Impacts have no Studio event » toujours vert.
- Ne pas modifier les scénarios des prompts 02 à 05 ni leurs seuils.
- Itération : `RG_ONLY=branchement des chocs|synthèse des chocs|frottement contre un mur|chocs de roue|chocs de carrosserie|FMOD Studio|réglages audio|vibrations des roues`.
- Critère de sortie : scénarios verts ; compte rendu avec les lignes « Chocs de roue » et « Chocs de carrosserie et frottement » (sans les échantillons) de `contrat-essais-oreille.md`, à essayer par l'utilisateur.
