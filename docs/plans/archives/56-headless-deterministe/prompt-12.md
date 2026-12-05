# Prompt 12 — Banc : verdict en avertissement

Modèle : Sonnet, thinking low (changement borné du lanceur et des scripts)

Contrats à lire : [contrat-objectifs.md](contrat-objectifs.md), [contrat-lanceur.md](contrat-lanceur.md), [contrat-outils.md](contrat-outils.md), [contrat-regles.md](contrat-regles.md).

Décision de l'utilisateur : le verdict du banc est un avertissement, car il dépend de la charge de la machine.

- Un contrôle `Bench` hors seuil affiche `AVERT  <libellé> : <message>` et ne rend pas la passe `--bench` en échec (code 0). Seuils et messages inchangés. Résultats et comparaison distinguent PASS et AVERT.
- Restent en échec (code non nul) : erreur d'usage ou de chargement, aucun contrôle retenu par le filtre, processus de contrôle planté ou sans verdict.
- La suite bloquante ne change pas. Vérifier qu'aucune assertion indépendante de la machine (allocation, configuration des fréquences, logique) n'existe seulement dans le banc ; sinon l'ajouter aussi en contrôle bloquant.
- `verify.ps1` et `verify-quick.ps1` : afficher les lignes AVERT du banc et leur nombre, sans code d'échec.
- Mettre à jour `contrat-lanceur.md`, `contrat-outils.md` et `contrat-regles.md` : un AVERT de cadence se signale dans le compte rendu et se confirme sur machine au repos ; la règle des fréquences impératives et des tolérances non élargies demeure.
- Validation : un seuil forcé temporairement (non commité) montre AVERT et code 0 ; un filtre sans correspondance échoue toujours. Machine chargée : ne pas traiter un AVERT comme une régression, ne rien corriger sur la cadence FFB.
