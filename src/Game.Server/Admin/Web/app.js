// E29.g (docs/ADMIN.md §8): the admin panel. The token stays in this tab's sessionStorage and goes as a bearer header; live data
// comes from GET /api/events read with fetch streaming (EventSource cannot send headers). Data is written with textContent only.
"use strict";
(function () {
  const TOKEN = "kunio-admin-token", LANG = "kunio-admin-lang", MAX_LOG = 2000;
  let lang = localStorage.getItem(LANG) === "en" ? "en" : "ru";
  let token = sessionStorage.getItem(TOKEN) || "";
  let last = null;                       // the latest { status, players }
  let stream = null;                     // the events request's AbortController
  const log = new Map();                 // seq -> line

  const $ = id => document.getElementById(id);
  const t = key => (window.I18N[lang] && window.I18N[lang][key]) || window.I18N.ru[key] || key;
  const fill = (text, values) => text.replace(/\{(\w+)\}/g, (_, k) => String(values[k]));

  function el(tag, text, cls) {
    const e = document.createElement(tag);
    if (text !== undefined && text !== null) e.textContent = String(text);
    if (cls) e.className = cls;
    return e;
  }

  function translate() {
    document.documentElement.lang = lang;
    document.querySelectorAll("[data-i18n]").forEach(e => { e.textContent = t(e.dataset.i18n); });
    document.querySelectorAll("[data-i18n-placeholder]").forEach(e => { e.placeholder = t(e.dataset.i18nPlaceholder); });
    $("lang").textContent = lang === "ru" ? "EN" : "RU";
    if (last) render(last);
    renderLog();
  }

  async function api(path, options) {
    const o = Object.assign({}, options || {});
    o.headers = Object.assign({ "Authorization": "Bearer " + token }, o.headers || {});
    const r = await fetch(path, o);
    if (r.status === 401) { logout(t("login.wrong")); throw new Error("token"); }
    return r;
  }

  // ---- login ----

  async function login(candidate) {
    const r = await fetch("/api/status", { headers: { "Authorization": "Bearer " + candidate } });
    if (r.ok) {
      token = candidate;
      sessionStorage.setItem(TOKEN, token);
      show(true);
      start();
      return;
    }
    $("login-error").textContent = r.status === 429 ? t("login.attempts") : r.status === 421 ? t("login.host") : t("login.wrong");
  }

  function logout(message) {
    token = "";
    sessionStorage.removeItem(TOKEN);
    if (stream) stream.abort();
    show(false);
    $("login-error").textContent = message || "";
  }

  function show(inside) {
    $("login").hidden = inside;
    $("overview").hidden = !inside;
    $("tabs").hidden = !inside;
    $("logout").hidden = !inside;
    $("conn").textContent = "";
  }

  // ---- live data ----

  async function start() {
    try {
      const r = await api("/api/log?after=0&limit=" + MAX_LOG);
      if (r.ok) (await r.json()).lines.forEach(addLine);
      renderLog();
    } catch (e) { /* the stream below retries */ }
    events();
  }

  async function events() {
    if (!token) return;
    stream = new AbortController();
    try {
      const r = await api("/api/events", { signal: stream.signal });
      if (!r.ok || !r.body) throw new Error("events " + r.status);
      connected(true);
      const reader = r.body.getReader(), decoder = new TextDecoder();
      let buffer = "";
      for (;;) {
        const { value, done } = await reader.read();
        if (done) break;
        buffer += decoder.decode(value, { stream: true });
        let end;
        while ((end = buffer.indexOf("\n\n")) >= 0) {
          onEvent(buffer.slice(0, end));
          buffer = buffer.slice(end + 2);
        }
      }
    } catch (e) {
      if (!token) return;                                                        // logged out: the stream was aborted
    }
    connected(false);
    if (token) setTimeout(events, 2000);
  }

  function onEvent(block) {
    let name = "message", data = "";
    for (const line of block.split("\n")) {
      if (line.startsWith("event: ")) name = line.slice(7);
      else if (line.startsWith("data: ")) data += line.slice(6);
    }
    if (!data) return;
    const value = JSON.parse(data);
    if (name === "snapshot") { last = value; render(value); }
    else if (name === "log") { addLine(value); renderLog(); }
  }

  function connected(live) {
    const c = $("conn");
    c.textContent = t(live ? "conn.live" : "conn.lost");
    c.className = "badge " + (live ? "ok" : "bad");
  }

  // ---- rendering ----

  function duration(ms) {
    let s = Math.max(0, Math.floor(ms / 1000));
    const d = Math.floor(s / 86400); s -= d * 86400;
    const h = Math.floor(s / 3600); s -= h * 3600;
    const m = Math.floor(s / 60); s -= m * 60;
    if (d > 0) return `${d} ${t("d")} ${h} ${t("h")}`;
    if (h > 0) return `${h} ${t("h")} ${m} ${t("min")}`;
    return m > 0 ? `${m} ${t("min")} ${s} ${t("s")}` : `${s} ${t("s")}`;
  }

  function list(dl, rows) {
    dl.replaceChildren();
    for (const [key, value] of rows) { dl.append(el("dt", t(key)), el("dd", value)); }
  }

  function render(v) {
    const s = v.status, room = s.room, server = s.server, match = s.match;
    const name = id => { const p = v.players.find(x => x.id === id); return p ? `${p.name} (${id})` : String(id); };
    list($("room-info"), [
      ["k.name", room.name], ["k.id", room.id], ["k.phase", t("phase." + room.phase)], ["k.locked", t(room.locked ? "yes" : "no")],
      ["k.players", fill(t("players.count"), { players: room.players, humans: room.humans, spectators: room.spectators, kept: room.keptSlots })
        + ` / ${room.maxPlayers}`],
      ["k.host", room.hostPlayerId ? name(room.hostPlayerId) : t("none")],
      ["k.teams", room.teams.map(x => `${x.name || x.team}${x.captain ? " — " + name(x.captain) : ""}`).join(" : ")],
      ["k.series", `${room.series.games}: ${room.series.wins[0]}–${room.series.wins[1]}`],
    ]);
    list($("server-info"), [
      ["k.version", server.version], ["k.protocol", server.protocol], ["k.content", server.content],
      ["k.hash", server.gameplayHash.slice(0, 16) + "…"], ["k.uptime", duration(server.uptimeMs)], ["k.port", server.port],
      ["k.allowlist", server.allowlist === null ? t("off") : server.allowlist], ["k.bans", server.bans === null ? t("none") : server.bans],
    ]);
    if (!match) list($("match-info"), [["k.state", t("noMatch")]]);
    else {
      const state = match.breakHeld ? t("break") + (match.teamWaits[0] || match.teamWaits[1] ? ", " + t("teamWaits") : "")
        : match.paused ? t("paused") : t("playing");
      const clock = match.clockSeconds === null ? "—" : `${Math.floor(match.clockSeconds / 60)}:${String(match.clockSeconds % 60).padStart(2, "0")}`;
      list($("match-info"), [
        ["k.state", state], ["k.half", match.half === null ? "—" : match.half], ["k.clock", clock],
        ["k.score", match.score ? `${match.score[0]} : ${match.score[1]}` : "—"], ["k.step", match.step],
        ["k.late", match.lateInputs], ["k.resyncs", match.resyncs],
      ]);
    }
    players(v.players, Date.parse(server.startedAt) + server.uptimeMs);
  }

  function players(rows, serverNow) {
    const body = $("players").tBodies[0];
    body.replaceChildren();
    for (const p of rows) {
      const tr = el("tr", null, p.keptUntil ? "kept" : "");
      const nameCell = el("td", p.name);
      if (p.host) nameCell.append(el("span", "★ " + t("hostMark"), "mark"));
      if (p.captain) nameCell.append(el("span", "Ⓒ " + t("captain"), "mark"));
      const place = p.side === null ? "—" : `${t("side")} ${p.side + 1}, ${p.position === 5 ? t("keeper") : t("pos") + " " + (p.position + 1)}`;
      let health = t("health." + p.health);
      if (p.keptUntil) health += ` (${t("kept")} ${duration(Date.parse(p.keptUntil) - serverNow)})`;
      else if (p.waitingToJoin) health += ` (${t("waiting")})`;
      tr.append(el("td", p.id), nameCell, el("td", p.address || "—"), el("td", p.number || "—"), el("td", place),
        el("td", t("role." + p.role)), el("td", health, "health-" + p.health), el("td", p.rttMs < 0 ? "—" : p.rttMs + " ms"),
        el("td", t(p.packMatches ? "pack.ok" : "pack.bad")));
      body.append(tr);
    }
  }

  function addLine(line) {
    log.set(line.seq, line);
    if (log.size > MAX_LOG) log.delete(log.keys().next().value);
  }

  function renderLog() {
    const box = $("log"), filter = $("log-filter").value.trim().toLowerCase();
    const atEnd = box.scrollTop + box.clientHeight >= box.scrollHeight - 4;
    const lines = [...log.values()].sort((a, b) => a.seq - b.seq)
      .filter(l => !filter || l.text.toLowerCase().includes(filter))
      .map(l => `${l.time.slice(11, 19)}  ${l.text}`);
    box.textContent = lines.join("\n");
    if (atEnd) box.scrollTop = box.scrollHeight;
  }

  // ---- start ----

  document.addEventListener("DOMContentLoaded", () => {
    $("login-form").addEventListener("submit", e => { e.preventDefault(); login($("token").value.trim()); });
    $("logout").addEventListener("click", () => logout(""));
    $("lang").addEventListener("click", () => { lang = lang === "ru" ? "en" : "ru"; localStorage.setItem(LANG, lang); translate(); });
    $("log-filter").addEventListener("input", renderLog);
    translate();
    if (token) { show(true); start(); } else show(false);
  });
})();
