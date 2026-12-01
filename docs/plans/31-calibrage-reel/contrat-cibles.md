# Contrat — cibles de réalisme en données

Lu par les prompts 03, 04, 05, 06, 07, 19. Un prompt peut ajouter, pas renommer.

## Fichiers

- `src/RacingGame.Physics.Headless/targets/<id-véhicule>.json` : un fichier par dossier de `src/RacingGame.Client/vehicles/`.
- `src/RacingGame.Physics.Headless/targets/targets.schema.json` : schéma JSON.
- Le dossier se résout comme `fingerprints/`. Fichier absent pour un véhicule livré = échec du contrôle.

## Format

```json
{
  "vehicle": "2024_porsche_992_gt3_r",
  "targets": [
    { "id": "D1", "label": "a_y max, R 40 m", "group": "dry",
      "min": 1.45, "max": 1.75, "unit": "g",
      "confidence": "estimate",
      "source": "titre, auteur ou organisme, année ; URL si consultée",
      "note": "calcul ou condition de mesure, facultatif" }
  ]
}
```

Nombres en point décimal, unités SI ou celles du tableau ci-dessous. `id` unique par fichier.

## Confiance

| Valeur | Sens | Bloquante | Sert à ajuster |
|---|---|---|---|
| `sourced` | Valeur publiée, source consultée pendant le plan (URL, ou ouvrage avec chapitre). | oui | oui |
| `derived` | Calculée depuis des valeurs `sourced` ; le calcul est écrit dans `note` (ex. a_y = v² / R depuis une vitesse mini de télémétrie et un rayon du tracé). | oui | oui |
| `validated` | Estimation confirmée par un essai en jeu consigné dans `contrat-journal.md`. | oui | oui |
| `estimate` | Ordre de grandeur sans source. Affichée `HORS(est)` si dépassée. | non | non |

Règles :

- Largeur d'une bande `sourced` : dispersion des sources (minimum et maximum trouvés), élargie de l'incertitude de mesure : 3 % sur un temps ou une distance, 5 % sur une accélération.
- Une bande ne change qu'avec sa source dans le même commit. Jamais d'élargissement pour faire passer le modèle.
- Aucune URL ni valeur inventée. Source introuvable : la cible reste `estimate`.
- Les simulateurs et leurs mods ne sont pas une source.

## Groupes et identifiants

| Groupe | Ids | Contenu | Mesure |
|---|---|---|---|
| `straight` | E1-E6 | 0-100, 0-200, 100-200 km/h (s), vitesse de pointe (km/h), décélération en roue libre à 200 km/h (g), masse en ordre de course (kg) | `CalibrationScenarios.Measure` |
| `dry` | D1-D10 | existants (`docs/calibration-references.md`) | `HandlingBench`, banc |
| `limit` | L1-L12 | contrat-limite | banc de limite |
| `aids` | A1-A4 | ABS : distance 200-0 avec / sans (ratio) ; antipatinage : 0-100 sur mouillé avec / sans (ratio), glissement maxi | `VerifyDriverAids` |
| `wet` | W1-W16 | existants | `WetCalibrationBench` |
| `qss` | P1, M1, C1 | temps théorique à Imola | `LapDriver` |
| `track` | T1-T12 | Imola : vitesse de pointe avant Tamburello, vitesses mini par virage (km/h) | profil QSS |
| `ffb` | F1-F3 | couple à la colonne à 1 g, au pic, sur un tour (N·m) | prompt 18 |

Identifiants existants (D, W, P, M, C) : conservés tels quels. `PerformanceBands` de `Program.cs` (l.417) devient E1, E2, E4 de la Mercedes.

## Migration (prompt 03)

- Bandes reprises à l'identique de `CalibrationTargets.cs` (`Dry` l.47, `Wet` l.61, `For` l.21).
- Confiance initiale : `Band.Blocking` vrai et source ne contenant pas « est. » → `sourced` ; sinon `estimate`.
- `CalibrationTargets.For(vehicleFolder)` lit le fichier ; `Band` gagne `Confidence` ; `Blocking` = confiance différente de `estimate`. Les bandes en dur disparaissent du C#.
- `Program.cs` (l.248-250) : la boucle parcourt les groupes présents dans le fichier du véhicule ; libellé inchangé `calibrage réel : <id> : <groupe>`, en `RunTuned`.
