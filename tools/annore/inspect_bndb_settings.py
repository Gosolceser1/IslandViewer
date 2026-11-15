"""Read-only inspection of a Binary Ninja database's stored settings.

Binary Ninja keeps per-database settings inside the .bndb, and a database-scoped value wins over
the user's settings.json. This prints the tables and any row mentioning stringSearch, so the
override can be confirmed without opening Binary Ninja or touching the file.

Usage: python inspect_bndb_settings.py <path.bndb>
"""

import sqlite3
import sys

path = sys.argv[1]
con = sqlite3.connect("file:%s?mode=ro" % path.replace("\\", "/"), uri=True)
cur = con.cursor()

tables = [r[0] for r in cur.execute("select name from sqlite_master where type='table'")]
print("tables:", len(tables))
print(", ".join(tables[:40]))

for table in tables:
    cols = [c[1] for c in cur.execute("pragma table_info(%s)" % table)]
    text_cols = [c for c in cols]
    if not text_cols:
        continue
    try:
        rows = list(cur.execute("select * from %s" % table))
    except sqlite3.Error as exc:
        print("%s: error %s" % (table, exc))
        continue
    for row in rows:
        joined = " ".join(str(v) for v in row if v is not None)
        if "stringSearch" in joined:
            print("HIT %s: %s" % (table, joined[:400]))
