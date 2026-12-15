# Contrat — outil de comparaison capture / photo

Lu par le prompt 02. Fichiers : `tools/look/render_compare.py` (outil), `tools/look/test_render_compare.py` (test, même forme que `tools/look/test_build_luts.py`), `tools/look/render_reference.json` (données). Dépendances : `numpy`, `Pillow`. Lancement : `python -I tools/look/render_compare.py <commande> …`. Chemins relatifs à la racine du dépôt (parent de `tools/`).

## Définitions

- Pixel : R, V, B sur 8 bits divisés par 255 (valeurs codées sRGB), image entière sans réduction, alpha ignoré.
- Luma : `Y = 0,2126 R + 0,7152 V + 0,0722 B`.
- Statistiques d'image : `moy`, `p2`, `p10`, `p50`, `p90`, `p98` de `Y` (`numpy.percentile`) ; `noir` = part en % des pixels `Y < 0,02` ; `brule` = part en % des pixels `Y > 0,98`.
- Zone : `rect = [x0, y0, x1, y1]`, fractions de 0 à 1, origine en haut à gauche, x vers la droite, y vers le bas ; pixels de `floor(x0 × L)` à `ceil(x1 × L)` exclu, de même en hauteur.
- Couleur d'une zone : médiane de chaque canal. `luma` = `Y` de cette couleur ; `saturation` = `(max − min) / max`, 0 si `max < 0,05` ; `hue` = teinte TSV en degrés (`colorsys.rgb_to_hsv` × 360), 0 si `saturation < 0,05`.
- Valeur d'une famille (sur un jeu de photos ou de vues) : médiane, sur ses zones, de `luma`, de `saturation` et de `hue`, séparément.
- Écart de teinte : `((a − b + 180) mod 360) − 180`.
- Albédo d'une zone : couleur médiane passée en linéaire canal par canal (`c / 12,92` si `c ≤ 0,04045`, sinon `((c + 0,055) / 1,055)^2,4`), puis `Y` de la couleur linéaire.
- Familles : `asphalte`, `beton`, `herbe`, `feuillage`, `ciel`. Obligatoires par circuit : `asphalte`, `herbe`, `feuillage`. `ciel` absent : valeur empruntée à `long_beach`.

## `render_reference.json`

```json
{
  "version": 1,
  "photosRoot": "../RacingGame-ressources/references",
  "thresholds": {"luma": 0.05, "saturation": 0.08, "hueDeg": 15, "percentile": 0.04, "blackPct": 0.5, "burnedPct": 0.5},
  "albedoRanges": {"asphalte": [0.03, 0.18], "beton": [0.25, 0.55], "herbe": [0.08, 0.25], "feuillage": [0.03, 0.20]},
  "circuits": {
    "long_beach": {
      "photos": [{"file": "utilisateur_long_beach_01.png", "zones": [{"family": "asphalte", "rect": [0.30, 0.70, 0.60, 0.95]}]}],
      "views": [{"name": "tour03", "zones": [{"family": "ciel", "rect": [0.10, 0.02, 0.90, 0.20]}]}],
      "targets": {"image": {"p2": 0.116, "p50": 0.464, "p98": 0.739},
                  "families": {"asphalte": {"luma": 0.53, "saturation": 0.04, "hue": 0}}}
    }
  }
}
```

