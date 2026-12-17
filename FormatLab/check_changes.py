"""Check one-field changes on the generated, unprotected BDE fixtures."""
import sys
from pathlib import Path
from read_copy import read_copy, SLICES, check

folder = Path(sys.argv[1])
expected = dict(Conc=3.625, Name="Тест", Element="Fe", SKO=0,
                DT="2026-12-11 10:11:13", Razm="ppm", ProbaConc=0.25, ProbaRazm="mg")
for field in ["before", *expected]:
    path = folder / (field + ".db")
    row, = read_copy(path, "cp1251")
    record = path.read_bytes()[2054:2329]
    if field != "before":
        changed = [i for i in range(275) if record[i] != previous[i]]
        span = SLICES[field]
        check(changed and all(span.start <= i < span.stop for i in changed), field)
        check(row == dict(last, **{field: expected[field]}), field)
        print(field, changed)
    previous, last = record, row
rows = read_copy(folder / "FreeMeasures.db", "cp1251")
check(len(rows) == 21 and rows[0] == last and rows[-1]["Conc"] == -1.125, "multiple blocks")
print("OK")
