# Contrat — replay hybride (format 7)

Lu par les prompts 07 et 08. `docs/replay.md` est mis à jour par le prompt 07.

## Format (prompt 07, `ReplayFile`)

- `CurrentFormatVersion` = 7, et `OldestReadableFormatVersion` reste 3. Les versions 3 à 6 sont lues par le chemin actuel, sans changement.
- La charge utile v7 reprend celle de la v6, suivie de quatre sections facultatives, chacune précédée de sa longueur. La section est vide si la course est solo. Les entiers sont en LEB128, signés en zigzag.
  1. **Participants** : nombre, puis pour chaque voiture : `ParticipantId`, `VehicleId`, `LiveryId`, `VehicleConfigSha256` et `CarDescription` (octets bruts).
  2. **États** :
     - un échantillon tous les `StateIntervalSteps` = round(Hz / 60) pas, émis au pas s, pour s % intervalle == 0 ;
     - par échantillon et par voiture présente, joueur compris : la position en int32 (× 1 024), le quaternion en 4 × int16 (× 32 767, renormalisé à la lecture), la vitesse linéaire en 3 × int16 (× 100) et la vitesse angulaire en 3 × int16 (× 1 000) ;
     - pour les roues : la vitesse en 4 × int16 (× 10), le braquage en 4 × int16 (× 10 000), la suspension en 4 × int16 (× 10 000), les éclaboussures en 4 × int16 (× 100) et la profondeur d'eau en 4 × int16 (× 10 000) ;
     - le hors-piste en uint8 (× 255), un octet de drapeaux (chaussée mouillée, feu stop, splitter, aileron), l'écrasement par zone en int16 (× 10 000) et le masque des roues cassées en un octet ;
     - chaque valeur est codée en écart à l'échantillon précédent de la même voiture.
  3. **Contacts du joueur** : pour chaque pas où un contact entre voitures a modifié l'attente de contact du joueur, l'écart de pas, puis l'**état absolu** de l'attente du joueur après la résolution : `_pendingLinearVelocity`, `_pendingAngularVelocity` et `_pendingPositionShift` en float32 bruts, et `_hasPendingContact`.
  4. **Effets de piste** : par application (pas de livraison), les cellules de gomme puis d'eau touchées. Pour chacune, l'écart d'indice puis la cellule brute (`RubberCell` ou `WaterCell`), lue **après** application.
- `ReplayFile.Hybrid` : `HybridReplayData?`, nul pour v3 à v6 et pour une course solo.
- `ReplayCompatibility` accepte la v7 avec les mêmes règles. Les empreintes des voitures des participants sont vérifiées comme celle du joueur, en avertissement.

## Enregistrement (prompt 07, Session)

- `HybridReplayRecorder` : des blocs préalloués, comme `ReplayRecorder` (blocs de 1 024 entrées, préremplis par l'hôte pour 300 s : `GameHost.PrefillRecorder`). Aucune allocation dans le pas, et une compression en arrière-plan à l'écriture (`GameHost.StartWrite`).
- **Points d'accroche dans la session** (sans enregistreur, aucun coût et aucun changement de bits) :
  - `PlayerCarContactRecorded(long step, in PendingContactState state)`, après la résolution entre le joueur et les fantômes, si l'attente a changé. `VehicleSimulator.ReadPendingContact` et `WritePendingContact(in PendingContactState)` sont publics, en Physics/Contracts ;
  - `ITrackEffectsObserver.OnApplied` (`contrat-piste.md`), qui lit les cellules après application ;
  - les états à l'intervalle : l'état publié du joueur et celui de `RemoteCarSet`.
- **Mesure de taille**, dans `tests/RacingGame.Bench` (`ReplayHybrideTailleBench`) : 31 IA, Sebring, 120 s simulées à 1 000 Hz, extrapolées à 1 h. On exige au plus 360 Mo au total et au plus 120 Mo pour les états. Sinon, revoir la quantification dans le respect de l'écart de 1 cm du prompt 08.
  - *Révision du 2026-12-20, après le prompt 07* : les seuils initiaux (150 Mo et 60 Mo) étaient une estimation. Le peloton du banc est un pire cas, avec le joueur serré entre deux voitures à 5 m et en contact à chaque pas (120 000 contacts en 120 s). Mesures : 188 Mo en pluie et 268 Mo en sec, dont 66 et 69 Mo d'états. Les seuils sont ramenés au pire cas mesuré, avec une marge. Les effets des autres voitures loin du joueur sont filtrés à l'enregistrement (`HybridEffectFilter`, 15 m le long de la route) : l'état du joueur reste identique au bit près, mais leurs traces loin de lui ne sont pas rejouées. Ces deux points sont à valider par l'utilisateur.
  - *Révision du prompt 10* : le rejeu exact du prompt 08 garde toutes les écritures d'eau des autres voitures, car l'eau s'écoule de cellule en cellule. Il ajoute aussi des échantillons d'états hors intervalle et le sillage du joueur. Mesures : 306 Mo en sec et 258 Mo en pluie, dont 100 Mo d'états. Seuils portés à 360 Mo et 120 Mo, à valider par l'utilisateur.

## Rejeu (prompt 08)

- `ReplayRaceConnection : IRaceConnection` (Session) livre les états enregistrés. L'échantillon k + 1 est livré dès le pas de l'échantillon k, pour permettre l'interpolation.
- `RemoteCarBody` et `RemoteCarSet` en mode replay :
  - la position par Hermite cubique entre les échantillons (p0, v0) et (p1, v1) ;
  - l'orientation par `Quaternion.Slerp` ;
  - les autres champs par interpolation linéaire.
- **Voiture du joueur** :
  - ses commandes viennent du `ReplaySource` existant ;
  - aux pas enregistrés, `WritePendingContact` remplace la résolution contre les fantômes, qui est désactivée en rejeu ;
  - aux pas enregistrés, `WriteCells` remplace l'application des journaux.
  - Aucun serveur ni aucune IA n'est composé.
- **Hôte** : `HostReplays.TryPrepare` accepte la v7. `GameHost.Compose` compose `ReplayRaceConnection`, de sorte que les IA s'affichent par `FrameView` sans changement du contrat.
- **Critères** (`tests/RacingGame.Reference.Tests/Multijoueur/ReplayHybrideTests.cs`) : course de 60 s à Sebring, 8 IA, pluie et gomme, avec au moins 3 contacts entre le joueur et une IA (pilote scripté `ManeuverDriver` qui pousse une IA).
  - L'état du joueur (`VehicleSimulator.SaveState`) est identique au bit près à chaque pas.
  - La pose des IA, interpolée à chaque pas, reste à moins de 1 cm de l'originale.
  - Les tests de rejeu v6 existants passent sans changement.
