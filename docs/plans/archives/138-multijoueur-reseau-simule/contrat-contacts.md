# Contrat — contacts entre deux humains en réseau

Repris de la fiche, « Compléments, point 1 ». Unités SI ; impulsions en N·s, décalages en m. Pas dans le domaine local de chaque client (la `ClockedConnection` traduit).

## 1. Résolveur

- Paire humain–IA : inchangé (le client de l'humain résout, l'IA reçoit l'impulsion opposée).
- Paire humain–humain : le participant au plus petit `ParticipantId` résout. Il applique sa part au pas même et poste `ContactMessage(Resolver = lui, Target = l'autre, ContactStep = c, ContactSequence, impulsions de la cible)` vers le serveur, qui le reposte vers la cible.
- Le résolveur garde l'impulsion en vol dans le fantôme de la cible (`RemoteCarBody`, inchangé) jusqu'à l'accusé (§ 3).

## 2. Côté cible : provisoire puis définitif

- La cible détecte aussi le contact avec sa propre prédiction du résolveur. Elle applique sa part au pas même, comme **provisoire** : enregistrée dans `ProvisionalContacts` (anneau de 32 : paire, pas `c'`, `ContactCorrection` appliquée), jamais postée.
- À la livraison du définitif (pas `c`) : correction totale = `définitif(c) − Σ provisoires de la même paire avec |c' − c| ≤ W`, `W = round(0,1 s · Hz)` ; ces provisoires sortent de l'anneau. La correction passe par le rollback du joueur (`contrat-rollback.md`), sous la forme de corrections datées à leurs pas respectifs (le définitif à `c`, chaque provisoire retiré à son `c'` avec le signe opposé).
- Un provisoire jamais confirmé (le résolveur n'a pas vu le contact) reste appliqué. Il est compté (`ProvisionalUnconfirmed`) quand il sort de la fenêtre `c' + 2·W + latence estimée`.

## 3. Accusé

- La cible poste `RaceEventMessage(Kind = ContactApplied, Subject = résolveur, Value = (int)ContactSequence)`, avec `EmitStep` = pas de la bascule (ou du pas où la correction au présent commence). Nouveau `RaceEventKind.ContactApplied = 13`. Le serveur le reposte vers le résolveur.
- Le résolveur retire l'impulsion `ContactSequence` de son anneau en vol au premier état de la cible dont `EmitStep ≥` ce pas (`RemoteCarBody` : acquittement par pas en plus de l'acquittement par `AppliedContactSequence`, qui reste pour les IA).

## 4. Comptage et conservation

- `ContactLedger` compte par paire et par pas les applications : au plus 1 définitif par paire et par pas de contact, côté résolveur comme côté cible.
- Somme des impulsions appliquées à la paire, après remplacement des provisoires confirmés : nulle à 1e-6 N·s.

## 5. Scénario (`src/RacingGame.Harness/ContactReseauScenarios.cs`, test `tests/RacingGame.Reference.Tests/Multijoueur/ContactReseauTests.cs`)

- Banc `NetworkRig`, 2 humains, 0 IA, 1 000 Hz, conditions `Reference`, horloge synchronisée (prompt 03).
- Cas repris de `ContactAsymetriqueScenarios` (`ContactCase` : choc arrière, choc latéral en courbe) : les deux voitures sont des voitures humaines scriptées (`ContactAsymetriqueScenarios.Spawn`), l'une sur chaque client.
- Référence : `ContactAsymetriqueScenarios.Compare` (solveur symétrique, même cas).
- Mesures : variation de vitesse de chaque voiture sur 0,5 s après le premier contact, impulsion totale, interpénétration maximale, nombre de rollbacks (immédiats, étalés, au présent).
- Critères : ΔV et impulsion à ±20 % de la référence ; somme des impulsions sur la paire nulle à 1e-6 N·s ; ledger sans double application ; aucune exception.
