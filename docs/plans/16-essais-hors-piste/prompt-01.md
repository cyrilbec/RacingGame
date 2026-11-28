# Prompt 01 — Départs d'essai à Imola

Modèle : Sonnet, thinking medium.

Contrats à lire : [contrat-essais.md](contrat-essais.md).

- **But** : lancer la voiture, en un geste, juste avant chaque zone à essayer, sans faire un tour complet.
- **Repérage** : écrire un outil réutilisable (option du headless ou script dans `tools/surfaces/`) qui liste les zones hors piste d'Imola à partir du terrain (`terrain.bin`, matériaux) : matériau, position route (station, côté), longueur, et une station de départ sur l'asphalte 200 à 300 m avant, en ligne droite si possible. N'afficher que le tableau des zones.
- **Départs** : créer `stages/imola_2024/test-spawns.json` et son schéma, avec au moins : deux bacs de gravier (dont un après une forte zone de freinage), un bac de sable (le dégagement déjà testé vers (296, 509) en fait partie), une zone d'herbe longue, une de terre si elle existe, deux vibreurs (lent et rapide, le rapide étant celui de `KerbScenarios`).
- **Client** : option `--test-spawn <id>` selon le contrat ; elle remplace le départ du circuit, et « Recommencer » y ramène. Ne pas toucher au départ normal.
- **Scénario headless** (nouveau fichier `*Scenarios.cs`) : chaque départ se charge, la voiture repose sur l'asphalte, quatre roues en contact, et une ligne droite de 150 m à 100 km/h, volant au centre, mène à moins de 30 m de la surface visée, ou la traverse.
- **Contrôle Godot** : lancement avec `--test-spawn` pour un `id` valide (départ appliqué, journal) et pour un `id` inconnu (refus propre) ; script ciblé dans `tools/`, inscrit dans `verify.ps1`.
- **Docs** : `docs/replay.md` ou le README du client (option de lancement), `tools/README.md`.
- **Sortie** : liste des départs avec leur station et le matériau visé, au compte rendu.
