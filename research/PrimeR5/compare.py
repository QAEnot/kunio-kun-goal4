"""Build a self-contained offline index from two sets of native match files."""
import html
import json
from pathlib import Path
import sys

from field import FAMILIES, load_games, similar, summary
from report import check


def describe(route):
    main, *kind = route.split("/")
    if not kind:
        return FAMILIES[main]
    feed, height = kind
    approach = {"carry": "с ведения", "cross": "после фланга", "loose": "без ведения"}[feed]
    return FAMILIES[main] + " · " + approach + (" · низом" if height == "low" else " · верхом")


def build(control, current):
    versions = []
    for path in (control, current):
        games = load_games(path)
        versions.append((games, {key: (version, card)
                         for key, version, _, _, card in (check(p) for p in sorted(path.glob("v*.json")))}))
    shared = versions[0][0].keys() & versions[1][0].keys()
    fixtures = sorted(k for k in shared if (*k[:2], 1-k[2]) in shared)
    if not fixtures:
        raise ValueError("No complete blocks")
    page = ['''<!doctype html><html lang="ru"><meta charset="utf-8">
    <meta name="viewport" content="width=device-width, initial-scale=1">
    <title>Прайм против R5 · проверка тактики</title>
    <style>
    *{box-sizing:border-box}body{max-width:1080px;margin:auto;padding:36px 16px 70px;background:#0e1920;color:#e4ecf1;font:16px/1.5 system-ui}
    h1{font-size:clamp(28px,5vw,47px);margin:7px 0 12px}h2{font-size:24px;margin-top:32px}
    small{color:#8cded0;letter-spacing:.08em}p{color:#c3d1db;max-width:85ch}
    section{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(345px,100%),1fr));gap:16px;margin:16px 0}
    article{background:#1b2b35;padding:20px;border-radius:12px}b{font-size:24px}
    h3{margin:8px 0 2px}a{color:#9edbff;text-decoration:none}a:hover{text-decoration:underline}
    nav{display:flex;gap:8px;flex-wrap:wrap;margin-top:12px}nav a{border:1px solid #446076;border-radius:7px;padding:4px 11px}
    .wide{overflow:auto}table{width:100%;border-collapse:collapse;font-variant-numeric:tabular-nums}
    th,td{border-bottom:1px solid #304451;text-align:right;padding:10px}th:first-child,td:first-child{text-align:left}
    th{font-weight:500;color:#a6c4d6}summary{cursor:pointer}details{margin-top:14px}
    .made{color:#91e2c9}.lost{color:#ffb19a}.big{font-size:36px;font-weight:650}
    </style><small>ПРОВЕРКА ТАКТИКИ · 6 × 6</small><h1>Прайм против R5 Turbo</h1>
    <nav><a href="#signals">Игра на поле</a><a href="#routes">Способы завершения</a><a href="#paths">Сходство атак</a><a href="#replays">Все матчи</a></nav>
    <p>Обе версии играли за каждую сборную в паре на одинаковых стартах со штатными составами.
    Два тайма по 120 игровых секунд. Ничья входит в общее число матчей. В зачёт идут только полные группы из четырёх игр.</p><section>''']
    totals = []
    for games, cards in versions:
        version = cards[fixtures[0]][0]
        assert all(cards[k][0] == version for k in fixtures)
        t = summary([games[k] for k in fixtures])
        t["version"] = version
        t["sweeps"] = sum(all(games[(*k[:2],s)]["score"][0] > games[(*k[:2],s)]["score"][1]
                              for s in (0, 1)) for k in fixtures if k[2] == 0)
        totals.append(t)
        n, w, d = t["n"], t["wins"], t["draws"]
        page.append(f'<article><small>ПРАЙМ {version}</small><div class="big">{w/n:.0%}</div>'
                    f'Победы {w} · Ничьи {d} · Поражения {n-w-d}<br>Голы {t["score"][0]} – {t["score"][1]}</article>')
        print(version, n, w, d, n-w-d, t["score"])
    old, new = totals
    def outcome(game):
        x, y = game["score"]
        return (x > y) - (x < y)

    changes = [outcome(versions[1][0][k]) - outcome(versions[0][0][k]) for k in fixtures]
    improved, worse = sum(x > 0 for x in changes), sum(x < 0 for x in changes)
    page.append(f'''</section><p>Смена исхода на одинаковых стартах · улучшение в {improved} матчах,
    ухудшение в {worse}, без перемен в {n-improved-worse}. Сравниваем победу, ничью и поражение без учёта разницы голов.</p>
    <h2 id="signals">Контроль игры и повторяемость</h2>
    <p>В каждой паре чисел сначала указан Прайм, затем R5. Входом считаем продвижение мяча в центральную часть последних
    180 пикселей поля на высоте до 50. Новый вход возможен после выхода за отметку 255.
    Владение измерено в шагах, когда мяч закреплён за игроком. Оба показателя приблизительны.</p>
    <div class="wide"><table><tr><th>Метрика</th><th>До</th><th>После</th></tr>''')
    for key, label in (("entries","Входы в опасную зону"), ("high","Владение на чужой половине"), ("held","Всё владение"),
                       ("finished","Голы после входа"), ("tight","Входы под опекой"), ("converted","Из них с голом"),
                       ("pressure","Эпизоды под давлением"), ("lost","Мяч перешёл к сопернику"), ("kept","Мяч принял партнёр")):
        row = "".join(f'<td>{x[key][0]} / {x[key][1]}</td>' for x in totals)
        page.append(f'<tr><td>{label}</td>{row}</tr>')
    for key, label in (("sweeps","Пары с победой за обе сборные"),
                       ("more_entries","Матчи с преимуществом по входам"),
                       ("wins_ahead","Победы с преимуществом по входам"),
                       ("unique","Победы при одном зачётном голе Прайма каждого типа за матч"),
                       ("once","Победы при одном зачётном голе Прайма каждой укрупнённой группы за матч")):
        page.append(f'<tr><td>{label}</td><td>{old[key]}</td><td>{new[key]}</td></tr>')
    page.append('''</table></div><p>Давление учитывается раз за владение полевого на первых 510 пикселях поля,
    когда соперник в пределах 32 пикселей или двое в пределах 52 и 84. Смотрим, у кого мяч в следующие 30 шагов,
    пока мяч не продвинулся вперёд более чем на 75 пикселей. Остальные эпизоды не приписываем ни одной команде.
    В Game.Core доступны точные события ударов, поэтому там наблюдение заканчивается на ударе.</p>
    <p>При входе под опекой соперник находится в пределах 42 пикселей по ширине, не дальше 96 впереди или 8 позади.
    Вратаря исключаем. Считаем гол за 120 шагов, пока мяч не отошёл за рубеж 255 пикселей от ворот,
    соперник не владел им три шага подряд или игра не прервалась.</p>
    <h2 id="routes">Способы завершения</h2>''')
    page.append('''<p>Группируем зеркальные атаки и разных исполнителей вместе.
    Смотрим на место удара, наличие ведения или подхода с фланга и высоту мяча около удара.
    При спорных касаниях используем последнюю видимую смену скорости рядом с атакующим. Классификация приблизительная.</p>
    <details><summary>Как определяются группы</summary><p>Сначала выделяем недавний розыгрыш с центра или боковой
    и добивания после отскока вблизи ворот. Из оставшихся ударов к фланговым относим смещения от оси на 48 пикселей
    и более. По центру различаем дистанции до ворот до 120 пикселей включительно, от 121 до 250 и более 250.
    Ведение означает контроль атакующей команды минимум на трёх из последних десяти шагов.
    Верховой мяч достигал высоты 23 в одном из четырёх последних кадров. По высоте нельзя надёжно отличить суперудар.</p></details>
    <p>Справа показано, сколько побед осталось бы у новой версии при вычитании указанных голов Прайма из счёта.
    Ответная игра R5 и остальные голы остаются прежними. Такой пересчёт показывает зависимость счёта от отдельных эпизодов.
    Изменения хода игры он не предсказывает.</p>''')
    for field, counts, heading in (("without_route","routes","Тип завершения"),("without","families","Укрупнённая группа")):
        page.append(f'<div class="wide"><table><tr><th>{heading}</th><th>Голы до</th><th>Голы после</th><th>Победы без этих голов</th></tr>')
        for k in dict.fromkeys([*new[counts], *old[counts]]):
            page.append(f'<tr><td>{describe(k)}</td><td>{old[counts].get(k,0)}</td><td>{new[counts].get(k,0)}</td>'
                        f'<td>{new[field].get(k,new["wins"])} из {n}</td></tr>')
        page.append('</table></div><br>')
    page.append('''<h2 id="paths">Повторяемость подхода к удару</h2>
    <p>Для каждого гола с достаточной историей сравниваем пять положений мяча через каждые девять шагов до удара включительно.
    В каждой точке допуск по длине поля равен 48 пикселям, по ширине 32, по высоте 22. Можно отразить всю атаку по ширине.
    Выбираем пример с наибольшим числом совпадений, включая его самого. При равенстве берём более строгий для Прайма результат.
    Сходство траекторий само по себе не доказывает ошибку R5.</p><section>''')
    for (games, cards), folder, t in zip(versions, (control, current), totals):
        common = t["common"]
        if not common:
            continue
        prefix = "" if folder == current else f"../{html.escape(folder.name)}/"
        v = cards[fixtures[0]][0]
        page.append(f'<article><small>ПРАЙМ {v}</small><h3>Похожие подходы · {common["count"]} из {common["analysed"]}</h3>'
                    f'Матчей с такими голами · {common["matches"]}. Побед после вычитания голов · {common["wins"]} из {n}.<nav>')
        for k in fixtures:
            for g in games[k]["goals"]:
                if g["ours"] and similar(g["path"], common["path"]):
                    link = prefix + f'v{v}-{k[0]}-{k[1]}-{k[2]}.html#step={max(0,g["step"]-38)}'
                    page.append(f'<a href="{link}">Матч {fixtures.index(k)+1} · {g["score"][0]}–{g["score"][1]}</a>')
        page.append('</nav></article>')
    page.append('''</section><h2 id="replays">Тактические повторы</h2>
    <p>Выберите матч или счёт перед нужным эпизодом. Счёт указан в порядке сборных.
    При смене сторон в перерыве схема сохраняет исходную ориентацию. Темп просмотра условный.
    В разборе зелёным отмечены голы Прайма, оранжевым голы R5.</p>''')
    for number, k in enumerate(fixtures, 1):
        page.append(f'<small>МАТЧ {number}</small><section>')
        for (games, cards), folder in zip(versions,(control,current)):
            v, card = cards[k]
            prefix = "" if folder == current else f"../{html.escape(folder.name)}/"
            card = card.replace('href="', 'href="'+prefix)
            game = games[k]
            moments = []
            for g in game["goals"]:
                colour = "made" if g["ours"] else "lost"
                link = prefix + f'v{v}-{k[0]}-{k[1]}-{k[2]}.html#step={max(0,g["step"]-38)}'
                moments.append(f'<a class="{colour}" href="{link}">{g["score"][0]}–{g["score"][1]} · {describe(g["route"])}</a>')
            detail = '<br>'.join(moments)
            page.append(card[:-10]+f'<details><summary>Входы {game["entries"][0]} / {game["entries"][1]} · Эпизоды</summary>{detail}</details></article>')
        page.append('</section>')
    excluded = sorted((versions[0][0].keys() | versions[1][0].keys()) - set(fixtures))
    if excluded:
        page.append('<h2>Вне зачёта</h2><p>Для этих сборных не удалось завершить все четыре матча.</p><section>')
        for k in excluded:
            for (_, cards), folder in zip(versions,(control,current)):
                if k in cards:
                    prefix = "" if folder == current else f"../{html.escape(folder.name)}/"
                    page.append(cards[k][1].replace('href="', 'href="'+prefix))
        page.append('</section>')
    page.append('</html>')
    (current/'index.html').write_text("\n".join(page),encoding="utf-8")
    (current/'analysis.json').write_text(json.dumps(dict(fixtures=fixtures, totals=totals, excluded=excluded,
        games=[[games[k] for k in fixtures] for games,_ in versions]), indent=2),encoding="utf-8")


if __name__ == "__main__":
    build(Path(sys.argv[1]),Path(sys.argv[2]))
