# Prompt 09 — Grille spatiale des mobiles (conditionnelle)

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-banc.md](contrat-banc.md).

- Objectif : appliquer la règle de grille avec les mesures de l'Acquis du prompt 08. Verdict « inutile » : rien à coder, prompt `Fait` sans commit, Acquis « grille inutile : <max µs> ».
- Verdict « requise » : implémenter la grille du contrat.
- Fichiers de départ : `src/RacingGame.Session/MobileObjectWorld.cs` (constructeur ~21-48, `Reset` ~50-69, `Advance` ~95-123), `MobileObjectWorld.Contacts.cs` (`ContactCar` ~8-52, `ContactPair` ~87-151), `src/RacingGame.Physics.Headless/MobileObjectScenarios.cs`.
- Scénario : `GrilleIdentiqueBoucle` dans `MobileObjectScenarios.cs` : empreinte `BitHasher` d'une session Sebring de 20 s traversant les mobiles, `UseGrid` vrai contre faux, égale au bit.
- Ne pas modifier `BordDePisteScenarios.cs`, les autres scénarios ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`. Zéro allocation dans `Step`.
- Scénarios d'itération : `RG_ONLY=mobiles bord de piste|bord de piste|barrières pneus` ; banc du prompt 08 relancé sur le circuit en cause.
- Critère de sortie : scénarios verts, banc sous le seuil ; Acquis : µs avant / après.
