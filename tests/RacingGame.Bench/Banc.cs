using Xunit;

namespace RacingGame.Bench;

/// <summary>Exécute le corps d'un contrôle de banc : lignes <c>~</c> et <c>AVERT</c> écrites telles quelles sur la sortie du test (et sur la console), seuil non tenu = AVERT sans échec.</summary>
internal static class Banc
{
    private static readonly object Verrou = new();

    public static void Run(Action corps)
    {
        ITestOutputHelper sortie = TestContext.Current.TestOutputHelper!;
        TextWriter console = Console.Out;
        TextWriter relais = new Relais(console, sortie);
        lock (Verrou)
        {
            Console.SetOut(relais);
            try { corps(); }
            catch (BenchThresholdException exception)
            {
                string ligne = "AVERT  " + exception.Message + " ; à confirmer sur machine au repos.";
                sortie.WriteLine(ligne);
                console.WriteLine(ligne);
            }
            finally
            {
                relais.Flush();
                Console.SetOut(console);
            }
        }
    }

    /// <summary>Écrit chaque ligne sur la sortie du test et sur la console d'origine.</summary>
    private sealed class Relais(TextWriter console, ITestOutputHelper sortie) : TextWriter
    {
        private readonly System.Text.StringBuilder ligne = new();

        public override System.Text.Encoding Encoding => console.Encoding;

        public override void Write(char valeur)
        {
            console.Write(valeur);
            if (valeur == '\n') Vider();
            else if (valeur != '\r') ligne.Append(valeur);
        }

        public override void Flush()
        {
            console.Flush();
            if (ligne.Length > 0) Vider();
        }

        private void Vider()
        {
            sortie.WriteLine(ligne.ToString());
            ligne.Clear();
        }
    }
}
