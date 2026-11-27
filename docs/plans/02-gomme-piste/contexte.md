# Chantier « gomme sur la piste et traces de glisse » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Objectif

1. **Carte de gomme** en coordonnées route (station `s`, écart latéral `d`) avec deux couches : `rubber` (gomme fine de la trajectoire) et `marbles` (billes hors trajectoire). Elle modifie l'adhérence : gain sur le sec, perte sous la pluie, forte perte sur les billes. Coefficients distincts pour l'asphalte et les vibreurs.
2. **Dépôt** calculé dans le solveur à partir de l'énergie de glissement de chaque roue ; billes projetées vers l'extérieur du glissement ; balayage par les passages et la pluie.
3. **Carte de référence** précalculée par circuit (outil headless) et **état de piste** choisi par session (neuve, essais, course).
4. **Rendu** de la gomme (surcouche générique sur la route et les vibreurs) et des **traces de glisse** (rubans par roue : blocage, ABS haché, dérive, patinage).
5. **Rejeu** déterministe avec une carte non vide.

Comportement inchangé par défaut : sans bloc `rubber` dans `stage.json`, ou avec l'état de piste « neuve » (niveau 0), l'adhérence est strictement identique à aujourd'hui. Toutes les assertions existantes doivent rester vertes.

## Suite : chantier surfaces hors piste

Enchaînement prévu une fois le prompt 09 terminé (l'utilisateur orchestre) :

1. **Condition** : la validation complète du prompt 09 est verte, ou ses seuls échecs sont préexistants et identifiés comme tels. Sinon, s'arrêter, rendre compte et ne pas enchaîner.
2. Committer l'état final de `feature/gomme-piste`, puis créer `feature/surfaces-hors-piste` **depuis `feature/gomme-piste`**. La fusion dans `main` reste à la décision de l'utilisateur et n'est pas requise pour enchaîner.
3. Exécuter [surfaces-hors-piste.md](../03-surfaces-hors-piste/index.md) de la même façon :
   - lancer les prompts par vagues, avec le modèle indiqué pour chacun ;
   - faire tourner les prompts d'une même vague en parallèle, chacun dans son worktree ;
   - donner à chaque agent son fichier de prompt et l'index du plan ;
   - fusionner entre les vagues ;
   - faire la validation Godot complète une seule fois, à son prompt 07.
4. Rendre deux comptes rendus brefs, un par chantier. Celui de gomme-piste est donné avant d'enchaîner.

Points que ce chantier doit déjà respecter pour la suite (sans les implémenter ici) :
- Le format `RRB1` porte un numéro de version (u16) et la lecture refuse proprement une version inconnue. La suite ajoute une couche `Debris` en version 2.
- `GripFactor` décide du choix des coefficients à partir de `SurfaceMaterialId`, et non de `SurfaceType`. Pour l'état mouillé, l'appelant calcule `wet` à partir de `WaterDepthMeters > 0` ou `Surface == TarmacWet`, sans supposer qu'un vibreur a le type `TarmacDry`. La suite ajoute `SurfaceType.Curb`.
- `RubberSnapshot` et le shader de la surcouche restent extensibles à un troisième canal (débris) : pas de format figé sur deux octets sans version.

## Décision ouverte

La calibration actuelle de la Porsche (télémétrie MoTeC d'un week-end de course) correspond plutôt à une piste gommée. Par défaut, l'état « neuve » garde le comportement actuel ; recaler ensuite si l'état « course » doit devenir la référence de calibration.

## Notes de parallélisation (reprises de l'ancienne orchestration)

- Les prompts d'une même vague tournent en parallèle, chacun dans son worktree (`isolation: "worktree"`), et committent sur leur propre branche. L'orchestrateur fusionne les branches dans `feature/gomme-piste` entre deux vagues. Seuls conflits attendus : une ligne d'enregistrement de scénario dans `Program.cs` et des sections de doc, à résoudre en gardant les deux.
