# Prompt 09 — Rendu des débris sur la piste

Modèle : Haiku, thinking low

Étendre la surcouche de gomme du chantier gomme-piste (son prompt 06 : shader transparent sur les triangles `Asphalt` et `Curb`) avec un canal `debris`. Ce canal ajoute une texture granuleuse procédurale, brun-gris pour la terre et le gravier, à alpha `0,7 · debris` et rugosité élevée. L'instantané `RubberSnapshot` passe à trois octets par cellule ou ajoute un tableau parallèle ; garder la compatibilité avec le lecteur existant. Vérification Godot ciblée avec le script de vérification de la surcouche de gomme-piste, complété. Doc : section rendu correspondante. Essai en jeu restant à signaler : sortie dans l'herbe puis retour en piste.
