"""Build the East Creek livestock GLBs with Blender 4.5.

Run all animals:
  blender --background --python assets-src/blender/animals/build_farm_animals.py

Run specific species:
  blender --background --python assets-src/blender/animals/build_farm_animals.py -- ox pig
"""

from pathlib import Path
import sys

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
if str(HERE) not in sys.path:
    sys.path.insert(0, str(HERE))

from chicken import build_chicken
from ox import build_ox
from pig import build_pig

BUILDERS = {
    "chicken": build_chicken,
    "ox": build_ox,
    "pig": build_pig,
}


def main():
    selected = list(BUILDERS.keys())
    if "--" in sys.argv:
        args = [a.lower() for a in sys.argv[sys.argv.index("--") + 1 :] if a.strip()]
        if args:
            selected = [a for a in args if a in BUILDERS]
    for stem in selected:
        print(f"[farm_animals] Building {stem}...")
        BUILDERS[stem]()


if __name__ == "__main__":
    main()
