# Contrat — scénarios de réception « bord de piste »

Lu par les prompts 02, 03 et 10. Chaque scénario est écrit par le prompt indiqué (le code qu'il appelle doit compiler) puis devient intouchable. Fichier : `src/RacingGame.Physics.Headless/BordDePisteScenarios.cs`, inscrit dans `Program.cs` à côté des scénarios mobiles (`~268-273`) sous l'étiquette `Run("bord de piste : …")` : `RG_ONLY=bord de piste`.

Unités SI, ISO 8855 (x avant, y gauche, z haut). Voiture : spécifications Porsche utilisées par `MobileObjectScenarios` ; profils lus dans `content/stages/sebring/trackside_physics.json` (`traffic-cone`, `braking-board`). Mise en place par les aides existantes de `MobileObjectScenarios` (`FastAndObjectContact`, `BreakingAndReset`) : un seul objet, voiture lancée droit sur son centre, sans pilote.

| Nom (prompt) | Mise en place | Attendu |
|---|---|---|
| `ConeProjete` (02) | plot, voiture à v = 13,89 m/s | vitesse horizontale max du plot dans les 0,2 s après le premier contact : 0,8·v ≤ v_c ≤ 2,2·v ; perte de vitesse de la voiture sur 0,5 s ≤ 0,3 m/s ; plot endormi en moins de 10 s ; distance parcourue d : 2 m ≤ d ≤ 1,2·v_c²/(2·μ·g), μ = `groundFriction` du profil, g = 9,81 |
| `PanneauIntactLent` (02) | panneau de freinage, v = 2,78 m/s | bit cassé (4) jamais levé sur 3 s |
| `PanneauCasseRapide` (02) | panneau de freinage, v = 22,22 m/s | bit cassé levé dans les 0,1 s après le premier contact ; morceaux actifs = nombre de `pieces` du profil ; morceaux endormis en moins de 15 s |
| `OptionCoupee` (03) | Sebring, 20 s, voiture passant sur le plot, option `false` | empreinte `BitHasher` (`SolverFingerprintScenarios.cs:~332`) égale à la même session sans manifeste |
| `DebrisCasse` (10) | comme `PanneauCasseRapide`, avec `ParticlePublisher` | dans la trame où le bit cassé apparaît : entre 1 et 16 `ParticleSpawnView` de `Kind = Debris`, `Car = 255` ; aucune particule `Debris` avant le premier contact |
| `DebrisAbsentSansObjet` (10) | Sebring option `false`, 5 s | aucune particule `Debris` ; empreinte des `ParticleSpawns` identique à avant le plan (référence calculée sur `main` et écrite en constante) |

Une valeur mesurée hors plage avec les profils actuels : `Bloqué (échec : nom, valeur)` ; ne pas élargir la plage.
