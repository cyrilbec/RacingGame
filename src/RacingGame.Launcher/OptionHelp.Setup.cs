namespace RacingGame.Launcher;

// Aide de la page « Réglages » : une phrase par réglage, l'effet au volant. Les identifiants sont ceux des options « setup.* ».
internal static partial class OptionHelp
{
    private static readonly Dictionary<string, string> SetupTexts = BuildSetupTexts();

    private static Dictionary<string, string> BuildSetupTexts()
    {
        Dictionary<string, string> texts = new()
        {
            ["setup.profile"] = "Réglage de cette voiture sur ce circuit. « Origine » est la voiture telle que livrée et ne se modifie pas : enregistrez-la sous un nom pour la régler.",
            ["setup.name"] = "Nom donné au réglage créé par « Enregistrer sous ce nom » (40 caractères au plus). Vide : « Réglage 1 », « Réglage 2 »…",
            ["setup.saveAs"] = "Enregistre une copie du réglage choisi sous le nom ci-dessus et la choisit.",
            ["setup.duplicate"] = "Enregistre une copie du réglage choisi sous le même nom suivi de « (copie) » et la choisit.",
            ["setup.delete"] = "Supprime le réglage choisi pour cette voiture et ce circuit ; l'origine est rechoisie.",
            ["setup.reset"] = "Remet toutes les valeurs du réglage choisi à celles d'origine, sans le supprimer.",
            ["setup.value.finalDriveRatio"] = "Un rapport final plus grand (plus court) donne de meilleures reprises et une vitesse de pointe plus basse ; plus petit (plus long), l'inverse.",
            ["setup.value.rearWingPercent"] = "Plus d'appui à l'arrière rend la voiture plus stable à haute vitesse et en sortie de courbe, au prix de plus de traînée et d'une vitesse de pointe plus basse.",
            ["setup.value.diffPreloadNm"] = "Plus de précharge verrouille davantage le différentiel arrière même au relâché : plus de stabilité à l'entrée de courbe mais plus de sous-virage ; moins, la voiture tourne mieux mais patine d'une roue en sortie.",
            ["setup.value.brakeBiasFrontPercent"] = "Plus de freinage à l'avant stabilise la voiture au freinage mais fait sous-virer à l'inscription et bloquer les roues avant ; moins, elle tourne mieux mais l'arrière peut se bloquer (la répartition en roulant se règle en jeu).",
        };
        foreach ((string axle, string word, string opposite) in new[] { ("Front", "avant", "arrière"), ("Rear", "arrière", "avant") })
        {
            texts[$"setup.value.tirePressure{axle}Kpa"] = $"Pression des pneus {word} à froid, à 20 °C : plus haute, la voiture est plus vive et roule mieux mais adhère moins à froid et use le centre de la bande ; plus basse, elle adhère davantage mais le pneu chauffe et se déforme.";
            texts[$"setup.value.spring{axle}NPerMm"] = $"Un ressort {word} plus raide rend la voiture plus précise et plus stable sous l'appui aérodynamique mais plus nerveuse sur les bosses et les vibreurs ; plus souple, elle adhère mieux sur sol dégradé mais roule et tangue davantage.";
            texts[$"setup.value.heaveSpring{axle}NPerMm"] = $"Le troisième ressort {word} plus raide limite l'enfoncement du train au freinage et à haute vitesse et garde l'appui stable, mais durcit la voiture sur les bosses franches.";
            texts[$"setup.value.antiRoll{axle}NPerMm"] = $"Une barre antiroulis {word} plus raide réduit le roulis mais fait perdre de l'adhérence à ce train : plus raide à l'avant, la voiture sous-vire davantage ; plus raide à l'arrière, elle survire davantage ({opposite} : l'inverse).";
            texts[$"setup.value.damperSlowCompression{axle}NsPerMeter"] = $"Freine l'écrasement lent du train {word} (transferts de charge, roulis) : plus fort, la caisse réagit plus sèchement mais reste mieux contrôlée.";
            texts[$"setup.value.damperFastCompression{axle}NsPerMeter"] = $"Freine les chocs rapides sur le train {word} (vibreurs, bosses vives) : plus fort, la roue encaisse plus durement et la voiture saute davantage sur les vibreurs.";
            texts[$"setup.value.damperSlowRebound{axle}NsPerMeter"] = $"Freine la détente lente du train {word} : plus fort, la caisse revient plus lentement et le train reste collé au sol mais peut s'affaisser dans les enchaînements.";
            texts[$"setup.value.damperFastRebound{axle}NsPerMeter"] = $"Freine la détente rapide du train {word} après un choc : plus fort, la roue suit moins vite le sol sur les bosses et perd de l'adhérence.";
            texts[$"setup.value.camber{axle}Deg"] = $"Plus de carrossage négatif sur le train {word} donne plus d'adhérence en courbe, mais moins en freinage et en accélération en ligne droite et une usure plus forte du bord intérieur des pneus.";
            texts[$"setup.value.toe{axle}Deg"] = $"Un pincement {word} positif (convergent) stabilise la voiture en ligne droite mais la rend moins vive à l'inscription ; négatif (divergent), l'entrée en courbe est plus vive mais la voiture est plus nerveuse en ligne droite.";
            texts[$"setup.value.rideHeight{axle}Mm"] = $"Décale la hauteur de référence de l'aérodynamique à l'{word} : plus bas, plus d'appui jusqu'au décrochage près du sol ; plus haut, moins d'appui et un fond moins sensible (la géométrie de suspension et le centre de gravité ne changent pas).";
        }

        return texts;
    }
}
