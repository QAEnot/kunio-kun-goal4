using System.Diagnostics;
using System.Text.Json;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Simulation;

namespace Kunio.SelfPlay;

internal static class PenaltyTrial
{
    internal static int Run(ResolvedContent content, string directory)
    {
        string dir = Path.GetFullPath(directory);
        if (Directory.Exists(dir) && Directory.EnumerateFileSystemEntries(dir).Any())
            throw new IOException("Please use a new report directory.");
        Directory.CreateDirectory(dir);
        var watch = Stopwatch.StartNew();
        var strengths = new Training(content.Rom).Strengths;
        var ids = Enumerable.Range(0, strengths.Length).OrderBy(i => strengths[i]).ToArray();
        // Adjacent ranks were used to tune run-up lengths and starting depths.
        // Hold out different pairs with a strength gap of at most ten percent.
        var pairs = (from i in Enumerable.Range(0, ids.Length)
                     from j in Enumerable.Range(i + 1, ids.Length - i - 1)
                     where j > i + 1 && strengths[ids[j]] * 100 <= strengths[ids[i]] * 110
                     select (A: ids[i], B: ids[j])).ToArray();
        var series = new Game[4 * 128];
        Parallel.For(0, series.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
        {
            var (left, right) = pairs[i / 8 % pairs.Length];
            if (i / 4 % 2 == 1) (left, right) = (right, left);
            series[i] = Play(content.Rom, left, right, (ushort)(51000 + i / 8), i % 4);
        });
        File.WriteAllLines(Path.Combine(dir, "games.jsonl"), series.Select(g => JsonSerializer.Serialize(g)));
        var duels = series.Where(g => g.Mask is 1 or 2).ToArray();
        int wins = duels.Count(g => (g.Mask == 1) == (g.Score0 > g.Score1));
        var groups = series.SelectMany(g => g.Kicks.Select(k => (Kick: k,
            Shooter: (g.Mask >> k.Side) & 1, Keeper: (g.Mask >> (1 - k.Side)) & 1)))
            .GroupBy(e => (e.Shooter, e.Keeper)).OrderBy(g => g.Key.Shooter).ThenBy(g => g.Key.Keeper);
        var totals = groups.Select(g =>
        {
            var a = g.Select(e => e.Kick).ToArray();
            return new
            {
                g.Key.Shooter, g.Key.Keeper, Count = a.Length, Instant = a.Count(k => k.FirstMove == 0),
                ImmediateInput = a.Count(k => k.FirstPad != 0),
                Still = a.Count(k => k.FirstMove == -1), Close = a.Count(k => k.FirstX < 0),
                Drop = a.Count(k => k.FirstX > 0), Switched = a.Count(k => k.Switched),
                Jump = a.Count(k => k.Jump), Dive = a.Count(k => k.Dive),
                Goals = a.Count(k => k.Goal), Caught = a.Count(k => k.Catch && !k.Goal),
                Parried = a.Count(k => k.Parry && !k.Goal && !k.Catch),
                Styles = a.GroupBy(k => k.Style).ToDictionary(s => s.Key, s => s.Count())
            };
        }).ToArray();

        // Illustrative examples share the very same start. Pick a self-play series
        // with several shot styles and different keeper responses, not a margin.
        var sample = series.Where(g => g.Mask == 3 && g.Kicks.Count <= 18)
            .OrderByDescending(g => g.Kicks.Select(k => k.Style).Where(s => s != "none").Distinct().Count())
            .ThenByDescending(g => g.Kicks.Any(k => k.Dive) && g.Kicks.Any(k => k.Jump))
            .ThenByDescending(g => g.Kicks.Any(k => k.Parry && !k.Goal))
            .ThenByDescending(g => g.Kicks.Any(k => k.Switched)).First();
        var text = Strings.Create("ru", content.Text);
        var clips = series.Where(g => g.Seed == sample.Seed && g.Left == sample.Left)
            .OrderByDescending(g => g.Mask).Select(g =>
            {
                var tape = new Tape();
                var recorded = Play(content.Rom, g.Left, g.Right, (ushort)g.Seed, g.Mask, tape);
                var cfg = Config(content.Rom, g.Left, g.Right);
                var pads = tape.Pads.ToArray();
                var replay = MatchStarter.Start(cfg, content.Rom, (ushort)g.Seed).Match(content.Rom, MatchRules.ForNetplay(cfg));
                replay.ViewRule = cfg.ViewRule;
                for (int i = 0; i < pads.Length; i += 12)
                {
                    if (replay.Over) throw new InvalidDataException("Playback ended before the last pad record.");
                    replay.Step(pads.AsSpan(i, 12));
                }
                if (!replay.Over || recorded.Hash != g.Hash || replay.Steps != g.Steps || replay.Hash().ToString("X16") != g.Hash)
                    throw new InvalidDataException("Penalty playback diverged.");
                string file = $"penalties-{g.Mask}.json";
                File.WriteAllBytes(Path.Combine(dir, file), JsonSerializer.SerializeToUtf8Bytes(new
                {
                    Mode = "PenaltyTournament", content.GameplayHash, Config = cfg.ToBytes(), g.Seed, g.Steps,
                    Pads = pads, FinalHash = g.Hash, g.Kicks, tape.Frames
                }));
                return new { g.Mask, g.Hash, g.Score0, g.Score1, g.Kicks, File = file, tape.Frames };
            }).ToArray();

        var sampleConfig = Config(content.Rom, sample.Left, sample.Right);
        var summary = new
        {
            content.GameplayHash, Series = series.Length, Attempts = series.Sum(g => g.Kicks.Count),
            Longest = series.Max(g => g.Kicks.Count), Duels = duels.Length, Wins = wins, Totals = totals,
            Strengths = strengths, Seconds = watch.Elapsed.TotalSeconds, sample.Seed,
            Teams = new[] { text[$"team.{sample.Left}"], text[$"team.{sample.Right}"] },
            Players = Enumerable.Range(0, 12).Select(obj => text[$"player.{sampleConfig.Team(obj & 1)}.{sampleConfig.Lineup(obj & 1).Characters[obj / 2]}"]).ToArray(),
            Verified = clips.Select(c => new { c.File, c.Hash }).ToArray()
        };
        Console.WriteLine(JsonSerializer.Serialize(summary));
        File.WriteAllBytes(Path.Combine(dir, "run.json"), JsonSerializer.SerializeToUtf8Bytes(summary));
        File.WriteAllText(Path.Combine(dir, "index.html"), Page.Replace("__DATA__", JsonSerializer.Serialize(new { summary, clips })));
        return 0;
    }

