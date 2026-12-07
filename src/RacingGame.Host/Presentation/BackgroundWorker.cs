namespace RacingGame.Host;

/// <summary>
/// Travailleur réutilisable pour les calculs d'arrière-plan lancés depuis <c>Tick</c> : un fil, une action fixée à la construction, aucun objet par
/// lancement (ni <c>Task</c>, ni fermeture). Les paramètres du calcul sont déposés dans des champs du propriétaire avant <see cref="Run"/>, le résultat
/// est lu après <see cref="IsIdle"/> ; le fil démarre au premier lancement.
/// </summary>
internal sealed class BackgroundWorker : IDisposable
{
    private readonly Action _work;
    private readonly string _name;
    private readonly SemaphoreSlim _signal = new(0);
    private Thread? _thread;
    private volatile bool _idle = true, _stop;
    private volatile Exception? _failure;

    public BackgroundWorker(Action work, string name)
    {
        _work = work;
        _name = name;
    }

    /// <summary>Aucun calcul en cours ni en attente : le résultat du dernier <see cref="Run"/> est lisible.</summary>
    public bool IsIdle => _idle;

    /// <summary>Exception du dernier calcul (<see langword="null"/> s'il a abouti) ; valable quand <see cref="IsIdle"/>.</summary>
    public Exception? Failure => _failure;

    /// <summary>Lance le calcul ; ne fait rien si le précédent n'est pas fini ou après <see cref="Dispose"/>.</summary>
    public bool Run()
    {
        if (!_idle || _stop) return false;
        _failure = null;
        _idle = false;
        if (_thread is null)
        {
            _thread = new Thread(Loop) { IsBackground = true, Name = _name };
            _thread.Start();
        }
        _signal.Release();
        return true;
    }

    private void Loop()
    {
        while (true)
        {
            _signal.Wait();
            if (_stop) return;
            try { _work(); }
            catch (Exception exception) { _failure = exception; }
            _idle = true;
        }
    }

    public void Dispose()
    {
        _stop = true;
        _signal.Release();
    }
}
