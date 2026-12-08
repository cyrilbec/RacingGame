# Prompt 04 — Synthèse des chocs (ImpactSynth)

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-synthese-chocs.md](contrat-synthese-chocs.md).

- Objectif : `ImpactMaterial`, `ImpactTrigger` et `ImpactSynth` (sections « ImpactSynth » et tableau des profils), sans branchement FMOD (prompt 06).
- Fichiers de départ : `src/RacingGame.Audio/CabinVibrationSynth.cs` (~l.78, forme du rendu et de la file SPSC) et son appel dans `src/RacingGame.Audio.Fmod/FmodCoreAudioBackend.cs` (`ProcessDsp` ~l.399-440, lecture seule) ; `src/RacingGame.Audio/RainAudioSynth.cs` (bruit déterministe). `ImpactCause` vient de `RacingGame.Session` (prompt 02).
- Nouveau fichier `src/RacingGame.Audio/ImpactSynth.cs` (+ `ImpactMaterial` dans `AudioContracts.cs`).
- Scénarios : `ImpactSynthScenarios.cs`, `Run("synthèse des chocs : déterminisme, niveaux, matières, vue, voix, allocations", …)` dans `Program.cs` près de ~l.602 :
  - mêmes déclenchements → échantillons identiques au bit sur 2 s ;
  - Concrete Body, crête croissante pour Strength 0,2 < 0,5 < 1 ;
  - centroïde spectral (DFT 4 096 points dès le déclenchement, Strength 0,5) : Tyres < Concrete < Armco < Fence ;
  - RMS sur [0,30 ; 0,35] s : Armco > 10 × Concrete ;
  - Thump : crête intérieure (Interior01 = 1) = 2 × crête extérieure ± 5 % ;
  - 40 déclenchements dans un bloc : `ActiveVoices ≤ 12`, sortie finie ;
  - sans déclenchement : zéros exacts ; Concrete Strength 1 : `ActiveVoices` revient à 0 en moins de 1 s ;
  - 20 s de rendu, un déclenchement toutes les 0,1 s : 0 octet alloué après la première seconde.
- Itération : `RG_ONLY=synthèse des chocs`.
- Critère de sortie : scénarios verts.
