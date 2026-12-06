# Prompt 10 — Passerelles et ouvrages

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : passerelles, ponts piétons et tout ouvrage couvrant la piste : béton et métal avec relief, intérieur sombre cohérent, pas de pluie dessous.
- Relever les ouvrages qui couvrent la piste (station, centre, axe, longueur, largeur, hauteur libre) par la géométrie du GLB d'origine au-dessus de l'axe de `route.json`.
- Clés `underpasses`, `lights`, `underpassCasters` et familles en fragment `materials_look` (modèle : `content/stages/long_beach/materials_look.json` ; section « Clés de circuit en ville » du README de `Track`). 16 passages au plus ; ouvrage étroit : ombre seule, sans sonde.
- Aucun ouvrage trouvé (probable pour un modèle « layout ») : le dire, ne rien inventer, aucun fichier écrit.
- Code seulement si une clé existante ne couvre pas le cas.
- Contrôles : `python -I -m json.tool` ; script de relevé relancé : mêmes valeurs ; compilation reportée au prompt 12 si du C# change.
- Critère de sortie : stations des ouvrages et clés posées, ou absence constatée, dans « Acquis ».
