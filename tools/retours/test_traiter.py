import json
import subprocess
from pathlib import Path

import pytest

import traiter

HEAD = "a" * 40


def creer(racine: Path, nom: str, voix: bool = True, **contexte) -> Path:
    dossier = racine / nom
    dossier.mkdir(parents=True)
    donnees = {
        "version": 1, "createdAt": "2026-12-24T18:30:00+01:00", "vehicleId": "gt3", "stageId": "sebring",
        "commit": HEAD, "simulationHz": 1000, "markStep": 12345, "releaseStep": 16789, "lap": 2,
        "stationMeters": 1532.4, "speedKmh": 182.3, "gear": 4, "audio": "voix.wav" if voix else None,
        "replay": None, "capture": "capture.png",
        "others": [{"index": 3, "speedKmh": 170.0, "distanceMeters": 12.5}],
    }
    donnees.update(contexte)
    (dossier / "retour.json").write_text(json.dumps(donnees), encoding="utf-8")
    if voix:
        (dossier / "voix.wav").write_bytes(b"RIFF")
    return dossier


@pytest.fixture(autouse=True)
def depot_propre(monkeypatch):
    monkeypatch.setattr(traiter, "etat_depot", lambda depot=None: (HEAD, False))


def lancer(racine: Path, *arguments: str, transcrire=lambda wav: "Sous-virage au point de corde.") -> int:
    return traiter.main(["--dossier", str(racine), *arguments], transcrire=transcrire)


def test_transcrit_et_rapporte(tmp_path, capsys):
    dossier = creer(tmp_path, "20261224-183000_gt3_sebring")
    assert lancer(tmp_path) == 0
    assert (dossier / "texte.txt").read_text(encoding="utf-8") == "Sous-virage au point de corde.\n"
    sortie = capsys.readouterr().out
    for attendu in ("2026-12-24 18:30:00", "gt3", "sebring", "Tour : 2", "1532 m", "182 km/h", "12345",
                    "n° 3 à 12.5 m", "> Sous-virage au point de corde.", str(dossier / "voix.wav"), HEAD):
        assert attendu in sortie
    assert "Avertissement" not in sortie
    assert "absent (`capture.png` attendu)" in sortie
    assert (tmp_path / "rapport.md").read_text(encoding="utf-8").startswith("# Retours à traiter : 1")


def test_ne_retranscrit_pas(tmp_path, capsys):
    dossier = creer(tmp_path, "a")
    (dossier / "texte.txt").write_text("déjà là\n", encoding="utf-8")
    lancer(tmp_path, transcrire=lambda wav: pytest.fail("retranscription"))
    assert "> déjà là" in capsys.readouterr().out


def test_sans_whisper(tmp_path, capsys, monkeypatch):
    creer(tmp_path, "a")
    monkeypatch.setenv("RACINGGAME_WHISPER", str(tmp_path / "rien"))
    assert traiter.main(["--dossier", str(tmp_path)]) == 0
    sortie = capsys.readouterr().out
    assert "non transcrit" in sortie and "installer-whisper.ps1" in sortie
    assert not (tmp_path / "a" / "texte.txt").exists()


def test_echec_de_transcription_sans_texte_ecrit(tmp_path, capsys):
    creer(tmp_path, "a")

    def echouer(wav):
        raise traiter.TranscriptionImpossible("code 10")

    assert lancer(tmp_path, transcrire=echouer) == 0
    assert "échec de whisper : code 10" in capsys.readouterr().out
    assert not (tmp_path / "a" / "texte.txt").exists()


def test_valeurs_nulles_dossier_incomplet_et_illisible(tmp_path, capsys):
    creer(tmp_path, "a", voix=False, lap=None, stationMeters=None, speedKmh=None, others=None, commit=None)
    (tmp_path / "incomplet").mkdir()
    (tmp_path / "casse").mkdir()
    (tmp_path / "casse" / "retour.json").write_text("{", encoding="utf-8")
    assert lancer(tmp_path) == 0
    sortie = capsys.readouterr().out
    assert "Tour : inconnu" in sortie
    assert "appui court ou pas de micro" in sortie
    assert "commit du jeu inconnu" in sortie
    assert "Dossiers incomplets ignorés (sans retour.json) : 1" in sortie
    assert "**Illisible**" in sortie