    private const string Page = """
<!doctype html>
<html lang="ru"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>Прайм · Серии пенальти</title>
<style>
*{box-sizing:border-box}body{margin:0;color:#eaf1f6;background:#0d1623;font:16px/1.48 system-ui,sans-serif}
main{width:min(1120px,96%);margin:24px auto 60px}h1,h2,h3,p{margin:0}h1{font-size:clamp(26px,4vw,40px);letter-spacing:-.04em}
h2{font-size:23px;margin-bottom:12px}h3{font-size:17px}p,small,summary{color:#afc2d5}
a{color:#89e7cc}strong,.tag{color:#86ecd2}.tag{font-weight:750;font-size:12px;letter-spacing:.13em}
.row,.title{display:flex;align-items:center;justify-content:space-between;gap:10px;flex-wrap:wrap}
.panel{padding:18px;border-radius:16px;background:#152334;border:1px solid #293d51;margin-top:16px}
.grid{display:grid;grid-template-columns:minmax(0,1fr) 286px;gap:20px;margin-top:14px}
button,select{background:#263b50;color:inherit;font:inherit;font-size:14px;border:1px solid #395169;border-radius:8px;
 padding:8px 13px;cursor:pointer}button:hover,select:hover{background:#38516a}button.active,#play{color:#0b2433;background:#86ecd2;font-weight:700}
button:focus-visible,select:focus-visible,input:focus-visible{outline:2px solid #ffca7b}
#teams{font-size:20px;font-weight:700;display:flex;justify-content:space-between;gap:6px;align-items:center;margin-bottom:9px}
#teams span:last-child{text-align:right}#score{white-space:nowrap;font-variant-numeric:tabular-nums}
canvas{display:block;width:100%;border-radius:11px;background:#164635}
input{display:block;width:100%;margin:12px 0;accent-color:#86ecd2}
.controls{display:flex;flex-wrap:wrap;gap:6px;align-items:center}.controls small{margin-left:auto}
#play{min-width:88px}#status{margin-top:8px;min-height:1.55em;color:#e3eedb;font-size:15px}
#keys{padding:10px 0;display:grid;grid-template-columns:1fr 1fr;gap:8px;font-size:14px}
#keys span{border:1px solid #31465b;padding:6px 9px;border-radius:8px}
#list{max-height:480px;overflow:auto;display:grid;gap:6px;margin-top:10px;padding-right:3px}
#list button{display:grid;grid-template-columns:25px 1fr 1fr;text-align:left;gap:4px;padding:8px 6px;font-size:13px}
#list b:last-child{text-align:right}#list button:not(.active){border-left:4px solid var(--team)}
#caption{margin-top:10px;min-height:50px;font-size:14px}.report{overflow:auto}
table{width:100%;border-collapse:collapse;font-variant-numeric:tabular-nums;font-size:14px;margin:12px 0}
th,td{text-align:right;white-space:nowrap;padding:9px 10px;border-bottom:1px solid #2c4055}td:first-child,th:first-child{text-align:left;padding-left:0}
th{color:#acc5d7;font-size:13px}details{font-size:14px;margin-top:14px}summary{cursor:pointer}p+p,details p{margin-top:8px}
@media(max-width:850px){.grid{grid-template-columns:1fr}#list{grid-template-columns:1fr 1fr;max-height:235px}#list button{grid-template-columns:18px auto auto;font-size:12px}.panel{padding:12px}.grid{gap:10px}}
@media(max-width:530px){#list{grid-template-columns:1fr}.controls small{width:100%}#teams{font-size:16px}#keys{font-size:12px}}
</style>
<main>
<header class="title"><div><div class="tag">ПРАЙМ · ПЕНАЛЬТИ</div><h1>Удар и ответ вратаря</h1></div><p id="count"></p></header>
<section class="panel">
<div class="row"><h3>Контрольная серия</h3><select id="game" aria-label="Составы и версии"></select></div>
<div class="grid"><div>
<div id="teams"><span></span><strong id="score"></strong><span></span></div>
<canvas id="pitch" width="1000" height="570" aria-label="Записанные движения бьющего, вратаря и мяча"></canvas>
<input type="range" id="seek" min="0" value="0" aria-label="Кадр серии">
<div class="controls"><button id="prev" title="Предыдущий кадр">−1</button><button id="play">Смотреть</button>
<button id="next" title="Следующий кадр">+1</button><button id="shot">К удару</button>
<select aria-label="Скорость" id="rate"><option value=".25">¼×</option><option value=".5" selected>½×</option><option value="1">1×</option><option value="2">2×</option></select>
<small id="clock"></small></div>
<div id="keys"><span>Бьющий　<b id="attack"></b></span><span>Вратарь　<b id="guard"></b></span></div>
<div id="status"></div>
</div><aside><h3>Перейти к попытке</h3><p id="caption"></p><div id="list"></div></aside></div>
<p><small>Пробел запускает или останавливает повтор. Стрелки ← и → перемещают на один кадр. Пропущены заставки между попытками. В этом режиме обе команды бьют вправо. Тень показывает проекцию на газон, высота мяча указана в пикселях.</small></p>
</section>
<section class="panel">
<h2>Сравнение версий</h2><p id="head"></p>
<div class="report"><table><thead><tr><th>Бьющий / вратарь</th><th>Попытки</th><th>Первый шаг</th><th>Голы</th><th>Ловля</th><th>Отбито</th><th>Прочее</th></tr></thead><tbody id="results"></tbody></table></div>
<p id="motion"></p>
<div class="report"><table><thead><tr><th>Бьющий / вратарь</th><th>Короткий</th><th>С уходом</th><th>С ведением</th><th>В прыжке</th><th>Без удара</th><th>Прыжки вратаря</th><th>Броски в сторону</th></tr></thead><tbody id="styles"></tbody></table></div>
<details><summary>Как считали и проверяли</summary>
<p>Турнир пенальти в игровом движке. Оба состава играют через 12 обычных геймпадов. На каждом старте проверены четыре сочетания версий при одинаковом составе и начальном состоянии генератора. Команды близки по рейтингу состава, разница до 10%. При равном счёте после 12 попыток игра продолжается до перевеса за пару.</p>
<p>Первый шаг означает, что координаты вратаря изменились на первом доступном шаге после расстановки. Ловля означает захват мяча. В колонке «Отбито» учтены попытки с отражением без последующего гола или ловли. В «Прочее» входят промахи и прочие исходы без этих событий. Доли считаются от всех попыток, включая прерванные. На итог влияют и бьющий, и вратарь.</p>
<p>Способ удара определён по первому удару в каждой попытке. Высота игрока от 15 пикселей означает прыжок. Боковое смещение от 9 пикселей до удара означает уход. Если от подбора до удара прошло больше 16 шагов, отмечено ведение. Остальные удары отнесены к коротким. Прыжки и броски вратаря отмечены по фактическим действиям и могут встречаться в одной попытке.</p>
<p>Схема построена по записанным положениям после каждого шага. Кнопки относятся к этому же шагу. Для каждой из четырёх записей проверено повторное воспроизведение по кнопкам с совпадением числа шагов и финального хеша. <a id="raw">Скачать данные выбранной серии</a>.</p>
</details>
</section></main>
<script>
const {summary:S,clips:C}=__DATA__;
const $=id=>document.getElementById(id),pct=(n,d)=>(100*n/d).toFixed(1).replace('.',',')+'%',ver=n=>n?'13':'12';
const teams=S.Teams,colors=['#86ddff','#ffc283'];
$('count').textContent=S.Series+' серий · '+S.Attempts.toLocaleString('ru')+' попыток';
$('head').textContent='В очных встречах Прайм 13 выиграл '+S.Wins+' из '+S.Duels+' серий у Прайма 12 ('+pct(S.Wins,S.Duels)+'). Самая длинная серия заняла '+S.Longest+' попыток.';
function row(id,vals){const tr=$(id).insertRow();for(const v of vals)tr.insertCell().textContent=v}
for(const t of S.Totals){
 const pair='Прайм '+ver(t.Shooter)+' / '+ver(t.Keeper),v=n=>n+' · '+pct(n,t.Count);
 row('results',[pair,t.Count,v(t.Instant),v(t.Goals),v(t.Caught),t.Parried,t.Count-t.Goals-t.Caught-t.Parried]);
 row('styles',[pair,...['ground','wide','carry','air','none'].map(k=>t.Styles[k]||0),t.Jump,t.Dive]);
}
const sum=(v,k)=>S.Totals.filter(t=>t.Keeper===v).reduce((a,t)=>a+t[k],0);
$('motion').textContent='Вратарь Прайма 13 нажал кнопку сразу в '+sum(1,'ImmediateInput')+' из '+sum(1,'Count')+' попыток. В '+sum(1,'Close')+' случаях пошёл навстречу, в '+sum(1,'Drop')+' отступил к воротам. До первого удара менял направление по горизонтали в '+sum(1,'Switched')+' случаях.';
const ctx=$('pitch').getContext('2d'),seek=$('seek'),style={none:'Без удара',air:'Прыжок',carry:'Ведение',wide:'Уход',ground:'Короткий'};
let g,f,k,i=0,current=-1,start=[],playing=false,last=0;
const result=a=>a.Goal?'Гол':a.Catch?'Ловля':a.Parry?'Отбито':'Нет гола';
const pad=n=>['→','←','↓','↑','','','B','A'].filter((_,j)=>n&(1<<j)).join(' ')||'—';
for(const c of C)$('game').add(new Option(teams[0]+' · '+ver(c.Mask&1)+'   /   '+teams[1]+' · '+ver(c.Mask&2),c.Mask));
function choose(mask,hit=0){
 stop();g=C.find(x=>x.Mask===mask)||C[0];f=g.Frames;k=g.Kicks;$('game').value=g.Mask;
 $('teams').children[0].textContent=teams[0];$('teams').children[2].textContent=teams[1];
 for(let z=0;z<2;z++)$('teams').children[z*2].style.color=colors[z];
 $('raw').href=g.File;$('caption').textContent='Итог '+g.Score0+' : '+g.Score1+' · '+k.length+' попыток. Для всех версий один старт № '+S.Seed+'.';
 seek.max=f.length-1;current=-1;start=k.map((_,j)=>f.findIndex(v=>v[1]===j));
 $('list').replaceChildren();k.forEach((a,j)=>{
  const b=document.createElement('button');b.style.setProperty('--team',colors[a.Side]);
  b.innerHTML='<b>'+(j+1)+'</b><span>'+style[a.Style]+'</span><b>'+result(a)+'</b>';
  b.title=teams[a.Side]+' · '+style[a.Style];b.onclick=()=>go(start[j]);$('list').append(b);
 });go(start[hit]||0);
}
function draw(v){
 const c=ctx,W=1000,H=570;
 // Keep the entire goal visible. Zoom out on long rebounds.
 const scale=Math.min(3.35,880/Math.max(1,930-Math.min(v[2],v[5],v[8])),
  255/Math.max(1,...[3,6,9].map(n=>Math.abs(v[n]-196)+v[n+1]*.55)));
 const X=x=>864+(x-912)*scale,Y=(y,z=0)=>285+(y-196-.55*z)*scale;
 function line(x1,y1,x2,y2,col,l=2){
  c.strokeStyle=col;c.lineWidth=l;c.beginPath();c.moveTo(x1,y1);c.lineTo(x2,y2);c.stroke()
 }
 function circ(x,y,r,fill,border){
  c.fillStyle=fill;c.beginPath();c.arc(x,y,r,0,Math.PI*2);c.fill();
  if(border){c.strokeStyle=border;c.lineWidth=3;c.stroke()}
 }
 c.fillStyle='#155c47';c.fillRect(0,0,W,H);
 for(let j=0;j<20;j++){c.fillStyle=j%2?'#17664c':'#196f53';c.fillRect(X(912-(j+1)*42),0,42*scale+1,H)}
 c.fillStyle='#21434a';c.fillRect(X(912),0,136,H);
 const white='#b3edd1b5';
 line(X(912),0,X(912),H,white,3);
 c.strokeStyle=white;c.lineWidth=3;c.strokeRect(X(789),Y(112),123*scale,160*scale);
 c.strokeRect(X(864),Y(147),48*scale,98*scale);
 circ(X(784),Y(193),5,white);
 const goalX=X(912),goalW=27*scale;
 c.fillStyle='#0c243380';c.fillRect(goalX,Y(164),goalW,64*scale);
 for(let j=0;j<=8;j++)line(goalX,Y(164+8*j),goalX+goalW,Y(164+8*j),'#e7f2eb75');
 for(let j=0;j<=4;j++)line(goalX+goalW*j/4,Y(164),goalX+goalW*j/4,Y(228),'#e7f2eb75');
 for(const y of [164,228]){line(goalX,Y(y),goalX+goalW,Y(y),'#fff',5);circ(goalX,Y(y),7,'white')}
 c.lineCap='round';
 for(const [n,col] of [[5,colors[1-(k[v[1]].Side)]],[8,'#fff5b4']]){
  for(let h=Math.max(i-11, start[v[1]]);h<i;h++){
   let a=f[h],b=f[h+1];c.globalAlpha=(12-i+h)/14;
   line(X(a[n]),Y(a[n+1],a[n+2]),X(b[n]),Y(b[n+1],b[n+2]),col,n===5?5:3)
  }
 }c.globalAlpha=1;
 function mark(n,label,color){
  let x=X(v[n]),y=Y(v[n+1],v[n+2]),foot=Y(v[n+1]),ball=n===8,r=ball?11:21;
  c.fillStyle='#06132277';c.beginPath();c.ellipse(x,foot+3,r*1.1,r*.48,0,0,Math.PI*2);c.fill();
  if(v[n+2]>5)line(x,foot,x,y,'#ffffff8c');
  circ(x,y,r,color,'#0e2032');if(ball){circ(x,y,4,'#1a2e3d');return}
  c.fillStyle='#08202b';c.font='bold 21px system-ui';c.textAlign='center';c.fillText(label,x,y+7);
 }
 const side=k[v[1]].Side;
 mark(2,Math.floor(k[v[1]].Kicker/2)+1,colors[side]);mark(5,'В',colors[1-side]);mark(8,'','#fff9ec');
 c.fillStyle='#091e2dcc';c.fillRect(0,0,277,44);c.font='bold 20px system-ui';c.textAlign='left';c.fillStyle='#e7f6fa';
 c.fillText('Высота мяча   '+v[10]+' пикс.',15,29);
}
function show(frame){
 i=Math.min(f.length-1,Math.max(0,frame));seek.value=i;const v=f[i],j=v[1],a=k[j];draw(v);
 $('score').textContent=v[13]+' : '+v[14];$('clock').textContent='Кадр '+(i+1)+' / '+f.length+' · шаг '+v[0];
 $('attack').textContent=pad(v[11]);$('guard').textContent=pad(v[12]);
 $('attack').style.color=colors[a.Side];$('guard').style.color=colors[1-a.Side];
 const phase=v[0]<a.Live?'Расстановка':a.Shot>0&&v[0]>=a.Shot?'Полёт и борьба за мяч':a.Pickup>0&&v[0]>=a.Pickup?'У бьющего мяч':'Разбег';
 const response=a.FirstMove<0?'без смещения':a.FirstMove===0?'с первого шага':'через '+a.FirstMove+' шагов';
 $('status').textContent='№ '+(j+1)+' · '+S.Players[a.Kicker]+' ('+teams[a.Side]+') · '+phase+' · Вратарь '+S.Players[11-a.Side]+' '+response;
 $('shot').disabled=a.Shot<0;
 if(current!==j){
  const list=$('list');if(current>=0)list.children[current].classList.remove('active');
  current=j;const b=list.children[j];b.classList.add('active');
  const r=b.getBoundingClientRect(),p=list.getBoundingClientRect();
  if(r.top<p.top||r.bottom>p.bottom)list.scrollTop+=r.top-p.top-40;
 }
}
function stop(){playing=false;$('play').textContent='Смотреть'}
function go(frame){stop();show(frame)}
function tick(t){
 if(!playing)return;
 const dt=50/Number($('rate').value);
 if(t-last>=dt){last=t;show(i+1);if(i===f.length-1)stop()}
 if(playing)requestAnimationFrame(tick);
}
function toggle(){if(playing){stop();return}if(i===f.length-1)show(0);playing=true;$('play').textContent='Пауза';last=performance.now();requestAnimationFrame(tick)}
$('game').onchange=e=>choose(+e.target.value);seek.oninput=()=>go(+seek.value);
$('play').onclick=toggle;$('prev').onclick=()=>go(i-1);$('next').onclick=()=>go(i+1);
$('shot').onclick=()=>{const shot=k[current].Shot,j=f.findIndex(v=>v[0]===shot);if(j>=0)go(j)};
document.addEventListener('keydown',e=>{
 if(e.target.tagName==='SELECT')return;
 if(e.code==='Space'){e.preventDefault();if(!e.repeat)toggle()}
 if(e.key==='ArrowRight'||e.key==='ArrowLeft'){e.preventDefault();go(i+(e.key==='ArrowRight'?1:-1))}
});
function openHash(){const params=new URLSearchParams(location.hash.slice(1));choose(+(params.get('game')??3),+(params.get('kick')??1)-1)}
window.onhashchange=openHash;openHash();
</script></html>
""";

