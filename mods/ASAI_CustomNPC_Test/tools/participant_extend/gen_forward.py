import pefile
from pathlib import Path

p = r"C:\Program Files (x86)\Steam\steamapps\common\Anno 1800\Bin\Win64\python35.dll"
pe = pefile.PE(p, fast_load=True)
pe.parse_data_directories(directories=[pefile.DIRECTORY_ENTRY["IMAGE_DIRECTORY_ENTRY_EXPORT"]])
lines = []
for e in pe.DIRECTORY_ENTRY_EXPORT.symbols:
    if e.name:
        n = e.name.decode()
        lines.append(f'#pragma comment(linker, "/export:{n}=python35_orig.{n}")')
    else:
        lines.append(f'#pragma comment(linker, "/export:#{e.ordinal}=python35_orig.#{e.ordinal}")')
Path("python35_forward.h").write_text("\n".join(lines) + "\n")
print("pragmas", len(lines))
