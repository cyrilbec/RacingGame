# Prompt 01 — Phase 1 · Référence instrumentée

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-mesures.md](contrat-mesures.md).

Partir de tools/rf2/rf2_journal.py (record), tools/rf2/rf2_compare.py (corner_metrics, lag_seconds) et tests/RacingGame.Reference.Tests/Lents/FfbIndyTests.cs (CompareCasterAndBalance). Relever la version du moteur et les paramètres effectivement chargés, y compris poids de direction, pneus, masse, push-to-pass et hybride. Distinguer le scénario historique à 1 000 Hz de la chaîne de jeu à 2 000 Hz.

Reproduire G1, R1 puis R2. Capturer séparément colonne, commande et contact. Conserver un passage réservé hors calage. Vérifier deux répétitions exactes à entrées fixes et un cas miroir. Pour rF2, vérifier les fréquences observées et canaux disponibles. Si le matériel manque, indiquer les cases vides et poursuivre les mesures internes.

Itération sur reference, filtre FfbIndy. Livrer le manifeste, les agrégats, les régimes comparables, les limites de mesure et la liste des écarts classés par origine probable. Ne modifier aucun paramètre physique.
