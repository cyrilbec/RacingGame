# Journal de télémétrie rFactor 2

`rf2_journal.py` enregistre la télémétrie de la voiture du joueur dans rFactor 2 : couple de la colonne de direction, angle du volant, accélérations, efforts et charges des quatre pneus, sortie du retour de force. Le journal sert de **référence de simulation** pour régler une voiture de RacingGame (bandes du banc de limite, cibles du retour de force). Ce n'est pas une mesure réelle : une cible qui en vient porte la confiance `estimate`, jamais `sourced`.

Windows uniquement, Python 3 sans paquet supplémentaire. Le script ne fait que lire la mémoire partagée : il n'envoie rien à rF2.

## 1. Installer le plugin de mémoire partagée

Le script lit les données publiées par le plugin « rF2 Shared Memory Map » (TheIronWolf). Si SimHub ou CrewChief est installé, le plugin l'est souvent déjà : passer au contrôle (étape 3).

1. Télécharger `rf2_sm_tools_3.7.15.1.zip` depuis la page du projet : <https://github.com/TheIronWolfModding/rF2SharedMemoryMapPlugin> (section « Download »).
2. Copier `rFactor2SharedMemoryMapPlugin64.dll` dans `<rFactor 2>\Bin64\Plugins\`.

## 2. Activer le plugin

Dans `<rFactor 2>\UserData\player\CustomPluginVariables.json`, l'entrée du plugin doit valoir :

```json
"rFactor2SharedMemoryMapPlugin64.dll": {
  " Enabled": 1,
  "UnsubscribedBuffersMask": 160
}
```

Garder les autres clés déjà présentes. Le masque des tampons coupés (UnsubscribedBuffersMask) ne doit contenir ni 1 (télémétrie), ni 2 (classements), ni 16 (retour de force) ; 160 (graphismes et météo coupés) convient. Relancer rF2 après la modification.

## 3. Contrôler avant de rouler

Lancer rF2, monter dans la voiture en piste, puis depuis la racine du dépôt :

```powershell
python -I tools/rf2/rf2_journal.py --check
```

Pendant 10 s, le script affiche la voiture, le circuit, la vitesse, l'angle du volant, le couple de colonne et les charges avant. Tourner le volant et rouler un peu : l'angle et le couple doivent bouger. La dernière ligne doit être « Disposition cohérente : prêt à enregistrer. » Sinon, ne pas enregistrer et transmettre la sortie : la version du plugin ne correspond pas à la disposition attendue (3.7.15.x).

## 4. Enregistrer

```powershell
python -I tools/rf2/rf2_journal.py --note "IR18 road, Sebring, réglage par défaut, FFB mult 1.0"
```

Le script attend rF2 s'il n'est pas lancé, n'enregistre que lorsque tu es dans la voiture (pas dans les menus) et s'arrête par Ctrl+C (ou `--duree <secondes>`). Les fichiers vont dans `artifacts/rf2-journal/<horodatage>/` (`--sortie` pour un autre dossier).

Conditions :

- **Voiture** : Dallara IR18, configuration circuit routier, réglage par défaut, pneus primaires, demi-plein.
- **Circuit** : un circuit présent aussi dans RacingGame si tu l'as dans rF2 (Sebring, Imola, Long Beach, Road Atlanta ou Daytona), sinon un circuit routier sec quelconque. Session d'essai seul, piste sèche, sans IA.
- **Note** : circuit, réglage, et tes réglages de retour de force rF2 (multiplicateur de la voiture, lissage). Le couple de colonne n'en dépend pas, la valeur de sortie oui.

Manœuvres, dans l'ordre, une dizaine de minutes en tout :

1. Trois tours à rythme normal.
2. Un virage rapide à rayon constant pris trois fois en augmentant la vitesse à chaque passage, jusqu'au sous-virage.
3. Un virage lent poussé jusqu'au sous-virage, puis un autre en remettant franchement les gaz jusqu'à ce que l'arrière glisse.
4. Deux freinages appuyés en ligne droite depuis la vitesse de pointe, dont un jusqu'au blocage des roues avant.
5. Un passage sur un vibreur à vitesse moyenne.

## Contenu du journal

| Fichier | Contenu |
| --- | --- |
| `telemetrie.csv` | Une ligne par mise à jour de la télémétrie (50 Hz côté plugin) : temps, position, vitesses et accélérations locales, entrées, angle du volant (`volant_brut` × rotation / 2), couple de colonne (`couple_colonne_nm`), hauteurs, appuis, puis par roue (`av_g`, `av_d`, `ar_g`, `ar_d`) charge, efforts, vitesses à l'empreinte et au sol, carrossage, pincement, glisse, débattement, pression et températures. |
| `ffb.csv` | Valeur de sortie du retour de force de rF2 (`valeur_ffb`, après ses réglages ; 400 Hz côté plugin), une ligne à chaque changement. |
| session.json | Voiture, circuit, rotation du volant, montes, note, tailles de structures, cadences et maxima mesurés, alertes. |

Les deux CSV partagent l'horloge `t_s`. Les valeurs sont brutes, dans le repère de rF2 : x vers la gauche, y vers le haut, z vers l'arrière ; volant de -1 (gauche) à 1 (droite). Le signe du couple de colonne se déduit des données (corrélation avec l'accélération latérale). La télémétrie à 50 Hz suffit pour les courbes établies (couple selon l'accélération latérale, chute à la limite, angle de volant) ; les transitoires rapides ne s'en déduisent que par `ffb.csv`.

Disposition mémoire reprise de `Include/rF2State.h` du plugin (alignement 4 octets, chaque tampon précédé de deux compteurs de version). La fin de la structure de télémétrie (batterie, moteur électrique) diffère entre versions du plugin ; elle est lue comme un bloc opaque de même taille, et le contrôle de vraisemblance porte sur les roues, situées après.

## Rejouer un journal dans RacingGame

Commandes (depuis la racine du dépôt) :

```powershell
dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles content/vehicles `
  --rf2-replay <dossier_journal> --vehicle indycar_2026_road [--lap N] [--out fichier.csv] [--passes N] [--grip-margin 0.95]
python tools/rf2/rf2_compare.py <dossier_journal> <replay.csv> [--lap N]
```

