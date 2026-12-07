namespace RacingGame.Host;

/// <summary>Lecture du chrono de spéciale publié, côté hôte : le contrat n'expose que l'état, les drapeaux et les valeurs.</summary>
internal static class StageViewReads
{
    extension(StageView stage)
    {
        internal bool IsRunning => stage.State == 1;

        internal bool IsFinished => stage.State == 2;

        internal bool SimulationActive => (stage.Flags & 4) != 0;

        /// <summary>Écart au meilleur tour ; null sans référence.</summary>
        internal double? Delta => (stage.Flags & 1) != 0 ? stage.DeltaSeconds : null;

        /// <summary>Meilleur temps ; null sans temps.</summary>
        internal double? Best => (stage.Flags & 2) != 0 ? stage.BestSeconds : null;
    }
}
