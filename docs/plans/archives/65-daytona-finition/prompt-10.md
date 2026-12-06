# Prompt 10 — Tunnel, passerelles et ouvrages

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : tunnel de l'infield (`obj_dayt_tunnel_001`), passerelles et ponts piétons (`bldg_dayt_fandeck*`, `bldg_dayt_stairs_metal_001`) et tout ouvrage couvrant la piste : béton et métal avec relief, intérieur sombre cohérent, pas de pluie dessous.
- Relever les ouvrages qui couvrent la piste (station, centre, axe, longueur, largeur, hauteur libre) par la géométrie du GLB d'origine au-dessus de l'axe de `route.json`.
- Clés `underpasses`, `lights`, `underpassCasters` et familles en fragment `materials_look` (modèle : `content/stages/long_beach/materials_look.json` ; section « Clés de circuit en ville » du README de `Track`). 16 passages au plus ; ouvrage étroit : ombre seule, sans sonde.
- Aucun ouvrage trouvé : le dire, ne rien inventer.
- Code seulement si une clé existante ne couvre pas le cas.
- Contrôles : `python -I -m json.tool` ; script de relevé relancé : mêmes valeurs ; compilation reportée au prompt 12 si du C# change.
- Critère de sortie : stations des ouvrages et clés posées dans « Acquis ».
