# Contrat — Moteur : frottements, pompage, wastegate et push-to-pass

Lu par les prompts 01, 03, 04, 05 et 12. Unités SI sauf mention ; régime `N` en tr/min ; couple positif = moteur vers les roues.

## Compatibilité

Bloc absent = code historique exécuté tel quel : `fingerprints/solver.json` identique au bit près, `SolverRevision.Current` inchangé. Chaque mode s’active par voiture, quand son bloc est présent.

## Manifeste (`physics.engine`)

| Champ | Unité | Plage | Rôle |
| --- | --- | --- | --- |
| `friction.fmepConstantBar` (A) | bar | 0–5 | Terme constant |
| `friction.fmepPerPistonSpeedBar` (C) | bar/(m/s) | 0–0,5 | Terme linéaire |
| `friction.fmepPerPistonSpeedSquaredBar` (D) | bar/(m/s)² | 0–0,02 | Terme quadratique |
| `friction.pmepClosedThrottleBar` | bar | 0–1 | Pompage à gaz fermés |
| `friction.strokeMm` | mm | 20–150 | Course du piston |
| `displacementLiters` (existant) | L | — | Requis avec `friction` |
| `turbo.wastegateAbsoluteBar` (`p_ref`) | bar abs | > 1 | Pression régulée, à laquelle `torqueCurve` est publiée |
| `turbo.availableBoostCurve` | [[tr/min, bar abs]] | — | Pression maximale du compresseur |
| `pushToPass.boostIncreaseBar` (Δp) | bar | 0–1 | Hausse de la cible |
| `pushToPass.totalSeconds` | s | > 0 | Quota |
| `pushToPass.maximumActivationSeconds` | s | 0 = sans limite | Arrêt automatique |
| `pushToPass.cooldownSeconds` | s | ≥ 0 | Délai avant réactivation |

## Frottements et pompage (bloc `friction`)

```
c_m  = 2·s·N/60                          s en m
FMEP = A + C·c_m + D·c_m²                bar
T_f  = FMEP·1e5·V_d/(4π)·k_s             V_d en m³, quatre temps
T_p  = PMEP·1e5·V_d/(4π)·k_s
k_s  = Unit(N / max(100, StallRpm))      comme le `drag` historique
T_i  = (T_e(N) + T_f) · p/p_ref          T_e = torqueCurve × TorqueScale × dégâts ; p = 1 = p_ref en atmosphérique
T    = load·T_i − T_f − (1 − load)·T_p   load : fonction historique (ThrottleExponent, cartes)
```

Ce mode remplace `normalDrag` et `dragCompensation`. Le régulateur de ralenti garde sa loi, avec `T_f + T_p` à la place de `normalDrag`. Le plafond `MaximumPowerKw` borne `T_i − T_f`. Combustion coupée (limiteur, passage, moteur arrêté, panne) : `T = −T_f − T_p`.

| Cas | Entrées | Attendu (± 0,01 N·m) |
| --- | --- | --- |
| M1 | V_d 4,194 L, s 81,5 mm, A 1,0, C 0,05, D 0,0012, N 2000 / 9000 | c_m 5,4333 / 24,45 ; FMEP 1,30709 / 2,93986 bar ; T_f 43,624 / 98,117 |
| M2 | PMEP 0,8 bar | T_p 26,700 |
| M3 | load 1, p = p_ref, N au-dessus du calage | T = T_e(N) (± 1e-3) |
| M4 | M1 et M2, combustion coupée, N 9000 | T = −124,817 |

## Wastegate (si `wastegateAbsoluteBar` > 0)

```
p_dispo(N) = interpolation linéaire de availableBoostCurve, constante hors plage
p_cible    = 1 + (min(p_ref + Δp·actif, p_dispo(N)) − 1)·boostLoad   boostLoad historique (gaz^0,75)
```

Restricteur, anti-lag et constantes de montée et de descente : lois historiques. `spoolSpeed` vaut `(p_dispo − 1)/(p_ref − 1)`, borné à [0, 1]. Le facteur `clamp(boost/max, 0,45, 1)` est remplacé par `p/p_ref` dans `T_i`.

| Cas | Entrées | Attendu |
| --- | --- | --- |
| T1 | p_ref 1,5 ; p_dispo(4000) 1,2 ; p_dispo(9000) 1,6 ; gaz 1 | cibles 1,2 / 1,5 ; avec Δp 0,15 actif : 1,2 / 1,6 |
| T2 | dt 0,0005 s, τ 0,3 s | fraction d’un pas 0,0016653 (± 1e-7) |

## Push-to-pass

États : quota restant `R` (`double`, s), `actif`, délai `cd`. Au Reset : `R = totalSeconds`, inactif, `cd = 0`. Les trois états sont sauvegardés avec la session.

- Front montant de `DriverInputs.PushToPass` : active si `R > 0` et `cd = 0` ; désactive si actif.
- À chaque pas actif : `R −= dt`. Désactivation automatique à `R ≤ 0` (alors `R = 0`) ou au-delà de `maximumActivationSeconds` > 0.
- À la désactivation : `cd = cooldownSeconds`. À chaque pas : `cd = max(0, cd − dt)`.

| Cas | Attendu |
| --- | --- |
| P1 | total 200 s, actif 10 s par pas de 0,0005 s : R = 190 s (± 1e-6) |
| P2 | R = 0 : activation refusée |
| P3 | cd 1 s : réactivation refusée à 0,5 s, acceptée à 1,0 s |