    private sealed class Kick
    {
        public int Kicker { get; init; }
        public int Side => Kicker & 1;
        public int Start { get; init; }
        public int Live { get; set; } = -1;
        public int FirstMove { get; set; } = -1;
        public int FirstPad { get; set; }
        public int FirstX { get; set; }
        public bool Switched { get; set; }
        public int MaxShift { get; set; }
        public int Pickup { get; set; } = -1;
        public int Shot { get; set; } = -1;
        public int ShotY { get; set; }
        public int ShotZ { get; set; }
        public int MaxHeight { get; set; }
        public int KeeperDepth { get; set; }
        public bool Goal { get; set; }
        public bool Catch { get; set; }
        public bool Jump { get; set; }
        public bool Dive { get; set; }
        public bool Parry { get; set; }
        public int Actions { get; set; }
        public string Style => Shot < 0 ? "none" : MaxHeight >= 15 ? "air" :
            MaxShift >= 9 ? "wide" : Shot - Pickup > 16 ? "carry" : "ground";
    }

    private sealed record Game(int Left, int Right, int Seed, int Mask, int Steps, string Hash,
        int Score0, int Score1, List<Kick> Kicks);
    private sealed class Tape
    {
        public List<int[]> Frames { get; } = [];
        public List<byte> Pads { get; } = [];
    }
    private static MatchConfig Config(ClassicPrgRom rom, int left, int right)
    {
        TeamLineup Sheet(int side, int team)
        {
            var record = TeamRecord.FromClassic(rom, Teams.EngineTeam(team));
            var pick = CoachLineup.Pick(record, team, side, 0, true);
            var order = Enumerable.Range(0, 6).Select(i => TeamLineup.HumanNumber(side, i)).ToArray();
            return new TeamLineup(pick.Formation, pick.Characters, order, order[0]);
        }
        return new MatchConfig(6, 6, mode: MatchMode.PenaltyTournament, team0: left, team1: right,
            lineup0: Sheet(0, left), lineup1: Sheet(1, right), goalReplays: false);
    }

