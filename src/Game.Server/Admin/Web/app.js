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
    buildSettings();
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

  let tab = "overview";
  const TABS = ["overview", "settings", "admin"];

  function show(inside) {
    $("login").hidden = inside;
    for (const id of TABS) $(id).hidden = !inside || id !== tab;
    $("tabs").hidden = !inside;
    $("logout").hidden = !inside;
    if (!inside) $("conn").textContent = "";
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
    roomActions(v.status);
    countdownInfo(server);
    if (!settingsTouched) fillSettings(room);
  }

  let playersKey = "";

  function players(rows, serverNow) {
    const key = JSON.stringify([rows, last.status.room.phase, last.status.match && [last.status.match.paused], lang, Math.floor(serverNow / 1000)]);
    if (key === playersKey) return;                                              // same rows: keep the buttons under the mouse
    playersKey = key;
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
        el("td", t(p.packMatches ? "pack.ok" : "pack.bad")), playerActions(p));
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


  // ---- actions (E29.h, docs/ADMIN.md §5) ----

  function toast(text, ok) {
    const box = $("toast");
    box.textContent = text;
    box.className = ok ? "ok" : "bad";
    box.hidden = false;
    clearTimeout(toast.timer);
    toast.timer = setTimeout(() => { box.hidden = true; }, ok ? 3000 : 8000);
  }

  // Sends an action; shows the server's error (or the answer's extra fields through done) and answers the JSON or null.
  async function act(method, path, body, done) {
    try {
      const r = await api(path, { method, headers: { "Content-Type": "application/json" }, body: JSON.stringify(body || {}) });
      let json = null;
      try { json = await r.json(); } catch (e) { /* no body */ }
      if (!r.ok) {
        toast(`${t("error")} ${r.status}${json && json.error ? " " + json.error : ""}: ${json && json.message ? json.message : ""}`, false);
        return null;
      }
      toast(done ? done(json) : t("done"), true);
      return json;
    } catch (e) {
      if (e.message !== "token") toast(t("error") + ": " + e.message, false);
      return null;
    }
  }

  const ask = (key, values) => window.confirm(fill(t(key), values || {}));

  function button(key, onClick, why, danger) {
    const b = el("button", t(key), danger ? "danger" : "");
    b.type = "button";
    if (why) { b.disabled = true; b.title = t(why); }
    b.addEventListener("click", onClick);
    return b;
  }

  // The reason (an i18n key) an action is not allowed now, "" when it is.
  function refused(action, status, p) {
    const phase = status.room.phase, match = status.match;
    switch (action) {
      case "captain": return ["room", "teamSelect", "tactics", "result"].includes(phase) ? "" : "why.captain";
      case "free": return !(p && p.keptUntil) ? "why.notKept" : ["match", "result"].includes(phase) ? "" : "why.matchOnly";
      case "host": return p && p.host ? "why.already" : p && p.keptUntil ? "why.gone" : "";
      case "kick": case "toList": return p && p.keptUntil ? "why.gone" : action === "toList" && p && p.role !== "player" ? "why.noNumber" : "";
      case "resetDraft": case "settings": return phase === "room" ? "" : "why.roomOnly";
      case "forceStart": return phase === "tactics" ? "" : "why.tacticsOnly";
      case "abort": return phase === "match" ? "" : "why.matchOnly";
      case "nextGame": return phase === "result" ? "" : "why.resultOnly";
      case "releasePause": return match && match.paused ? "" : "why.notPaused";
      case "endBreak": return match && match.breakHeld ? "" : "why.noBreak";
    }
    return "";
  }

  function playerActions(p) {
    const s = last.status, cell = el("td"), box = el("div", null, "actions"), who = { name: p.name, id: p.id };
    const path = `/api/players/${p.id}/`;
    box.append(
      button("a.kick", () => {
        if (!ask("ask.kick", who)) return;
        const reason = window.prompt(t("ask.reason"), "");
        if (reason !== null) act("POST", path + "kick", { reason });
      }, refused("kick", s, p), true),
      button("a.ban", () => banPlayer(p), "", true),
      button("a.host", () => act("POST", path + "host"), refused("host", s, p)),
      button("a.captain", () => {
        let body = {};
        if (p.role === "list" || p.side === null) {
          const side = window.prompt(t("ask.side"), "1");
          if (side === null) return;
          body = { side: Number(side) - 1 };
        }
        act("POST", path + "captain", body);
      }, refused("captain", s, p)),
      button("a.toList", () => { if (s.room.phase === "room" || ask("ask.toList", who)) act("POST", path + "to-list"); }, refused("toList", s, p)),
      button("a.free", () => { if (ask("ask.free", { number: p.number })) act("POST", `/api/slots/${p.number}/free`); }, refused("free", s, p), true));
    cell.append(box);
    return cell;
  }

  async function banPlayer(p) {
    const byIp = p.address && window.confirm(fill(t("ask.banIp"), { name: p.name, address: p.address }));
    if (!byIp && !ask("ask.banName", { name: p.name })) return;
    const minutes = window.prompt(t("ask.minutes"), "");
    if (minutes === null) return;
    const reason = window.prompt(t("ask.reason"), "");
    if (reason === null) return;
    const body = { kind: byIp ? "ip" : "name", value: byIp ? p.address : p.name, reason };
    if (minutes.trim()) body.minutes = Number(minutes);
    if (await act("POST", "/api/bans", body, j => fill(t("ban.added"), { id: j.id, kicked: j.kicked.length }))) loadBans();
  }

  function roomActions(status) {
    const box = $("room-actions");
    box.replaceChildren(
      button("a.resetDraft", () => { if (ask("ask.resetDraft")) act("POST", "/api/room/reset-draft"); }, refused("resetDraft", status)),
      button("a.forceStart", () => { if (ask("ask.forceStart")) act("POST", "/api/room/force-start"); }, refused("forceStart", status)),
      button("a.abort", () => { if (ask("ask.abort")) act("POST", "/api/room/abort-match"); }, refused("abort", status), true),
      button("a.releasePause", () => act("POST", "/api/room/release-pause"), refused("releasePause", status)),
      button("a.endBreak", () => { if (ask("ask.endBreak")) act("POST", "/api/room/end-break"); }, refused("endBreak", status)),
      button("a.nextGame", () => act("POST", "/api/room/next-game", { newSeries: false }), refused("nextGame", status)),
      button("a.newSeries", () => { if (ask("ask.newSeries")) act("POST", "/api/room/next-game", { newSeries: true }); }, refused("nextGame", status)));
  }

  function countdownInfo(server) {
    $("countdown-info").textContent = server.shutdownAt
      ? fill(t(server.shutdownKind === "restart" ? "countdown.restartAt" : "countdown.shutdownAt"),
        { left: duration(Date.parse(server.shutdownAt) - Date.now()) })
      : t("countdown.none");
    $("do-cancel").disabled = !server.shutdownAt;
  }

  // ---- settings (the Room's match settings, MatchConfig's ranges) ----

  const FIELDS = [
    ["mode", ["minibattle", "penaltyTournament", "penaltyTraining"]], ["winTarget", 1, 99, 1], ["goalReplays", "bool"],
    ["replaySeconds", [2, 3, 4, 5, 0]], ["replaySlowdown", 1, 4, 1], ["halfSeconds", 60, 600, 60], ["overtime", "bool"],
    ["overtimeSeconds", 30, 600, 30], ["penalties", "bool"], ["botSpeed", ["normal", "medium", "hard", "r5", "prime"]], ["humidity", 0, 100, 20],
    ["rain", 0, 4, 1], ["wind", 0, 4, 1], ["surface", ["grass", "ground", "sand"]], ["lightning", 0, 3, 1], ["tornado", 0, 3, 1],
    ["autoban", "bool"], ["autobanCount", 0, 10, 1], ["captainMayMoveHumans", "bool"], ["allowSameTeam", "bool"],
    ["view", ["classic", "wide", "fill"]], ["shots", ["original", "hack"]], ["skills", ["original", "hack"]],
    ["simulationFps", [20, 30]],
  ];
  let settingsTouched = false;

  function buildSettings() {
    const form = $("settings-form");
    form.replaceChildren();
    for (const [name, a, max, step] of FIELDS) {
      const label = el("label");
      label.append(el("span", t("set." + name)));
      let input;
      if (Array.isArray(a)) {
        input = el("select");
        for (const v of a) {
          const label = name === "simulationFps" ? t("speed." + v) :
            name === "replaySeconds" && v === 0 ? t("opt.lastShot") : typeof v === "number" ? String(v) : t("opt." + v);
          const o = el("option", label);
          o.value = v;
          input.append(o);
        }
      } else if (a === "bool") { input = el("input"); input.type = "checkbox"; }
      else { input = el("input"); input.type = "number"; input.min = a; input.max = max; input.step = step; }
      input.id = "set-" + name;
      input.addEventListener("input", () => { settingsTouched = true; });
      label.append(input);
      form.append(label);
    }
    const row = el("div", null, "actions"), save = el("button", t("save")), reset = el("button", t("reload"));
    save.type = "submit"; reset.type = "button";
    reset.addEventListener("click", () => { settingsTouched = false; if (last) fillSettings(last.status.room); });
    row.append(save, reset);
    form.append(row);
    if (last) fillSettings(last.status.room);
  }

  function fillSettings(room) {
    for (const [name, a] of FIELDS) {
      const input = $("set-" + name), value = room.settings[name];
      if (!input) continue;
      if (name === "simulationFps") {
        // A server configured for a compatibility run may still report 60.
        // Preserve it on unrelated edits without making it a selectable speed.
        const current = input.querySelector("option[disabled]");
        if (value === 60 && !current) {
          const legacy = el("option", t("speed.60"));
          legacy.value = 60;
          legacy.hidden = legacy.disabled = true;
          input.append(legacy);
        } else if (value !== 60 && current) current.remove();
      }
      if (a === "bool") input.checked = !!value; else input.value = String(value);
    }
    const why = refused("settings", last.status);
    $("settings-form").querySelectorAll("input, select, button[type=submit]").forEach(e => { e.disabled = !!why; e.title = why ? t(why) : ""; });
    if (document.activeElement && document.activeElement.closest("#room-form")) return;
    $("room-name").value = room.name;
    $("room-locked").checked = room.locked;
    $("room-max").value = room.maxPlayers;
  }

  async function saveSettings(e) {
    e.preventDefault();
    const body = {};
    for (const [name, a] of FIELDS) {
      const input = $("set-" + name);
      body[name] = a === "bool" ? input.checked : Array.isArray(a) && typeof a[0] === "string" ? input.value : Number(input.value);
    }
    if (await act("PUT", "/api/room/settings", body)) settingsTouched = false;
  }

  function saveRoom(e) {
    e.preventDefault();
    const room = last.status.room, body = {};
    const name = $("room-name").value, locked = $("room-locked").checked, max = Number($("room-max").value);
    if (name !== room.name) body.name = name;
    if (locked !== room.locked) body.locked = locked;
    if (max !== room.maxPlayers) body.maxPlayers = max;
    if (Object.keys(body).length === 0) { toast(t("nothing"), true); return; }
    act("PUT", "/api/room", body);
  }

  // ---- server tab: notice, countdown, key, state, bans, allowlist ----

  async function loadBans() {
    try {
      const r = await api("/api/bans");
      const body = $("bans").tBodies[0];
      body.replaceChildren();
      if (!r.ok) return;
      for (const b of await r.json()) {
        const tr = el("tr");
        const del = button("a.unban", async () => { if (ask("ask.unban", b) && await act("DELETE", `/api/bans/${b.id}`)) loadBans(); });
        tr.append(el("td", b.id), el("td", b.kind === "ip" ? "IP" : t("ban.name")), el("td", b.value),
          el("td", b.expires ? new Date(b.expires).toLocaleString() : t("forever")), el("td", b.reason), el("td"));
        tr.lastChild.append(del);
        body.append(tr);
      }
    } catch (e) { /* shown by api */ }
  }

  async function loadAllowlist() {
    try {
      const r = await api("/api/allowlist");
      if (!r.ok) return;
      const a = await r.json();
      $("allow-text").value = a.lines.join("\n");
      $("allow-text").disabled = $("allow-save").disabled = !a.enabled;
      $("allow-info").textContent = t(a.enabled ? "allow.on" : "allow.off");
    } catch (e) { /* shown by api */ }
  }

  function countdown(kind) {
    const seconds = Number($("countdown-seconds").value);
    if (!ask(kind === "shutdown" ? "ask.shutdown" : "ask.restart", { seconds })) return;
    act("POST", kind === "shutdown" ? "/api/shutdown" : "/api/room/restart", { seconds });
  }

  function wire() {
    $("tabs").querySelectorAll("button").forEach(b => b.addEventListener("click", () => {
      tab = b.dataset.tab;
      $("tabs").querySelectorAll("button").forEach(x => x.classList.toggle("active", x === b));
      show(true);
      if (tab === "admin") { loadBans(); loadAllowlist(); }
    }));
    $("settings-form").addEventListener("submit", saveSettings);
    $("room-form").addEventListener("submit", saveRoom);
    $("notice-form").addEventListener("submit", async e => {
      e.preventDefault();
      if (await act("POST", "/api/notice", { text: $("notice-text").value })) $("notice-text").value = "";
    });
    $("do-shutdown").addEventListener("click", () => countdown("shutdown"));
    $("do-restart").addEventListener("click", () => countdown("restart"));
    $("do-cancel").addEventListener("click", () => act("DELETE", "/api/shutdown"));
    $("key-form").addEventListener("submit", async e => {
      e.preventDefault();
      if (!ask("ask.key")) return;
      if (await act("POST", "/api/room/key", { key: $("key-text").value })) $("key-text").value = "";
    });
    $("do-reset-state").addEventListener("click", () => { if (ask("ask.resetState")) act("DELETE", "/api/state"); });
    $("ban-form").addEventListener("submit", async e => {
      e.preventDefault();
      const body = { kind: $("ban-kind").value, value: $("ban-value").value.trim(), reason: $("ban-reason").value };
      if ($("ban-minutes").value.trim()) body.minutes = Number($("ban-minutes").value);
      if (!ask("ask.banValue", body)) return;
      if (await act("POST", "/api/bans", body, j => fill(t("ban.added"), { id: j.id, kicked: j.kicked.length }))) {
        $("ban-value").value = $("ban-minutes").value = $("ban-reason").value = "";
        loadBans();
      }
    });
    $("allow-save").addEventListener("click", () => {
      const lines = $("allow-text").value.split("\n").map(l => l.trim()).filter(l => l.length > 0);
      act("PUT", "/api/allowlist", { lines }, j => j.notCovered.length ? fill(t("allow.notCovered"), { ids: j.notCovered.join(", ") }) : t("done"));
    });
    $("allow-reload").addEventListener("click", loadAllowlist);
  }

  // ---- start ----

  document.addEventListener("DOMContentLoaded", () => {
    $("login-form").addEventListener("submit", e => { e.preventDefault(); login($("token").value.trim()); });
    $("logout").addEventListener("click", () => logout(""));
    $("lang").addEventListener("click", () => { lang = lang === "ru" ? "en" : "ru"; localStorage.setItem(LANG, lang); translate(); });
    $("log-filter").addEventListener("input", renderLog);
    wire();
    translate();
    if (token) { show(true); start(); } else show(false);
  });
})();
