# Contrat — scénario de réception « choc pneus »

Lu par les prompts 01 et 03. Fichier : `src/RacingGame.Physics.Headless/ChocPneusScenarios.cs` (nouveau), scénario `ChocPneus`, enregistré comme les scénarios de `TireBarrierScenarios.cs`. Intouchable après le prompt 01 (plages et mise en place).

## Mise en place

- Spéciale `sebring` chargée par le chemin réel (`StagePackage` + `TireBarrierManifest`, option du plan 113 activée), voiture Porsche 992 de `RealtimeBench.Physics2000HzRealtime` (`src/RacingGame.Physics.Headless/Bench/RealtimeBench.cs:~78`), 2 000 Hz.
- Barrière visée : la barrière dont l'identifiant commence par `sebring-tires-` (aujourd'hui la seule). Après le prompt 06 il peut y en avoir plusieurs : prendre `sebring-tires-5418` par identifiant exact.
- Pose : voiture sur la bissectrice de la barrière (milieu de `Tangent`), avant de la voiture à 0,5 m de la face, cap = `-Normal`, roues au sol ; vitesse initiale `v0 · (-Normal)`, frein et accélérateur nuls, boîte au point mort ou embrayage ouvert. Durée : 1,0 s.
- Cas : `v0 = 27,78 m/s` (cas principal) et `v0 = 15 m/s`.

## Mesures (repère ISO 8855, SI)

- `vn(t) = dot(v_CdG(t), Normal)` (négatif vers la barrière). `v_in = -vn` au premier pas où la compression de la barrière est > 0.
- `a(t) = (vn(t) - vn(t - dt)) / dt`, puis moyenne glissante sur 20 pas (10 ms) : `a10`. Pic = `max a10`.
- Durée utile : nombre de pas où `a10 > 98,07 m/s²` (10 g), fois `dt`.
- Rebond : `e = max(0, max vn après le premier pas où vn ≥ 0) / v_in`.
- Butée : `v_butée = -vn` au premier pas où la compression atteint `StrokeMeters - 1e-4` ; 0 si jamais atteinte. Énergie retirée avant butée : `1 - (v_butée / v_in)²`.
- Compression maximale de la barrière (`PhysicsSession.TireBarrierCompressions`).

## Plages (sources : `contexte.md`, section « Référence du domaine »)

| Grandeur | 27,78 m/s | 15 m/s |
|---|---|---|
| Pic `a10` | ≤ 490,3 m/s² (50 g) | ≤ 490,3 m/s² |
| Rebond `e` | ≤ 0,30 | ≤ 0,30 |
| Énergie retirée avant butée | ≥ 0,50 | ≥ 0,50 |
| Durée `a10 > 10 g` | ≥ 0,050 s | non contrôlée |
| Compression maximale | ≤ `StrokeMeters` et > 0,3 m | > 0,1 m |

## Sortie

Une ligne par cas : `ChocPneus v0=<v0> pic=<g> e=<e> energie=<fraction> duree=<s> compression=<m>`. Ligne de mesure seule (sans contrôle) : même impact option `simulation.tracksidePhysics` coupée (pneus rigides), préfixe `ChocPneus rigide`.
