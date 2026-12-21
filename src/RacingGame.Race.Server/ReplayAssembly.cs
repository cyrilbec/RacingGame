using System.Security.Cryptography;
using RacingGame.Race.Protocol;

namespace RacingGame.Race.Server;

/// <summary>Où en est la réception du replay d'un participant (contrat-verification.md, section 1).</summary>
public enum AssemblyState : byte
{
    /// <summary>Rien reçu.</summary>
    Empty = 0,
    /// <summary>Des morceaux arrivent.</summary>
    Receiving = 1,
    /// <summary>Tous les morceaux et le SHA-256 sont reçus et concordent : <see cref="ReplayAssembly.File"/> est prêt.</summary>
    Complete = 2,
    /// <summary>Taille annoncée au-delà de <see cref="ReplayPayloads.MaxTotalBytes"/> (<see cref="RaceEventKind.LapsUnverified"/> avec <c>Value</c> = 1).</summary>
    TooBig = 3,
    /// <summary>Morceaux incohérents, fichier incomplet ou SHA-256 faux (<see cref="RaceEventKind.LapsUnverified"/> avec <c>Value</c> = 2).</summary>
    Rejected = 4,
}

/// <summary>
/// Assemble le replay d'un participant à partir des morceaux du canal fiable (ordre d'émission, mais le décalage fait foi : un morceau en double est ignoré). Le tampon est
/// pris à la taille annoncée par le premier morceau.
/// </summary>
public sealed class ReplayAssembly
{
    private byte[]? _buffer;
    private bool[]? _got;
    private int _total, _chunks, _gotCount;
    private long _doneStep = long.MinValue;
    // SHA-256 tenu au fil des morceaux reçus dans l'ordre : le pas du ReplayDone n'a plus qu'à le finir (hacher le fichier entier dans un pas du serveur dépasse sa période).
    private IncrementalHash? _hash;
    private int _hashed;

    public AssemblyState State { get; private set; }

    /// <summary>Pas annoncé par <see cref="PayloadKind.ReplayDone"/> (en pas du serveur) : le nombre de pas du replay, décalé par l'horloge du client.</summary>
    public long DoneStep => _doneStep;

    /// <summary>Le fichier assemblé, valable quand l'état est <see cref="AssemblyState.Complete"/>.</summary>
    public byte[] File => State == AssemblyState.Complete ? _buffer! : throw new InvalidOperationException("Le replay n'est pas complet.");

    /// <summary>Octets annoncés par le premier morceau.</summary>
    public int Total => _total;

    public int ReceivedChunks => _gotCount;

    public void Reset()
    {
        _buffer = null;
        _got = null;
        _total = _chunks = _gotCount = 0;
        _doneStep = long.MinValue;
        _hash?.Dispose();
        _hash = null;
        _hashed = 0;
        State = AssemblyState.Empty;
    }

    /// <summary>Un <see cref="PayloadKind.ReplayChunk"/> ; sans effet une fois l'assemblage terminé ou refusé.</summary>
    public void OnChunk(ReadOnlySpan<byte> payload)
    {
        if (State is not (AssemblyState.Empty or AssemblyState.Receiving)) return;
        if (!ReplayPayloads.TryReadChunk(payload, out int offset, out int total, out ReadOnlySpan<byte> data))
        {
            State = AssemblyState.Rejected;
            return;
        }
        if (_buffer is null)
        {
            if (total > ReplayPayloads.MaxTotalBytes)
            {
                State = AssemblyState.TooBig;
                return;
            }
            _total = total;
            _chunks = (total + ReplayPayloads.ChunkBytes - 1) / ReplayPayloads.ChunkBytes;
            _buffer = new byte[total];
            _got = new bool[_chunks];
            State = AssemblyState.Receiving;
        }
        // Les morceaux ont la taille fixe du protocole, sauf le dernier ; tout autre découpage est refusé.
        int index = offset / ReplayPayloads.ChunkBytes;
        int expected = Math.Min(ReplayPayloads.ChunkBytes, _total - offset);
        if (total != _total || offset % ReplayPayloads.ChunkBytes != 0 || index >= _chunks || data.Length != expected)
        {
            State = AssemblyState.Rejected;
            return;
        }
        if (_got![index]) return;
        _got[index] = true;
        _gotCount++;
        data.CopyTo(_buffer.AsSpan(offset));
        if (offset == _hashed)
        {
            _hash ??= IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            // Le morceau attendu, puis ceux déjà reçus en avance qui le suivent.
            while (_hashed < _total && _got![_hashed / ReplayPayloads.ChunkBytes])
            {
                int length = Math.Min(ReplayPayloads.ChunkBytes, _total - _hashed);
                _hash.AppendData(_buffer, _hashed, length);
                _hashed += length;
            }
        }
    }

    /// <summary>Le <see cref="PayloadKind.ReplayDone"/> : l'assemblage est terminé si tous les morceaux sont là et si le SHA-256 est celui du fichier.</summary>
    public void OnDone(long step, ReadOnlySpan<byte> sha256)
    {
        if (State is not (AssemblyState.Empty or AssemblyState.Receiving)) return;
        Span<byte> actual = stackalloc byte[32];
        bool complete = _buffer is not null && _gotCount == _chunks && sha256.Length == ReplayPayloads.DoneBytes;
        if (complete && _hash is not null && _hashed == _total) _hash.GetHashAndReset(actual);
        else if (complete) SHA256.HashData(_buffer!, actual);
        if (!complete || !CryptographicOperations.FixedTimeEquals(actual, sha256))
        {
            State = AssemblyState.Rejected;
            return;
        }
        _doneStep = step;
        State = AssemblyState.Complete;
    }

    /// <summary>Rend le tampon à l'appelant (qui en devient propriétaire) et repart à vide.</summary>
    public byte[] Take()
    {
        byte[] file = File;
        Reset();
        return file;
    }
}
