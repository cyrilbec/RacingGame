# Attribution : ciel nocturne (`content/sky/`)

## Étoiles : `stars_equatorial.exr`

- Source : Yale Bright Star Catalogue, 5e édition (BSC5), fichier au format Yale, version distribuée par le dépôt `lsst/all_sky_phot` : https://raw.githubusercontent.com/lsst/all_sky_phot/main/python/lsst/all_sky_phot/bsc5.dat (9 110 entrées ; 8 404 retenues, magnitude V <= 6,5).
- Licence : domaine public (catalogue de l'université Yale, Hoffleit & Warren).
- Mise en cache : `tools/content/sky/cache/bsc5/bsc5.dat` (non versionné).
- Produit : carte équirectangulaire 8192×4096, RGB demi-flottant, équatoriale J2000, générée par `tools/content/sky/make_starfield.py`.

## Lune : `moon_albedo.png`

- Source : NASA SVS CGI Moon Kit, carte couleur LROC `moon_lroc_color_4k.tif` (4096×2048), NASA Scientific Visualization Studio : https://svs.gsfc.nasa.gov
- Licence : domaine public (ressources de la NASA ; voir la politique d'images de la NASA).
- Mise en cache : `tools/content/sky/cache/moon/moon_lroc_color_4k.tif` (non versionné).
- Produit : 1024×512 PNG sRGB, réduit par moyenne de boîte (facteur 4), généré par `tools/content/sky/make_starfield.py`.

## Régénération

Sans réseau, depuis la racine du dépôt, une fois les deux fichiers présents dans le cache :

```
python tools/content/sky/make_starfield.py
```

Le script affiche le nombre d'étoiles retenues et la position de Sirius en texels (α 101,29°, δ −16,72°).
