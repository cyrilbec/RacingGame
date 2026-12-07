# Contrat — constantes de présentation communes aux deux clients

Écrit par le prompt 05 (table), lu par les prompts 06 et 07. Un prompt peut ajouter une ligne, pas renommer.

## Règle de tri

- **Règle** (va au contrat) : valeur qui décide *quoi* ou *quand* montrer, indépendante du rendu du moteur : durée, fenêtre de temps, seuil, nombre d'éléments ou de pages, gain appliqué à une donnée publiée, capacité ou taille d'un tampon de l'hôte, pas de grille.
- **Rendu** (reste au moteur) : couleur, marge et taille en pixels, police, résolution d'une cible de rendu propre au moteur, mathématiques de shader, réglage visuel.
- **Déjà au contrat** : valeur égale à une constante de `SceneConstants` ou `HostBufferLimits` (`src/RacingGame.Host.Contract/SceneConstants.cs`) ou à un `#define RG_*` de `rg_host.h`, écrite en littéral dans un client : le client doit utiliser le nom existant.
- Exclus : particules, émissions de pneus et gerbes (plan 81) ; algorithmes recopiés (`CloudField`, `WaterFilm`, brins d'herbe) ; mises en page (positions, tailles).

## Destination

- Nouvelle classe `public static class PresentationConstants` dans `src/RacingGame.Host.Contract/SceneConstants.cs` : un `public const` par ligne « règle », nom en anglais avec l'unité en suffixe (`FfbGraphWindowSeconds`).
- `#define RG_<NOM_EN_MAJUSCULES>` dans `src/RacingGame.Host.Native/include/rg_host.h`, à côté des `RG_*` de `SceneConstants`, même mécanisme de parité que ceux-ci.
- Constante lue par un script `tools/unreal/*.py` : émise dans `rg_vocab.py` par `HeaderGenerator`, comme le vocabulaire.

## Table (remplie par le prompt 05)

| Nom du contrat | Valeur | Unité | Tri | Godot (fichier:ligne, ancien nom) | Unreal (fichier:ligne, ancien nom) |
|---|---|---|---|---|---|
