# Prompt 06 — Constantes de présentation au contrat et contrôle

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-constantes.md](contrat-constantes.md).

- Objectif : les lignes « règle » de la table deviennent `PresentationConstants` (contrat) et `RG_*` (`rg_host.h`) ; un contrôle exige que les deux clients les utilisent. Les clients ne changent pas ici (prompt 07) : le nouveau contrôle peut rester rouge à la fin de ce prompt, tous les autres verts.
- Fichiers de départ : `src/RacingGame.Host.Contract/SceneConstants.cs` (modèle : `SceneConstants` l.7-16) ; `src/RacingGame.Host.Native/include/rg_host.h` l.138-153 (`RG_*` de `SceneConstants`) ; le contrôle qui compare ces `RG_*` au contrat (« natif : constantes » dans `Program.cs`, suivre son appel) : l'étendre à `PresentationConstants` ; `HeaderGenerator` seulement si une ligne est lue par un script Python (voir contrat).
- Contrôle : dans `src/RacingGame.Physics.Headless/FrontiereUnrealScenarios.cs` ou un nouveau fichier `FrontiereConstantesScenarios.cs`, « frontière : constantes de présentation (chaque constante lue par les deux clients, anciens noms absents) » : pour chaque `const` de `PresentationConstants` (réflexion), le code Godot contient `PresentationConstants.<Nom>` et le code Unreal (C++ ou Python) `RG_<NOM>` ; chaque « ancien nom » de la table (colonnes Godot et Unreal) est absent de son client. Les lignes « déjà au contrat » : le littéral Unreal cité disparaît de sa ligne (contrôle du nom existant `RG_*` dans le fichier cité).
- Itération : `RG_ONLY=natif|contrat d'hôte|constantes de présentation|architecture`. Fin : headless complet (seul le nouveau contrôle peut échouer, le signaler).
- Critère de sortie : contrat et en-tête à jour, parité verte, nouveau contrôle écrit et rouge pour la bonne raison.
