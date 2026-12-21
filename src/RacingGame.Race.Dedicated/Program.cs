using System.Text;
using RacingGame.Race.Dedicated;

// UTF-8 pour que les libellés accentués survivent à la redirection de la sortie.
Console.OutputEncoding = Encoding.UTF8;

string path = args.Length > 0 ? args[0] : ServerConfig.DefaultFile;
if (args.Length > 1 || path is "-h" or "--help" or "/?")
{
    Console.Error.WriteLine("Usage : RacingGame.Race.Dedicated [server.json]  (arrêt : Ctrl+C ou la ligne « q » sur l'entrée standard)");
    return 2;
}
if (!ServerConfig.TryLoad(path, out ServerConfig config, out string error))
{
    Console.Error.WriteLine(error);
    return 2;
}

using CancellationTokenSource stop = new();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    stop.Cancel();
};
// Signal simulé par les tests et les gestionnaires de services : la ligne « q » sur l'entrée standard. Une entrée fermée n'arrête rien.
Thread input = new(() =>
{
    while (Console.In.ReadLine() is { } line)
        if (line.Trim().Equals("q", StringComparison.OrdinalIgnoreCase)) { stop.Cancel(); return; }
}) { IsBackground = true, Name = "stdin" };
input.Start();

using DedicatedServer server = DedicatedServer.Create(config, Console.WriteLine);
Console.WriteLine($"Écoute : {config.Bind}:{server.Port}");
Console.WriteLine($"Code de connexion : {server.ConnectionCode}");
DedicatedLoop loop = new(server);
loop.Run(stop.Token, status => Console.WriteLine(
    $"pas {status.Step} | humains {status.Humans} | phase {status.Phase} | retard abandonné {status.AbandonedSteps} pas"));
Console.WriteLine("Arrêt.");
return 0;
