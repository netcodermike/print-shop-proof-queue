"""Verify sample output and malformed inputs with an already built project."""
import json
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory

ROOT = Path(__file__).resolve().parent
COMMAND = ["dotnet", str(ROOT / "bin/Release/net8.0/App.dll")]


def run(path, expected_code=0):
    result = subprocess.run([*COMMAND, str(path)], cwd=ROOT, text=True, capture_output=True)
    assert result.returncode == expected_code, (result.returncode, result.stdout, result.stderr)
    return json.loads(result.stdout) if expected_code == 0 else result.stderr.strip()


def variant(data, expected_code=0, files=None):
    with TemporaryDirectory() as directory:
        path = Path(directory) / "input.json"
        path.write_text(json.dumps(data), encoding="utf-8")
        for name, contents in (files or {}).items():
            (path.parent / name).write_text(contents, encoding="utf-8")
        return run(path, expected_code)


sample = json.loads((ROOT / "sample.json").read_text(encoding="utf-8"))
report = run(ROOT / "sample.json")
assert variant({}, 2), "Expected a clear error for missing input fields"

assert report["lateCount"] == 2 and report["totalLateMinutes"] == 7 and report["lastFinishMinute"] == 23
assert [(row["id"], row["station"], row["startMinute"], row["finishMinute"])
        for row in report["assignments"]] == [("catalog", 1, 5, 15), ("tickets", 2, 5, 11),
                                              ("jacket", 2, 11, 15), ("foil insert", 1, 15, 23)]
for row in report["assignments"]:
    assert row["startMinute"] >= row["readyMinute"]
    assert row["lateMinutes"] == max(0, row["finishMinute"] - row["dueMinute"])
empty = variant({"stationCount": 2, "jobs": []})
assert empty["lastFinishMinute"] == 0 and empty["assignments"] == []
future = variant({"stationCount": 3, "jobs": [
    {"id": str(i), "readyMinute": 15, "dueMinute": 30, "durationMinutes": 3} for i in range(4)]})
assert [row["startMinute"] for row in future["assignments"]] == [15, 15, 15, 18]
assert [row["station"] for row in future["assignments"]] == [1, 2, 3, 1]
assert "positive durations" in variant({**sample, "jobs": [{**sample["jobs"][0], "durationMinutes": 0}]}, 2)
assert "between 1 and 50" in variant({**sample, "stationCount": 0}, 2)
print("Sample, edge case and invalid input checks passed.")

root = Path(__file__).resolve().parent
with TemporaryDirectory() as directory:
    path = Path(directory) / "case.json"
    data = json.loads((root / "sample.json").read_text(encoding="utf-8"))
    data.update({'stationCount': 1, 'jobs': [{'id': 'a', 'readyMinute': 0, 'dueMinute': 3, 'durationMinutes': 5}, {'id': 'b', 'readyMinute': 2, 'dueMinute': 5, 'durationMinutes': 2}]})
    path.write_text(json.dumps(data), encoding="utf-8")
    args = ['dotnet', 'bin/Release/net8.0/App.dll'] + [str(path)]
    actual = json.loads(subprocess.check_output(args, cwd=root, timeout=30))
    assert actual["longestWaitMinutes"] == 3, actual
    path.write_text("{" + json.dumps(next(iter(data))) + ":-1," + json.dumps(data)[1:], encoding="utf-8")
    duplicate = subprocess.run(args, cwd=root, capture_output=True, timeout=30)
    assert duplicate.returncode == 2 and b"Duplicate field" in duplicate.stderr, duplicate

    data.update({'stationCount': 0})
    path.write_text(json.dumps(data), encoding="utf-8")
    bad = subprocess.run(args, cwd=root, capture_output=True, timeout=30)
    assert bad.returncode == 2 and bad.stderr and not bad.stdout, bad
print("longestWaitMinutes and input validation passed.")
