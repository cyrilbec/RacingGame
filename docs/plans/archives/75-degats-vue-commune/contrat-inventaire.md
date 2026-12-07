# Contrat — inventaire des champs `Damage` (écrit au prompt 01)

Lu par les prompts 01 à 06. Le prompt 01 remplace les sections « Mesure » et « Arbitrage » par les lignes mesurées ; les attentes viennent de la base du 6 décembre 2026 (hypothèses, à vérifier, pas à supposer).

## Mesure

Mesuré le 6 décembre 2026 sur la branche `feature/degats-vue-commune` (plans 68 à 71 intégrés ; plan 73 absent, voir « Décisions »). `FrameView.Parity.cs` n'ajoute aucun champ de dégâts.

| Champ | Table(s) | Godot lit | Unreal lit | Doublon (publié ailleurs) | Écrit par la session |
|---|---|---|---|---|---|
| `CrushMeters` | ReadElsewhere | non | non | `ZoneWeight01` × borne | oui (`DamageState`) |
| `EngineDamage01` | ReadElsewhere, ZeroAllowed | non | non | `Dashboard.Values` (signal 27) | oui |
| `CoolantFraction01` | ReadElsewhere | non | non | non | oui |
| `RackOffsetRad` | ReadElsewhere, ZeroAllowed | non | non | angle des roues avant publié | oui |
| `BrokenWheelMask` | ReadElsewhere | non | non | non | oui |
| `SplitterDetached` | — | oui | oui | non | oui |
| `WingDetached` | ZeroAllowed | oui | oui | non | oui |
| `EngineSeized` | ReadElsewhere, ZeroAllowed | non | non | non | oui |
| `DamageWarning` | ReadElsewhere | non | non | `Dashboard.Values` (signal 28) | non (signal publié) |
| `ZoneWeight01` | — | oui | oui | non | calculé par l'hôte |

Dix feuilles ; deux issues déjà acquises (`ZoneWeight01`, `SplitterDetached`, `WingDetached` : trois lus par les deux) ; sept lus par aucun client.

## Arbitrage

Sept champs en issue L (aucun en M ni U), un seul texte pour les deux clients, deux lignes. Ligne 1 : `Dégâts  moteur {EngineDamage01×100:0} %  ·  liquide {CoolantFraction01×100:0} %  ·  crémaillère {RackOffsetRad en degrés:0.0}°  ·  roues cassées {BrokenWheelMask:0}  ·  moteur serré {oui|non}  ·  voyant {oui|non}`. Ligne 2 : `Écrasement (m)  ` suivi des dix `CrushMeters` à 0,000, séparés par deux espaces, dans l'ordre de `DamageZone` (valeurs brutes, aucun calcul). Pas de seuil, pas de couleur d'alerte. Les trois champs déjà lus (`ZoneWeight01`, `SplitterDetached`, `WingDetached`) restent à la scène.

## Surface d'affichage

- Godot : `Gameplay/FfbTelemetryHud.cs`, panneau « Télémétrie FFB » (bascule existante `ToggleHub`), deux `Label` ajoutés ; texte recomposé seulement si les octets de `view.Damage` ont changé (aucune allocation par image sinon).
- Unreal : `RacingHud.cpp` `DrawFfbPanel` (même panneau, bascule `IsTelemetryPanelVisible`), deux lignes ajoutées ; même texte, même recomposition à changement.
- Critère : surface qui lit déjà la vue, sans nouvelle touche.

## Dégâts des adversaires

`OpponentState` (Session) ne porte ni `DamageState` ni poids de zone ; `OpponentWorkers` ne calcule aucun dégât ; `OpponentPublisher` publie caisse et roues, `OpponentExtraView` la seule surface. `DamageMode` ne s'applique qu'à la voiture du joueur (`SimulationSetup.Damage`).

## Décisions utilisateur

- U1 : retirer de `DamageView` un champ en doublon (`CrushMeters`, `EngineDamage01`, `DamageWarning`, `RackOffsetRad`) : version d'API non réservée, disposition figée (100 octets), empreintes à régénérer. Non engagé : les sept champs sont affichés (issue L), donc aucun n'est en table `DecisionUtilisateur`.
- U2 : calculer les dégâts des adversaires dans la session et publier `ZoneWeights` et `DetachedMask` dans `OpponentExtraView` : coût du pas, banc obligatoire, empreinte du solveur, version d'API et export nouveaux. Non engagé.
