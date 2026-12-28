"""Combine two disjoint native panels, retaining the selection boundary."""
import json
import re
import sys
from collections import Counter
from pathlib import Path
from html import escape
from urllib.parse import quote

from compare import describe
from field import read, summary


def control_summary(review, versions, names):
    """Pool the two sides by policy, keeping the native sample separate."""
    data = [Counter(), Counter()]
    pressure = {}
    with (review/"games.jsonl").open(encoding="utf-8-sig") as src:
        for line in src:
            g = json.loads(line)
            t = data[g["Candidate"]]
            us, them = g["Control"][::1-2*g["Side"]]
            t.update(games=1, wins=int(g["Scored"] > g["Conceded"]),
                     high=us["High"], other=them["High"], held=us["Holds"], rival=them["Holds"],
                     passes=us["Passes"], received=us["Completed"])
            for key in ("Visits", "Finished", "Tight", "Converted", "Later", "Recovered", "Switched", "ScoreAfterSwitch",
                        "LaterTight", "LaterConverted"):
                t[key] += us.get("Attacks", us).get(key, 0)
                t["trailing"+key] += us.get("Trailing", {}).get(key, 0)
            if g["Opponent"] == "press":
                pair = pressure.setdefault(tuple(g["Teams"]), [Counter(), Counter()])
                for counts in (t, pair[g["Candidate"]]):
                    counts.update(press=us["Pressed"], lost=us["Lost"], n=1,
                                  w=int(g["Scored"] > g["Conceded"]), l=int(g["Scored"] < g["Conceded"]))
            for a in g["Attempts"]:
                if a["Outcome"] == "goal":
                    t[a["Kind"]] += 1
                    t[a["Kind"], (a["Distance"] > 120) + (a["Distance"] > 250), a["FollowUp"]] += 1

    def similarity(t):
        sizes = [c for k,c in t.items() if isinstance(k, tuple)]
        n = sum(sizes)
        return f"{sum(c*(c-1) for c in sizes) / (n*(n-1)):.1%}" if n > 1 else "—"

    def ratio(a, b):
        return f"{a/b:.1%}" if b else "—"

    def conversion(goals, visits):
        return lambda t: f"{t[goals]} / {t[visits]} · {ratio(t[goals],t[visits])}" if t[visits] else "0 / 0"

    rows = [
        ("Победы во всех матчах", lambda t: f'{t["wins"]} из {t["games"]}'),
        ("Доля владения", lambda t: ratio(t["held"], t["held"]+t["rival"])),
        ("Владение на чужой половине · шаги", lambda t: f'{t["high"]} / {t["other"]}'),
        ("Точность передач", lambda t: ratio(t["received"], t["passes"])),
        ("Против Прайма 15 · В / Н / П", lambda t: f'{t["w"]} / {t["n"]-t["w"]-t["l"]} / {t["l"]}'),
        ("Быстрые потери против Прайма 15", lambda t: ratio(t["lost"], t["press"])),
        ("Обычные голы / суперы / пасы-удары", lambda t: f'{t["normal"]} / {t["super"]} / {t["passShot"]}'),
        ("Сходство голов", similarity),
    ]
    if versions[1] >= 18:
        rows[1:1] = [
            ("Голы / атаки с контролем мяча", conversion("Finished", "Visits")),
            ("При близкой опеке", conversion("Converted", "Tight")),
            ("После двух потерь", conversion("Recovered", "Later")),
            ("При смене решения", conversion("ScoreAfterSwitch", "Switched")),
        ]
        if data[1]["trailingVisits"]:
            rows[5:5] = [
                ("При отставании · все атаки", conversion("trailingFinished", "trailingVisits")),
                ("При отставании · под опекой", conversion("trailingConverted", "trailingTight")),
                ("При отставании · после двух потерь", conversion("trailingRecovered", "trailingLater")),
            ]
        if data[1]["LaterTight"]:
            rows.insert(4, ("После двух потерь · защитник рядом", conversion("LaterConverted", "LaterTight")))
            rows.insert(9, ("При отставании · после двух потерь · защитник рядом", conversion("trailingLaterConverted", "trailingLaterTight")))
    cells = "".join(f"<tr><td>{label}</td><td>{fn(data[0])}</td><td>{fn(data[1])}</td></tr>" for label, fn in rows)
    pairs = []
    for teams, stats in sorted(pressure.items()):
        label = " — ".join(escape(names.get(i, f"№{i}")) for i in teams)
        values = [f'{t["w"]} / {t["n"]-t["w"]-t["l"]} / {t["l"]} · {ratio(t["lost"],t["press"])}' for t in stats]
        pairs.append(f"<tr><td>{label}</td><td>{values[0]}</td><td>{values[1]}</td></tr>")
    return f'''<h2>Проверка в Game.Core</h2>
    <p>Одинаковые старты против Прайма {versions[0]}, Прайма 15 и «Крутых» в разных условиях.
    Прайм 15 часто держит нападающего рядом с вратарём. Потери считаем при сближении полевых.
    Сходство голов учитывает тип удара, дистанцию и добивание. В разбивку попали голы с известным типом удара.</p>
    <div class="wide"><table><tr><th>Показатель</th><th>Прайм {versions[0]}</th>
    <th>Прайм {versions[1]}</th></tr>{cells}</table></div>
    <details open><summary>Против Прайма 15 по составам</summary>
    <p>Победы / ничьи / поражения и доля быстрых потерь. Каждая версия сыграла за обе сборные.</p>
    <div class="wide"><table><tr><th>Сборные</th><th>Прайм {versions[0]}</th>
    <th>Прайм {versions[1]}</th></tr>{"".join(pairs)}</table></div></details>'''


