using RacingGame.HeaderGenerator;

// --check <fichier> : cible RgCheckFrameViewHeader au build de RacingGame.Host.Native (RG0004), code 1 si le fichier diffère.
// --check-vocab <rg_vocab.py> : code 1 si le fichier diffère du texte généré (garde-fou vocabulaire, tools/unreal/check-boundary.ps1).
// --write : régénère l'en-tête suivi et tools/unreal/rg_vocab.py ; ce projet ne dépend que du contrat et se construit donc quand l'en-tête est périmé.
switch (args)
{
    case ["--check", string path]:
        return NativeHeaderWriter.IsCurrent(path) ? 0 : 1;
    case ["--check-vocab", string vocabulary]:
        return VocabularyWriter.IsCurrent(vocabulary) ? 0 : 1;
    case ["--write"]:
        NativeHeaderWriter.Write();
        Console.WriteLine($"En-tête écrit : {NativeHeaderWriter.HeaderPath()}");
        VocabularyWriter.Write();
        Console.WriteLine($"Vocabulaire écrit : {VocabularyWriter.FilePath()}");
        return 0;
    default:
        Console.Error.WriteLine("usage : --check <rg_frame_view.h> | --check-vocab <rg_vocab.py> | --write");
        return 2;
}
