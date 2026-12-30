"""Guard the boundary between C# consumers and the classic CPU image.

This is a source lint for common regressions (including aliases, literal indices
and offset copies), not a data-flow proof. Byte-level ROM oracles deliberately
continue to inspect the image in tests and research.
"""
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[1]
PROJECTS = ("src", "godot/Scripts", "tools/Kunio.SelfPlay")
ADAPTERS = {
    "src/Game.Core/" + name + ".cs" for name in (
        "ClassicLayout", "ClassicImage", "ClassicImageReader", "ClassicFieldState",
        "ClassicMatchState", "ClassicScoreboard", "Flow/ClassicTeamState", "Flow/ClassicPadWindow",
        "Sound/ClassicAudioState", "Screens/ClassicMenuState",
    )
} | {"src/Game.Presentation/Port/ClassicVideoState.cs"}

IMAGE = r"(?:_?ram|_league|_break|_scratch|frameRam|_spriteRam)"
FIELD = r"0x0?[3-7][a-f0-9]{2}\b"
DIRECT = re.compile(
    rf"\b{IMAGE}\s*(?:\[|\.(?:Slice|AsSpan)\(\s*0x)"
    rf"|\b(?!byte\b)\w+\s*\[\s*{FIELD}"
    rf"|\b(?:Array\.(?:Copy|Clear)|Buffer\.BlockCopy)\([^;]*\b{IMAGE}\s*,\s*0x"
    rf"|\b(?:Mapped|Mirrored)\(\s*0x"
    rf"|\bClassicLayout\.",
    re.I,
)


def violations(path):
    for number, line in enumerate(path.read_text(encoding="utf-8-sig").splitlines(), 1):
        code = line.partition("//")[0]
        if DIRECT.search(code):
            yield f"{path.relative_to(ROOT)}({number}) {code.strip()}"


def main():
    checked = 0
    errors = []
    for project in PROJECTS:
        for path in sorted((ROOT / project).rglob("*.cs")):
            if {"bin", "obj", ".godot"}.intersection(path.parts):
                continue
            if path.relative_to(ROOT).as_posix() in ADAPTERS:
                continue
            checked += 1
            errors.extend(violations(path))
    for line in errors:
        print(line)
    print(f"Checked {checked} consumers, found {len(errors)} direct CPU image accesses.")
    return int(bool(errors) or not checked)


if __name__ == "__main__":
    sys.exit(main())
