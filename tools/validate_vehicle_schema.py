"""Validates vehicle.json files against src/RacingGame.Client/vehicles/vehicle.schema.json.

Usage (requires the `jsonschema` package):
    python -I tools/validate_vehicle_schema.py [vehicle.json ...]

Without arguments, every src/RacingGame.Client/vehicles/*/vehicle.json is checked.
Prints one line per schema error and exits with 1 if any; prints nothing but "OK <path>" otherwise.
The schema is stricter than the loader on key names only (unknown keys are rejected); the loader
(`--check-vehicle <id>` of RacingGame.Physics.Headless) remains the authority on cross-field rules.
"""
import json
import sys
from pathlib import Path

from jsonschema import Draft202012Validator

VEHICLES = Path(__file__).resolve().parent.parent / "src" / "RacingGame.Client" / "vehicles"


def main(paths):
    schema = json.loads((VEHICLES / "vehicle.schema.json").read_text(encoding="utf-8"))
    Draft202012Validator.check_schema(schema)
    validator = Draft202012Validator(schema)
    failed = False
    for path in paths or sorted(VEHICLES.glob("*/vehicle.json")):
        document = json.loads(Path(path).read_text(encoding="utf-8"))
        errors = sorted(validator.iter_errors(document), key=lambda e: list(e.absolute_path))
        for error in errors:
            location = "/".join(str(part) for part in error.absolute_path) or "<root>"
            print(f"{path}: {location}: {error.message[:200]}")
        failed |= bool(errors)
        if not errors:
            print(f"OK {path}")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
