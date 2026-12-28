"""Validate and index the paired native R5 tactical replays. No ROM required."""
import json
import sys
from collections import defaultdict
from html import escape
from pathlib import Path


def check(path):
    data = json.loads(path.read_text(encoding="utf-8"))
    html = path.with_suffix(".html").read_text(encoding="utf-8")
    replay = json.loads(html.split('id="data">', 1)[1].split('</script>', 1)[0])
    rows = replay["frames"]
    r = data["result"]
    side = r["side"]
    assert r["invalid"] == 0 and len(data["tape"]) == len(rows)
    for o in range(12):
        assert (r["orders"][o] > 0) == (o % 2 != side)
        assert (r["reads"][o] > 0) == (o % 2 == side)
    for frame, line in zip(rows, data["tape"]):
        cpu = 1 - (side ^ (frame[1] - 1))
        assert len(line) == 24 and not any(bytes.fromhex(line)[cpu::2])
    assert rows[0][:4] == [120, 1, 0, 0] and rows[-1][:4] == [0, 2, *r["score"]]
    goals = []
    for i, (a, b) in enumerate(zip(rows, rows[1:]), 1):
        assert len(b) == 44
        if b[1] != a[1]:
            assert a[:2] == [0, 1] and b[:2] == [120, 2]
            assert a[2:4] == b[2:4]
        if a[2:4] != b[2:4]:
            assert (b[2] - a[2], b[3] - a[3]) in ((0, 1), (1, 0))
            goals.append(f'<a href="{path.stem}.html#step={max(0,i-55)}">{b[2]}–{b[3]}</a>')
    assert len(goals) == sum(r["score"])
    us, them = r["score"][::1-2*side]
    teams = [s.split(" · ")[0] for s in replay["teams"]]
    key = (*r["team"], side)
    label = " — ".join(escape(s) for s in teams)
    card = (f'<article><small>ПРАЙМ {r["version"]} · {escape(teams[side])}</small>'
            f'<h3><a href="{path.stem}.html">▶ {label}</a></h3>'
            f'<b>{r["score"][0]} – {r["score"][1]}</b>'
            f'<nav>{" ".join(goals) or "Без голов"}</nav></article>')
    print(path.stem, us, them, len(rows), r["live"])
    return key, r["version"], us, them, card


def report(folder):
    pairs = defaultdict(dict)
    for path in sorted(folder.glob("v*.json")):
        key, version, us, them, card = check(path)
        assert version not in pairs[key]
        pairs[key][version] = (us, them, card)
    # Keep only complete blocks, including the other leg and both policies.
    ok = {k for k, pair in pairs.items() if set(pair) == {14, 15}}
    unmatched = [key for key in pairs if key not in ok or (*key[:2], 1-key[2]) not in ok]
    extras = [pairs.pop(key) for key in unmatched]
    assert pairs
    page = ['''<!doctype html><html lang="ru"><meta charset="utf-8">
    <meta name="viewport" content="width=device-width, initial-scale=1">
    <title>Прайм и R5 Turbo · Контрольные встречи</title>
    <style>
    body{max-width:980px;margin:auto;padding:30px 16px;background:#101b22;color:#e5eff5;font:16px/1.5 system-ui}
    h1{font-size:clamp(28px,5vw,47px);margin:7px 0 12px}h2{font-size:21px}
    small{color:#8cded0;letter-spacing:.08em}p{color:#bfced9;max-width:80ch}
    section{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(345px,100%),1fr));gap:14px;margin:14px 0}
    article{background:#1b2b35;padding:20px;border-radius:12px}b{font-size:24px}
    h3{margin:8px 0 2px}a{color:#9edbff;text-decoration:none}a:hover{text-decoration:underline}
    nav{display:flex;gap:8px;flex-wrap:wrap;margin-top:12px}nav a{border:1px solid #446076;border-radius:7px;padding:4px 11px}
    </style><small>КОНТРОЛЬНАЯ СЕРИЯ · 6 × 6</small><h1>Прайм против R5 Turbo</h1>
    <p>Показаны результаты Прайма за обе сборные в каждой паре. Соперником управлял ИИ R5 Turbo.
    В каждом матче два тайма по 120 игровых секунд. Ничья зафиксирована по основному времени.</p>''']
    page.append("<section>")
    for v in (14, 15):
        scores = [p[v][:2] for p in pairs.values()]
        w, d, l = (sum((a > b) - (a < b) == i for a, b in scores) for i in (1, 0, -1))
        gf, ga = map(sum, zip(*scores))
        page.append(f'<article><small>ПРАЙМ {v}</small><h2>Победы {w} · Ничьи {d} · Поражения {l}</h2>'
                    f'Голы &nbsp; {gf} – {ga}</article>')
        print(v, w, d, l, gf, ga)
    page.append('''</section><h2>Тактические повторы</h2>
    <p>Нажмите на названия сборных для просмотра матча целиком или на счёт для перехода к атаке перед голом.
    Счёт приводится в порядке сборных. Стороны на схеме остаются постоянными после перерыва.
    Повторы построены по позициям в эмуляторе и показывают ход игры в условном темпе.</p>''')
    for key in sorted(pairs):
        page.append("<section>" + "".join(pairs[key][v][2] for v in (14, 15)) + "</section>")
    if extras:
        page.append('''<h2>Вне зачёта</h2><p>Для этих стартов не удалось завершить все четыре матча в эмуляторе.
        В итоговой таблице вся группа исключена для обеих версий. Здесь доступны законченные игры.</p>''')
        for pair in extras:
            page.append("<section>" + "".join(pair[v][2] for v in sorted(pair)) + "</section>")
    page.append('''<p>Игра на штатных составах. Для обеих версий на одном старте роли R5 и Прайма
    закреплены за теми же сборными. Такая небольшая выборка позволяет разобрать отдельные эпизоды.
    Для оценки стабильного процента побед понадобится больше независимых стартов.</p></html>''')
    (folder / "index.html").write_text("\n".join(page), encoding="utf-8")


if __name__ == "__main__":
    report(Path(sys.argv[1]))
