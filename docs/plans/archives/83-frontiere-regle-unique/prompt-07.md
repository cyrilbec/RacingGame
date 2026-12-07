# Prompt 07 — Les deux clients lisent les constantes du contrat

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-constantes.md](contrat-constantes.md).

- Objectif : faire passer « frontière : constantes de présentation » en remplaçant, ligne par ligne de la table, la constante locale ou le littéral par `PresentationConstants.<Nom>` (Godot, C#) ou `RG_<NOM>` (Unreal C++ ; `rg_vocab.RG_<NOM>` en Python), et les littéraux « déjà au contrat » par leur nom existant.
- Fichiers : uniquement ceux cités dans la table (colonnes Godot et Unreal, avec leurs lignes). Le sous-agent ne cherche rien d'autre.
- Ne pas modifier le contrôle ni `PresentationConstants` ni la table ; un nom ou une valeur faux = `Bloqué (échec : …)`. Valeur inchangée partout : aucun changement visible.
- C++ : inclure `rg_host.h` là où il ne l'est pas encore (chemin comme les autres fichiers du module) ; garder les types (`float`, `int32`). Si `./tools/unreal/build.ps1` est disponible, le lancer ; sinon le signaler (compilé au dernier prompt).
- Itération : `RG_ONLY=constantes de présentation|frontière|client Unreal sans règle`. Fin : headless complet.
- Critère de sortie : tous les contrôles verts.
