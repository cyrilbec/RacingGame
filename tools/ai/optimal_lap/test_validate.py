import json
import shutil
import sys
from pathlib import Path

import pytest

sys.path.insert(0, str(Path(__file__).resolve().parent))
import cli  # noqa: E402
import identify as idf  # noqa: E402
import model as M  # noqa: E402
import validate as val  # noqa: E402

EXAMPLES = sorted(p for p in (Path(__file__).resolve().parent / "examples").iterdir() if p.is_dir())


@pytest.fixture(scope="module", params=EXAMPLES, ids=lambda p: p.name)
def identified(request, tmp_path_factory):
    folder = tmp_path_factory.mktemp(request.param.name)
    for f in request.param.iterdir():
        shutil.copy(f, folder)
    idf.identify(folder)
    return folder


def test_examples_are_small():
    assert len(EXAMPLES) == 2
    for ex in EXAMPLES:
        assert sum(f.stat().st_size for f in ex.iterdir()) < 40_000, ex.name


def test_ggv_within_tolerance(identified):
    rows = val.validate(identified)
    assert len(rows) == 12  # 4 vitesses x (ayMax, axMax, axMin)
    bad = [r for r in rows if r["relError"] > val.TOLERANCE]
    assert not bad, val.report(rows)


def test_cli_validate_exit_codes(identified, capsys):
    assert cli.main(["validate", str(identified)]) == 0
    assert "OK" in capsys.readouterr().out
    # un modele degrade (pneus avant 25 % trop adherents) doit echouer : code 1 et tableau des ecarts
    path = identified / "model.json"
    original = path.read_text()
    mdl = json.loads(original)
    mdl["tires"]["front"]["lateral"]["mu0"] *= 1.25
    mdl["tires"]["rear"]["lateral"]["mu0"] *= 1.25
    path.write_text(json.dumps(mdl))
    try:
        assert cli.main(["validate", str(identified)]) == 1
        assert "> 3 %" in capsys.readouterr().out
    finally:
        path.write_text(original)


def test_envelope_monotonic_physics(identified):
    env = val.Envelope(json.loads((identified / "model.json").read_text()))
    ay = [env.lateral(v) for v in (20, 35, 50, 65)]
    assert all(14.0 < a < 22.0 for a in ay)
    assert env.accel(20) > env.accel(50) > env.accel(65) > 0
    assert env.brake(20) < 0 and env.brake(65) < 0


def test_pair_loads_conserve_and_stay_positive():
    for axle, transfer in ((6000.0, 1000.0), (6000.0, 9000.0), (6000.0, -9000.0), (6000.0, 0.0)):
        left, right = M.pair_loads(axle, transfer)
        assert float(left) >= 0.0 and float(right) >= 0.0
        assert float(left) + float(right) == pytest.approx(axle)
    left, right = M.pair_loads(6000.0, 1000.0)
    assert float(right) - float(left) == pytest.approx(1000.0)


def test_loads_retention_reduces_downforce_under_manoeuvre():
    geo = {"massKg": 1300.0, "frontWeightFraction": 0.45, "cogHeightMeters": 0.44, "wheelbaseMeters": 2.5,
           "rollStiffnessFrontFraction": 0.55, "frontTrackMeters": 1.6, "rearTrackMeters": 1.6}
    aero = {"cdFront": 0.5, "cdRear": 0.6, "cDrag": 0.6}
    loads = {"retentionFront": 0.5, "retentionRear": 0.5, "longTransferScale": 1.0, "deficitFront": 0.0, "deficitRear": 0.0}
    straight = sum(float(x) for x in M.wheel_loads(60.0, 0.0, 0.0, 0.0, 0.0, geo, aero, loads))
    braking = sum(float(x) for x in M.wheel_loads(60.0, -16.0, 0.0, 0.0, 0.0, geo, aero, loads))
    assert straight == pytest.approx(geo["massKg"] * M.G + 1.1 * 3600.0, rel=1e-3)
    assert braking < straight - 1000.0