    private static int Height(ClassicFieldObject obj) => Math.Max(0, (int)(short)obj.Z);

    private static Game Play(ClassicPrgRom rom, int left, int right, ushort seed, int mask, Tape? tape = null)
    {
        var config = Config(rom, left, right);
        var match = MatchStarter.Start(config, rom, seed).Match(rom, MatchRules.ForNetplay(config));
        match.ViewRule = config.ViewRule;
        match.Facts = [];
        var controllers = new PrimePenalties[2];
        var bots = new HumanControl[] { new(), new() };
        for (int side = 0; side < 2; side++)
        {
            controllers[side] = new PrimePenalties(config.ViewRule, (mask & 1 << side) != 0);
            for (int obj = side; obj < 12; obj += 2) bots[side].SetObject(obj + 1, (byte)obj);
        }
        var kicks = new List<Kick>();
        Kick? current = null;
        var pads = new byte[12];
        int step = 0;
        while (!match.Over)
        {
            if (++step > 50000) throw new InvalidOperationException($"Series {left}/{right}, seed {seed}, mask {mask} stalled after {kicks.Count} attempts");
            var before = new ClassicMatchState(match.Ram);
            Array.Clear(pads);
            for (int side = 0; side < 2; side++)
                controllers[side].Play(match.Ram, match.Humans!, bots[side], pads, before.Shootout);
            if (before.Subscreen > 2 && step % 8 == 0) Array.Fill(pads, (byte)0x80);
            bool playing = before.Subscreen is 1 or 2 && before.Shootout;
            int objK = current?.Kicker ?? 0;
            int keeper = 10 + (1 - (objK & 1));
            var keeperBefore = before.Fields.Player(keeper);
            int x = keeperBefore.X, y = keeperBefore.Y, z = Height(keeperBefore);
            if (playing && current != null)
            {
                // After a foul the ball can already be live on screen 1.
                // C57D starts routing input when the fade has finished.
                if (current.Live < 0 && (before.Subscreen == 2 || (before.FadeFlags >= 0x80 && (before.Flags & 0x20) != 0)))
                {
                    current.Live = step;
                    current.FirstPad = pads[keeper];
                }
                if (current.Pickup < 0 && before.Held && before.LastOwner == objK) current.Pickup = step;
                if (current.Shot < 0)
                {
                    var kicker = before.Fields.Player(objK);
                    current.MaxHeight = Math.Max(current.MaxHeight, Height(kicker));
                    current.MaxShift = Math.Max(current.MaxShift, Math.Abs(kicker.Y - 193));
                }
                if (pads[keeper] != 0) current.Actions++;
            }
            tape?.Pads.AddRange(pads);
            match.Step(pads);
            var after = new ClassicMatchState(match.Ram);
            var ball = after.Fields.Ball;
            var keeperAfter = after.Fields.Player(keeper);
            if (playing && current != null)
            {
                int dx = keeperAfter.X - x;
                if (current.Live >= 0 && current.FirstMove < 0 && (dx != 0 || keeperAfter.Y != y || Height(keeperAfter) != z))
                {
                    current.FirstMove = step - current.Live;
                    current.FirstX = Math.Sign(dx);
                }
                if (current.FirstX * dx < 0 && current.Shot < 0) current.Switched = true;
                int action = after.Movement(keeper) & 127;
                current.Dive |= action is 0x3E or 0x3F;
                current.Jump |= action == 0x52;
                if (tape != null)
                {
                    var kicker = after.Fields.Player(objK);
                    tape.Frames.Add([step, kicks.Count - 1, kicker.X, kicker.Y, Height(kicker),
                        keeperAfter.X, keeperAfter.Y, Height(keeperAfter), ball.X, ball.Y, Height(ball),
                        pads[objK], pads[keeper], after.Scoreboard.Goals(0), after.Scoreboard.Goals(1)]);
                }
            }
            foreach (var fact in match.Facts)
            {
                if (fact.Action == MatchAction.ShootoutKick)
                {
                    current = new Kick { Kicker = fact.Player, Start = step };
                    kicks.Add(current);
                }
                else if (current != null)
                {
                    if (fact.Action == MatchAction.Shot && current.Shot < 0)
                    {
                        current.Shot = step;
                        current.ShotY = ball.Y;
                        current.ShotZ = Height(ball);
                        current.KeeperDepth = 912 - keeperAfter.X;
                    }
                    if (fact.Action == MatchAction.Goal) current.Goal = true;
                    if (fact.Action == MatchAction.Contact && fact.Player == keeper)
                    {
                        current.Catch |= fact.Detail == 0x0F;
                        current.Parry |= fact.Detail is 0x10 or 0x17;
                    }
                }
            }
        }
        var board = new ClassicScoreboard(match.Ram);
        for (int side = 0; side < 2; side++)
            if (board.Goals(side) != kicks.Count(k => k.Goal && k.Side == side))
                throw new InvalidDataException("Penalty events disagree with the scoreboard.");
        return new Game(left, right, seed, mask, step, match.Hash().ToString("X16"), board.Goals(0), board.Goals(1), kicks);
    }
}
