#!/usr/bin/env python3
"""SQLite regression for G-Force NFC schema 5 and the actual registry SQL.
Not a replacement for server API/device integration tests."""
import json, re, sqlite3
from pathlib import Path
root = Path(__file__).resolve().parents[1]
src = root / "gforce/windows/usluga/GForce.Usluga"
schema = (src / "Schemat.cs").read_text()
migration = re.search(r'Kroki = new string\[\d+\]\s*\{(.*?)\};', schema, re.S).group(1)
steps = [json.loads(x) for x in re.findall(r'"(?:[^"\\]|\\.)*"', migration)]
assert len(steps) >= 5
db = sqlite3.connect(":memory:")
db.execute("PRAGMA foreign_keys=ON")
for step in steps[:4]:
    db.executescript(step)
db.execute("INSERT INTO sztaby(id,nazwa,norma,utworzono) VALUES('a','A','a',1),('b','B','b',1)")
db.executescript(steps[4])
assert db.execute("SELECT count(*) FROM sztaby").fetchone()[0] == 2
source = (src / "NfcSztabu.cs").read_text()
def sql(prefix):
    return next(x for x in re.findall(r'"([^"\n]*)"', source) if x.startswith(prefix))
assign = sql("INSERT INTO tagi_nfc")
scan = sql("INSERT OR IGNORE INTO odczyty_nfc")
revoke = sql("UPDATE tagi_nfc SET aktywny")
lookup = sql("SELECT nazwa,aktywny")
uid = "04A1B2C3"
assert db.execute(lookup, ("a", uid)).fetchone() is None
db.execute(scan, ("a","odczyt001",uid,"k1","Test","", "nieznany","",1))
db.execute(scan, ("a","odczyt001",uid,"k1","Test","", "nieznany","",1))
assert db.execute("SELECT count(*) FROM odczyty_nfc").fetchone()[0] == 1
db.execute(assign,("a",uid,"Punkt A","opis","admin",2))
assert db.execute(lookup,("a",uid)).fetchone() == ("Punkt A",1)
assert db.execute(lookup,("b",uid)).fetchone() is None
db.execute(assign,("b",uid,"Punkt B","","admin2",3))
assert db.execute(lookup,("b",uid)).fetchone() == ("Punkt B",1)
db.execute(scan,("a","odczyt002",uid,"k1","Test","", "przypisany","Punkt A",4))
db.execute(revoke,("admin",5,"a",uid))
assert db.execute(lookup,("a",uid)).fetchone() == ("Punkt A",0)
assert db.execute(lookup,("b",uid)).fetchone() == ("Punkt B",1)
assert db.execute("SELECT stan,nazwa FROM odczyty_nfc WHERE id='odczyt002'").fetchone() == ("przypisany","Punkt A")
db.execute(assign,("a",uid,"Nowa nazwa","","admin",6))
assert db.execute(lookup,("a",uid)).fetchone() == ("Nowa nazwa",1)
assert db.execute("SELECT count(*) FROM tagi_nfc").fetchone()[0] == 2
assert db.execute("PRAGMA integrity_check").fetchone()[0] == "ok"
print("OK: migracja 4→5, zachowanie danych, deduplikacja, izolacja sztabów, przypisanie, wycofanie, historia, ponowne nadanie i integralność.")
