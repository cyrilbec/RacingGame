# Prompt 01 — Photos de référence, Californie

Modèle : Sonnet, thinking low.

- Objectif : réunir les photos de référence des essences `canary_palm` (palmier des Canaries, Phoenix canariensis), `ficus` (Ficus microcarpa, arbre d'alignement), `jacaranda` (Jacaranda mimosifolia) et `eucalyptus` (Eucalyptus globulus), de préférence prises en Californie du Sud.
- Dossier `C:\Projets\RacingGame-ressources\references\arbres\<id>\` par essence (hors dépôt) ; `SOURCES.md` à côté (URL, auteur, licence par photo). Photos nommées `<id>_<composante>_<n>.jpg`.
- Par essence : 6 à 10 photos couvrant silhouette, tronc et écorce, charpente, feuillage (ou palmes et couronne), base. Une composante absente est signalée dans le compte rendu, jamais inventée.
- Licences libres seulement (Wikimedia Commons, iNaturalist en CC0/CC-BY/CC-BY-SA, universités, agences publiques). Les photos servent à observer : jamais copiées ni versionnées dans le dépôt.
- Fichiers de départ : aucun ; outils `WebSearch` et le sous-agent `web-fetch` pour lire les pages.
- Scénarios d'itération : aucun. Aucun fichier du dépôt modifié : pas de commit.
- Critère de sortie : chaque essence a au moins 6 photos et un `SOURCES.md` complet, ou `Bloqué (information manquante : <id> <composante>)`.
