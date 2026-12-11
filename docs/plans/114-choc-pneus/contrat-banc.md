# Contrat — coût des barrières et élagage

Lu par les prompts 07 et 08.

## Banc (prompt 07)

- Banc du plan 113 : `RealtimeBench.Physics2000HzRealtime` avec `--stage <id>` (`src/RacingGame.Physics.Headless/Bench/RealtimeBench.cs:~78`, `HeadlessOptions.cs:~85`), `-c Release`, machine au repos, options `tracksidePhysics` et `tireBarriers` activées.
- Ajouter au banc la mesure du coût moyen de `PhysicsSession.AdvanceTireBarriers` en µs par pas (chronomètre autour de l'appel, `PhysicsSession.cs:~362`, actif seulement en banc, aucune allocation) : voiture à l'arrêt, puis voiture longeant une barrière.
- Circuits : `sebring`, `daytona`, `long_beach`, `road_atlanta`. Acquis : par circuit, nombre de barrières, µs par pas (arrêt / longeant), `AVERT` éventuel confirmé au repos.

## Règle d'élagage

Élagage requis si, sur un circuit : `AVERT` de cadence 2 000 Hz confirmé au repos, ou coût moyen de `AdvanceTireBarriers` > 15 µs par pas (3 % de 500 µs). Sinon prompt 08 `Fait` sans code, Acquis « élagage inutile : <max µs> ».

## Élagage (prompt 08, si requis)

- À `ConfigureTireBarriers` : par barrière, sphère englobante (centre = `FaceMeters - 0,5·StrokeMeters·Normal`, rayon = `sqrt(HalfWidth² + HalfHeight² + (0,5·Stroke)²)`) et liste des voisines coplanaires au format CSR (`int[] coplanarStart`, `int[] coplanarIndex`, indices croissants), selon le test actuel de `OwnsTireSupport` (`PhysicsSession.TireBarriers.cs:102-121`).
- Par pas et par voiture : sphère englobante des sphères de collision + `|v|·dt` ; une barrière dont la sphère ne la touche pas est sautée pour cette voiture. Une barrière sans contact garde son retour libre (calcul `deepest ≤ free` inchangé).
- `OwnsTireSupport` ne parcourt que les voisines coplanaires.
- Déterminisme : mêmes contacts, même ordre, mêmes flottants qu'avant. Drapeau interne `UseBarrierCulling` (défaut vrai) ; scénario `TireBarrierCullingFingerprint` : empreinte `BitHasher` avec et sans élagage, égale, sur un impact frontal à 27,78 m/s posé comme dans `ChocPneus`, contre la première barrière de Daytona (ordre ordinal des identifiants) puis contre `sebring-tires-5418`.
- Zéro allocation dans `Step`.
