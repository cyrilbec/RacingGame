# Prompt 05 — Synthèse du frottement (ScrapeSynth)

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-synthese-chocs.md](contrat-synthese-chocs.md).

- Objectif : `ScrapeSynth` (section « ScrapeSynth »), sans branchement FMOD (prompt 06).
- Fichiers de départ : `src/RacingGame.Audio/ImpactSynth.cs` (prompt 04 : même forme de rendu, même générateur de bruit, même passe-bas intérieur, à réutiliser) ; `src/RacingGame.Physics.Headless/ImpactSynthScenarios.cs` (modèle des mesures : crête, RMS, centroïde, allocations).
- Nouveau fichier `src/RacingGame.Audio/ScrapeSynth.cs`. Coefficients du biquad : forme RBJ « bandpass, constant 0 dB peak gain », recalculés une fois par bloc.
- Scénarios : `ScrapeSynthScenarios.cs`, `Run("frottement contre un mur : silence, niveau, hauteur, déterminisme, allocations", …)` dans `Program.cs` à côté de la synthèse des chocs :
  - inactif : 0,5 s après la désactivation, |x| < 1e-4 ;
  - v = 10 m/s, Concrete : RMS croissant pour F = 1 000 < 4 000 < 16 000 N ;
  - F = 4 000 N : centroïde croissant pour v = 3 < 10 < 30 m/s ; Tyres < Concrete < Armco à v = 10 ;
  - entrées NaN ou infinies : sortie finie, traitée comme 0 ;
  - deux instances, mêmes cibles : sorties identiques au bit ;
  - 20 s de rendu à cible changeante : 0 octet alloué après la première seconde.
- Ne pas modifier `ImpactSynthScenarios.cs` ni ses seuils.
- Itération : `RG_ONLY=frottement contre un mur|synthèse des chocs`.
- Critère de sortie : scénarios verts.