Le prompt 02 crée le fichier avec `version`, `photosRoot`, `thresholds`, `albedoRanges` et les quatre circuits (`sebring`, `daytona`, `long_beach`, `road_atlanta`) aux listes `photos` et `views` vides, sans `targets` (les valeurs de l'exemple ne sont pas à recopier). Photo : `<photosRoot>/<circuit>/rendu/<file>`, racine remplaçable par `--photos <dossier>`. `targets.image` : médiane de `p2`, `p50`, `p98` sur les photos dont le nom commence par `utilisateur_` ; absent s'il n'y en a pas. Écriture : indentation 2, UTF-8 sans BOM, ordre des clés conservé.

## Commandes

| Commande | Effet | Code de retour |
|---|---|---|
| `stats <dossier>` | une ligne par image PNG ou JPG, triées : `<nom> moy=0.000 p2=0.000 p10=0.000 p50=0.000 p90=0.000 p98=0.000 noir=0.00 brule=0.00`, puis `MOYENNE …` (moyenne de chaque colonne) | 0 |
| `sheet <dossier> --out <préfixe>` | planches-contact de six images (3 × 2, vignettes de 640 px de large, nom du fichier incrusté) : `<préfixe>-1.png`, `<préfixe>-2.png`… | 0 |
| `zones --circuit C (--photo F \| --view V --image <png>) --out <png>` | recopie l'image avec le cadre et le nom de famille de chaque zone, pour contrôler leur pose | 0 |
| `targets [--circuit C] [--write]` | calcule les cibles depuis les photos et leurs zones, les affiche (`<circuit> <famille> luma=… saturation=… hue=…`, mention `(emprunt long_beach)` pour un ciel emprunté) ; `--write` les range dans `targets` | 0 ; 1 et une ligne `MANQUE <circuit> <famille>` par famille obligatoire sans zone ; 2 si une photo citée est absente |
| `compare --client unreal\|godot --tag T [--circuit C] [--state sec] [--captures <dossier>] [--out <fichier>]` | lit `captures/rendu-unreal/<T>/` (unreal) ou `captures/rendu-piste/<T>/` (godot), fichiers `<circuit>-<state>-<vue>.png` des vues témoins ; par circuit, une ligne par famille et par grandeur : `<famille> <grandeur> cible=… mesure=… ecart=… <OK\|ECHEC\|info>` ; puis `p2`, `p50`, `p98` (moyenne sur les vues témoins) contre `targets.image`, puis `noir` et `brule` (maximum sur les vues témoins) ; dernière ligne `RESULTAT <circuit> <client> : OK` ou `ECHEC (n)` | 0 si tous les circuits sont `OK`, sinon 1 ; 2 si une capture manque |
| `albedo --tag T [--circuit C] [--captures <dossier>]` | lit les mêmes fichiers, pris comme captures du tampon de couleur de base ; par circuit et par famille : `<famille> albedo=… plage=[a ; b] <OK\|ECHEC>` (médiane des zones) | 0 ou 1 |

Verdicts de `compare` : `luma` et `saturation` toujours jugés (seuils `luma`, `saturation`) ; `hue` jugée pour `herbe` et `feuillage` quand la saturation cible est ≥ 0,15, sinon `info` ; centiles jugés (seuil `percentile`) si `targets.image` existe, sinon `info` ; `noir` et `brule` jugés (seuils en %). Une famille sans zone dans les vues du circuit : ligne `info`, sans verdict.

## Cas de test (images de synthèse créées par le test, à 1e-4 près)

| Entrée | Attendu |
|---|---|
| image unie (128, 128, 128) | `moy` = `p2` = `p50` = `p98` = 0,50196 ; `noir` 0 ; `brule` 0 ; albédo 0,21586 |
| moitié (0, 0, 0), moitié (255, 255, 255) | `moy` 0,5 ; `noir` 50 ; `brule` 50 |
| zone unie (51, 102, 26) | `luma` 0,33596 ; `saturation` 0,74510 ; `hue` 100,26 ; albédo 0,10281 |
| même zone avec 20 % de pixels blancs | mêmes valeurs (médiane) |
| écart de teinte de 350 à 10, puis de 10 à 350 | −20, puis +20 |
| `compare`, famille `herbe`, cible tirée d'une photo unie (51, 102, 26), capture unie identique | écart 0, `RESULTAT … : OK`, code 0 |
| même cible, capture unie (77, 128, 51) | `luma` mesurée 0,43764, écart +0,10168, `ECHEC`, code 1 |
| `targets` sans zone `herbe` pour un circuit | `MANQUE <circuit> herbe`, code 1 |
