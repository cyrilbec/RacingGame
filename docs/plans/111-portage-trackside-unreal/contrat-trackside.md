# Contrat — table de liaison des objets de bord de piste

Figé par le prompt 01 (ce fichier est réécrit par lui, puis devient la référence). Les exigences ci-dessous sont fixes ; la forme C exacte est choisie par le prompt 01.

## Exigences (fixes)

- Nouvel export C `rg_host_trackside_bindings`, à côté de `rg_host_trackside_objects` (inchangé).
- Il expose, pour chaque entrée de `SessionInfo.TracksideObjects` dans le même ordre : l'index de liaison (`binding_index`, identique à celui de `rg_trackside_object`), l'index du parent (-1 si aucun), la famille, les coordonnées du clip (centre et demi-dimensions en mètres) et les liaisons visuelles.
- Les liaisons visuelles sont des clés de `visuals` du manifeste ; le contrat dit comment le client les reçoit (index dans une table déclarée, ou texte via le type de texte déjà utilisé par les événements). Choisir la forme la plus simple qui évite toute allocation côté client.
- Le même nombre d'entrées que `SessionInfo.TracksideObjects`. Un identifiant ne change pas de rang pendant la session.
- Version d'API : `RG_API_VERSION` passe de 24 à 25.
- Aucune logique : l'export ne fait que copier la table construite par `GameHost.Compose.cs` (`BuildTracksideObjects`).
