"""E3.3.e.1: merge coverage probes and list the routines on the start/menu paths that Core does not port.

Usage: python analyze_coverage.py <stem> [<stem> ...]   (files research/traces/start-survey/<stem>.pcs.txt)
For every executed JSR target in banks 01, 02, 03, 05 and 07 it prints the bank:address, the screen/sub-screens
($58/$59) where it first ran, its static size (asm.py reach) and whether Core/Presentation source mentions the
address (a hint, not proof: a mention can come from another bank). Banks 00 (sound driver), 04 (OAM builder) and
06 (match objects) are ported as wholes and listed only as totals.
"""
import re, subprocess, sys, glob, os
from collections import defaultdict

root = os.path.abspath(os.path.join(os.path.dirname(__file__), *['..'] * 5))
rom = open(os.path.join(root, 'research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes'), 'rb').read()[16:]
executed = defaultdict(set)
screens = defaultdict(set)
for stem in sys.argv[1:]:
    for line in open(os.path.join(root, 'research/traces/start-survey', stem + '.pcs.txt')):
        off, st = line.split()
        executed[int(off, 16)].add(st)
    for line in open(os.path.join(root, 'research/traces/start-survey', stem + '.screens.txt')):
        p = line.split()
        if len(p) == 3: screens[stem].add(p[1] + '/' + p[2])

def cpu(off):
    bank = off // 0x4000
    return bank, (0xC000 if bank == 7 else 0x8000) + off % 0x4000

targets = defaultdict(set)
for off, sts in executed.items():
    if rom[off] != 0x20: continue
    bank, _ = cpu(off)
    t = rom[off + 1] | rom[off + 2] << 8
    tb = 7 if t >= 0xC000 else bank
    to = tb * 0x4000 + t - (0xC000 if tb == 7 else 0x8000)
    if to in executed: targets[(tb, t)] |= sts

src = ''.join(open(f, encoding='utf-8').read() for f in glob.glob(os.path.join(root, 'src/**/*.cs'), recursive=True))
def mentioned(bank, addr):
    h = f'{addr:04X}'
    return f'{bank:02d}:{h}' in src or re.search(r'\b' + h + r'\b', src) is not None

def size(bank, addr):
    out = subprocess.run([sys.executable, os.path.join(root, 'research/tools/asm.py'), 'reach', f'{bank:02d}', f'{addr:04X}'],
                         capture_output=True, text=True).stdout.strip().splitlines()
    m = re.search(r'(\d+) instructions', out[-1] if out else '')
    return int(m.group(1)) if m else -1

totals = defaultdict(int)
for off in executed: totals[off // 0x4000] += 1
print('executed instructions per bank:', dict(sorted(totals.items())))
print('screens seen:', ' '.join(sorted(set().union(*screens.values()))))
print()
print('bank:addr  size  mentioned  first states')
for (bank, addr), sts in sorted(targets.items()):
    if bank in (0, 4, 6): continue
    print(f'{bank:02d}:{addr:04X}  {size(bank, addr):4d}  {"yes" if mentioned(bank, addr) else "NO "}        {" ".join(sorted(sts)[:6])}')