- Le mode `--rf2-replay` (`Rf2JournalReplay.cs`) choisit le tour complet le plus rapide (sauf `--lap`), en tire la trajectoire (x, z de rF2 vers le plan du jeu), la vitesse, le rapport et les pédales par abscisse curviligne `s` (pas 0,5 m), puis conduit la voiture à 1 000 Hz sur sol plat sec, pneus préchauffés (`TireStartConditions.Optimal`). Le tour commence au point le plus lent, après 250 m de ligne droite d'élan. Sortie par défaut : `artifacts/rf2-replay/<véhicule>-<dossier du journal>-tour<N>.csv` et un fichier `.reference.csv` voisin (trajectoire et vitesse tenable utilisées).
- Trajectoire : X = x, Y = ±z, le signe étant choisi pour que le tour ne soit pas en miroir (le volant rF2 est positif à droite). Le raccord de la ligne d'arrivée, qui n'est pas au même endroit d'un tour à l'autre, est résorbé sur les 100 m qui précèdent.
- Pilote : retour d'état sur l'écart latéral et le cap de la trajectoire (courbure en anticipation), intégrale sur la courbure réelle (apprend le sous-virage), contre-braquage au-delà de 8° de dérapage, gaz retirés quand les roues arrière patinent (la voiture n'a pas d'antipatinage). Vitesse : PI sur les gaz et frein proportionnel vers la vitesse tenable.
- Vitesse tenable : vitesse rF2 bornée par l'enveloppe mesurée de la voiture (`CalibrationScenarios.MeasureEnvelope`, pneus préchauffés : adhérence latérale, freinage, accélération, avec ellipse de frottement), l'adhérence latérale multipliée par `--grip-margin` (0,95 par défaut). Si la voiture ne peut pas tenir la vitesse rF2, la cible baisse ; le compte rendu final donne la longueur du tour concernée et la durée des deux tours. En cas de tête-à-queue ou d'écart de plus de 3 m, la passe est refaite avec une cible abaissée (au plus `--passes`, 8 par défaut).
- CSV de rejeu : `s_m, t_s, vitesse_kmh, cible_kmh, rapport, gaz, frein, angle_volant_deg, angle_roue_av_deg, couple_colonne_nm` (couple physique de colonne du solveur, positif à gauche), `ay_mps2, ax_mps2` (repère voiture, ay positif à gauche), `charge_av_n`, `derive_av_deg`, `ecart_lateral_m` (positif à gauche de la trajectoire), puis `pos_x_m, pos_y_m, lacet_rads`.
- `rf2_compare.py` reconstruit la même trajectoire (même `s`, vérifiée contre le `.reference.csv`), détecte les virages de rF2 (|a_y| lissé sur 0,5 s au-dessus de 1 g), et imprime par virage : vitesse, |a_y| max, couple de colonne lissé max, couple au pic de a_y rapporté au max (L9), angle volant au pic, rapport de direction effectif (angle volant / pincement moyen avant pour rF2, angle volant / angle de roue pour le jeu) et couple au pivot (colonne × rapport effectif). La synthèse donne les médianes des rapports jeu / rF2, la corrélation et l'écart RMS du couple lissé sur le tour, et le retard du couple sur a_y de chaque côté.

Limites : sol plat, sans bosses ni dévers ; pilote automatique (la voiture ne suit pas exactement la ligne ni la vitesse de rF2, d'où l'intérêt de l'écart de vitesse imprimé) ; l'accélération, le freinage et l'adhérence du jeu bornent la vitesse, donc les virages ne sont pas pris à la même vitesse ni au même |a_y| qu'en rF2 ; un seul tour, une seule voiture à la fois ; le couple de rF2 est lu tel qu'il est dans le journal (valeur brute du plugin).