def build(primary, confirmation, review):
    panels = [json.loads((d/"analysis.json").read_bytes()) for d in (primary, confirmation)]
    versions = [[s.get("version", i) for i, s in enumerate(panel["totals"], 15)] for panel in panels]
    if versions[0] != versions[1]:
        raise ValueError("Both series must compare the same versions")
    before, after = versions[0]
    fixtures = [tuple(k) for panel in panels for k in panel["fixtures"]]
    if len(fixtures) != len(set(fixtures)):
        raise ValueError("Repeated starts")
    rows = [panels[0]["games"][i] + panels[1]["games"][i] for i in (0, 1)]
    totals = [summary(games) for games in rows]
    new = totals[1]
    n = new["n"]
    # Link only to local sibling folders. Show each panel separately first.
    links = []
    for path in (primary, confirmation, review):
        if path.parent != primary.parent or not (path/"index.html").is_file():
            raise ValueError("Expected sibling reports")
        links.append(quote(path.name))
    styles = (primary/"index.html").read_text(encoding="utf-8").split("<style>")[1].split("</style>")[0]
    page = [f'''<!doctype html><html lang="ru"><meta charset="utf-8">
    <meta name="viewport" content="width=device-width, initial-scale=1"><title>Прайм {after} · Проверка против R5</title>
    <style>{styles}</style><small>ПРАЙМ {after} · R5 TURBO · 6 × 6</small>
    <h1>Победы в парном сравнении · {new["wins"]} из {n} · {new["wins"]/n:.0%}</h1>
    <p>Прайм играл за обе сборные в каждой паре. Ничьи входят в общее число матчей.
    Составы обеих серий уже встречались в прошлых проверках. В каждой серии можно
    сопоставить игры двух версий, перейти к голу и посмотреть матчи вне зачёта.</p>''']
    if after >= 18:
        completed = {}
        for folder in (primary, confirmation):
            for path in folder.glob(f"v{after}-*.json"):
                result = json.loads(path.read_bytes())["result"]
                key = (*result["team"], result["side"])
                if key in completed:
                    raise ValueError(f"Duplicated native start {key}")
                completed[key] = result["score"][::1-2*result["side"]]
        wins = sum(a > b for a,b in completed.values())
        count = len(completed)
        page.append(f'<p>Во всей серии Прайм {after} выиграл у R5 {wins} из {count} завершённых матчей '
                    f'({wins/count:.1%}). Если хотя бы одна из четырёх игр пары прервалась, '
                    'обе версии сравниваем без этой пары.</p>')
        clips = re.findall(r"<a href='(match-[0-9]+\.html#step=[0-9]+)'>([^·<]+)", (review/"index.html").read_text(encoding="utf-8"))
        page.append('<nav>' + ''.join(f'<a href="{links[2]}/{target}">▶ {label.strip()}</a>'
                                     for target,label in clips[:4]) + '</nav>')
    page.append('<section>')
    for label, panel, link in zip(("Основная серия", "Дополнительные пары"), panels, links):
        page.append(f'<article><small>{label.upper()}</small>')
        for v, s in zip(versions[0], panel["totals"]):
            w, d = s["wins"], s["draws"]
            page.append(f'<h3>Прайм {v} · {w/s["n"]:.0%}</h3>В / Н / П &nbsp; {w} / {d} / {s["n"]-w-d}'
                        f' &nbsp; Голы {s["score"][0]}–{s["score"][1]}')
        page.append(f'<nav><a href="{link}/index.html">Смотреть серию ↗</a></nav></article>')
    page.append(f'''</section><h2>Что происходило на поле</h2><p>В каждой паре чисел сначала Прайм, затем R5.
    Вход учитывает продвижение мяча в опасную зону даже при свободном мяче. Владение измерено в шагах
    с контролем мяча. Оценки по тактическим схемам приблизительны.</p>
    <div class="wide"><table><tr><th>Обе серии</th><th>Прайм {before}</th><th>Прайм {after}</th></tr>''')
    for key, label in (("score", "Голы"), ("entries", "Входы в опасную зону"),
                       ("high", "Владение на чужой половине"), ("held", "Всё владение"),
                       ("more_entries", "Матчи с преимуществом по входам"),
                       ("wins_ahead", "Победы с преимуществом по входам")):
        values = [str(t[key]) if isinstance(t[key], int) else " / ".join(map(str, t[key])) for t in totals]
        page.append(f'<tr><td>{label}</td><td>{values[0]}</td><td>{values[1]}</td></tr>')
    if "finished" in new:
        for key, label in (("finished", "Голы после входа"), ("tight", "Входы под опекой"), ("converted", "Из них с голом")):
            values = [" / ".join(map(str, t[key])) for t in totals]
            page.append(f'<tr><td>{label}</td><td>{values[0]}</td><td>{values[1]}</td></tr>')
    if "pressure" in new:
        for key, label in (("pressure", "Под давлением"), ("lost", "Потери под давлением"), ("kept", "Мяч принял партнёр")):
            values = [" / ".join(map(str, t[key])) for t in totals]
            page.append(f'<tr><td>{label}</td><td>{values[0]}</td><td>{values[1]}</td></tr>')
        values = [" / ".join(f"{n/d:.1%}" if d else "—" for n,d in zip(t["lost"], t["pressure"])) for t in totals]
        page.append(f'<tr><td>Доля быстрых потерь</td><td>{values[0]}</td><td>{values[1]}</td></tr>')
    for key, title in (("families", "По зоне и ситуации"), ("routes", "С учётом способа удара и высоты")):
        values = []
        for t in totals:
            numbers = t[key].values()
            n = sum(numbers)
            rate = sum(c*(c-1) for c in numbers) / max(1, n*(n-1))
            values.append(f"{rate:.1%}" if n > 1 else "—")
        page.append(f'<tr><td>Сходство голов Прайма · {title}</td><td>{values[0]}</td><td>{values[1]}</td></tr>')
    page.append('</table></div><p>Сходство показывает, как часто два разных гола попадают в одну группу. '
                'Меньше совпадений означает больше разнообразия. В R5 группировку оцениваем по траектории. '
                'В Game.Core доступен журнал типов ударов.</p>')
    if "pressure" in new:
        page.append('<p>В R5 следим за сменой владения после сближения с одним или двумя соперниками '
                    'до 30 кадров или продвижения мяча на 75 пикселей. В Game.Core вместо продвижения '
                    'проверяем момент удара. Сопоставляйте показатели версий внутри одной серии.</p>')
    if "finished" in new:
        page.append('<p>В R5 считаем входы мяча в последние 180 пикселей перед воротами и голы в следующие 120 шагов '
                    'до выхода из зоны или перехода мяча к сопернику на три шага. Под опекой рядом с мячом есть полевой соперник. '
                    'В Game.Core отсчёт начинается раньше, когда игрок контролирует мяч в пределах 355 пикселей от ворот. '
                    'Из-за разных условий сравнивайте версии в пределах одной таблицы.</p>')
    page.append(f'''<h2>Сколько побед сохраняется без повторов</h2>
    <p>Из записанного счёта вычитаем только голы Прайма {after}. Все голы R5 остаются в зачёте.
    Это оценка зависимости результата от повторов. В реальной игре после пропущенного момента команды могли бы изменить тактику.</p>
    <div class="wide"><table><tr><th>Пересчёт</th><th>Победы</th></tr>''')
    for label, wins in [("Один гол каждой укрупнённой группы за матч", new["once"]),
                        ("Без самой частой траектории подхода с учётом отражения", (new["common"] or new)["wins"]),
                        ("Без самого влиятельного типа завершения", min(new["without_route"].values(), default=new["wins"])),
                        ("Без всех близких ударов по центру", new["without"].get("box", new["wins"]))]:
        page.append(f'<tr><td>{label}</td><td>{wins} из {n}</td></tr>')
    page.append('</table></div><details><summary>Все типы завершения</summary><table>'
                '<tr><th>Тип</th><th>Голы</th><th>Победы без них</th></tr>')
    for key, count in new["routes"].items():
        page.append(f'<tr><td>{describe(key)}</td><td>{count}</td><td>{new["without_route"][key]}</td></tr>')
    page.append('</table></details><h2>Где счёт и контроль поля расходятся</h2><section>')
    for k, game in zip(fixtures, rows[1]):
        a, b = game["entries"]
        x, y = game["score"]
        if (x-y)*(a-b) >= 0:
            continue
        i = int(list(k) in panels[1]["fixtures"])
        filename = f"v{after}-" + "-".join(map(str,k)) + ".html"
        replay = read((primary, confirmation)[i]/filename)
        name = escape(" — ".join(t.split(" · ")[0] for t in replay["teams"][::1-2*k[2]]))
        page.append(f'<article><small>ПРАЙМ {after} · R5</small><h3><a href="{links[i]}/{filename}">▶ {name}</a></h3>'
                    f'Голы {x}–{y} &nbsp; Входы {a}–{b}</article>')
    page.append('</section>')
    if after >= 17:
        names = dict(enumerate(json.loads((review/"teams.json").read_bytes())))
        page.append(control_summary(review, versions[0], names))
        if after >= 18:
            page.append('<p>После двух потерь учитываем атаки до следующего гола или перерыва. '
                        'Отставание и близость защитника определяем в начале атаки. '
                        'Смена решения означает выбор другой стороны прыжка или изменение прицела. '
                        'Соперник может помешать исполнению.</p>'
                        '<p>Здесь приведены результаты симуляции Game.Core. На песке и под дождём '
                        'решения «Крутых» в клиенте иногда отличаются. В галерее можно посмотреть '
                        'контрольные матчи и правила подсчёта.</p>')
    page.append(f'<nav><a href="{links[2]}/index.html">Проверка в Game.Core и повторы ↗</a></nav></html>')
    (primary.parent/f"Coach{after}.html").write_text("\n".join(page), encoding="utf-8")
    (primary.parent/f"Coach{after}.json").write_text(json.dumps(dict(fixtures=fixtures, totals=totals), indent=2), encoding="utf-8")


if __name__ == "__main__":
    build(*(Path(p) for p in sys.argv[1:]))