def test_avertit_commit_et_depot_modifie(tmp_path, capsys, monkeypatch):
    creer(tmp_path, "a", commit="b" * 40)
    monkeypatch.setattr(traiter, "etat_depot", lambda depot=None: (HEAD, True))
    lancer(tmp_path)
    sortie = capsys.readouterr().out
    assert "diffère du HEAD" in sortie and "modifications non commitées" in sortie


def test_marquer_traite(tmp_path, capsys):
    creer(tmp_path, "a")
    creer(tmp_path, "b")
    assert lancer(tmp_path, "--marquer-traite", "a") == 0
    capsys.readouterr()
    lancer(tmp_path)
    sortie = capsys.readouterr().out
    assert "## a" not in sortie and "## b" in sortie
    lancer(tmp_path, "--tous")
    assert "## a (traité)" in capsys.readouterr().out


def test_marquer_traite_refuse_un_nom_inconnu(tmp_path):
    creer(tmp_path, "a")
    assert lancer(tmp_path, "--marquer-traite", "a", "..") == 2
    assert not (tmp_path / "a" / "traite.txt").exists()


def test_racine_suit_la_variable_du_jeu(tmp_path):
    assert traiter.racine_retours({"RACINGGAME_USERDATA": str(tmp_path)}) == tmp_path.resolve() / "retours"
    assert traiter.racine_retours({"APPDATA": str(tmp_path)}) == tmp_path / "RacingGame" / "retours"


def test_trouver_whisper_prefere_medium(tmp_path):
    assert traiter.trouver_whisper(tmp_path) is None
    (tmp_path / "bin").mkdir()
    for nom in ("bin/whisper-cli.exe", "ggml-small.bin"):
        (tmp_path / nom).write_bytes(b"")
    assert traiter.trouver_whisper(tmp_path)[1].name == "ggml-small.bin"
    (tmp_path / "ggml-medium.bin").write_bytes(b"")
    assert traiter.trouver_whisper(tmp_path)[1].name == "ggml-medium.bin"


def faux_whisper(vu: list, code=0, stdout=b"", stderr=b""):
    def lancer_faux(commande, **options):
        vu.append(Path(commande[1][1:]).read_bytes().split(b"\n"))
        return subprocess.CompletedProcess(commande, code, stdout, stderr)

    return lancer_faux


def test_appel_de_whisper(tmp_path):
    vu = []
    lancer_faux = faux_whisper(vu, stdout=" Le vibreur\r\n est très haut.\r\n".encode("utf-8"))
    texte = traiter.transcrire_whisper(tmp_path / "voix.wav", Path("cli"), Path("modele"), lancer_faux)
    assert texte == "Le vibreur est très haut."
    lignes = vu[0]
    assert lignes[lignes.index(b"-l") + 1] == b"fr"
    assert lignes[lignes.index(b"--prompt") + 1].decode("utf-8") == traiter.INVITE


@pytest.mark.parametrize("code, stderr", [(10, b"failed to process audio"), (0, b"error: failed to read audio file")])
def test_echec_de_whisper(tmp_path, code, stderr):
    with pytest.raises(traiter.TranscriptionImpossible):
        traiter.transcrire_whisper(
            tmp_path / "voix.wav", Path("cli"), Path("modele"), faux_whisper([], code=code, stderr=stderr)
        )


@pytest.mark.parametrize("invention", ["Sous-titres réalisés par la communauté d'Amara.org", "...", ""])
def test_sans_parole(tmp_path, invention):
    lancer_faux = faux_whisper([], stdout=invention.encode("utf-8"))
    assert traiter.transcrire_whisper(tmp_path / "voix.wav", Path("cli"), Path("modele"), lancer_faux) == ""
