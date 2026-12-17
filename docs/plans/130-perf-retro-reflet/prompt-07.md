# Prompt 07 — Mesures après et allocations

Modèle : Haiku, thinking low

Contrats à lire : [contrat-mesures.md](contrat-mesures.md), [contrat-preuves.md](contrat-preuves.md).

- Objectif : relever le gain Godot (séries A et B, coût des postes, allocations) et le comparer aux critères 9, 10 et 11. Aucun fichier de code.
- Condition : `qwinsta` affiche `>console` ; ne jamais fermer un processus étranger (une session chargée est tolérée : noter la charge). Une seule instance à la fois, attente bornée ; la première série construit, les suivantes `-NoBuild`.
- Lancer dans l'ordre, chaque commande seule, les commandes de `contrat-mesures.md` : série A, série B, coût des postes, allocations (`-Trace -Seconds 62`, puis `nettrace_spikes.cs`). Relever : `FIL` image moyenne, médiane, p99, rendu, `FIL images > 16,7 ms` des séries A et B ; gain (moyenne et p99) des lignes « rétroviseurs coupés » et « sonde masquée » ; lignes `ALLOC` du site `VehicleMirrors`.
- Comparer à `artifacts/perf-retro-reflet/avant.md` (prompt 02) et ajouter par `Add-Content` la section « 130 — après » de `mesures.md` (chemin du contrat) : les chiffres, les rapports, et en une ligne la part du plan 130 dans l'écart restant à 8,3 ms.
- Critères (preuves 9, 10, 11) : chaque critère manqué = `Bloqué (échec : <chiffres>)`, sans rien corriger ni élargir un seuil. Un code de retour 1 de Godot dû aux erreurs « res://res: » à la fermeture est préexistant (lignes PASS et FIL présentes).
- Compte rendu : les chiffres clés seulement, jamais le journal ni la trace.
