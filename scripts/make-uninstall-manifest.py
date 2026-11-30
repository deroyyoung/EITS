"""Remove only the files shipped by EITS, not labs stored by the user."""
from pathlib import Path
import sys

source, output = map(Path, sys.argv[1:])
lines = []
dirs = []
for item in sorted(source.rglob("*")):
    relative = str(item.relative_to(source)).replace("/", "\\")
    if any(c in relative for c in ('$', '"', '\n', '\r')):
        raise ValueError("Unsafe file name in publish directory")
    if item.is_dir():
        dirs.append(relative)
    else:
        lines.append(f'Delete "$INSTDIR\\{relative}"')
lines.extend(f'RMDir "$INSTDIR\\{p}"' for p in sorted(dirs, key=lambda p: p.count("\\"), reverse=True))
output.write_text("\n".join(lines) + "\n", encoding="utf-8")
