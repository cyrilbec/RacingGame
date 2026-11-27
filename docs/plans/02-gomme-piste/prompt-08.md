# Prompt 08 — État de piste dans le menu

Modèle : Haiku, thinking low

Contrats à lire : [contrat-physique.md](contrat-physique.md).

**But.** Laisser le joueur choisir l'état de piste avant de rouler.

**Fichiers.** Menu de choix du circuit dans `src/RacingGame.Client` (le trouver par grep sur `StageCatalog` ou `PitLimitKph`), réglages persistants existants (même mécanisme que les autres réglages de session).

**Travail.** Sélecteur « État de piste » : Neuve (0), Essais (0,5), Course (1). Valeur persistante, transmise à `RubberLevel` (prompt 02). Désactivé si le circuit n'a pas de carte de référence. Ajouter le contrôle au script Godot d'interface existant le plus proche s'il couvre déjà ce menu.

**Doc.** `src/RacingGame.Client/controls.md` si le menu y est décrit, sinon README client.

---
