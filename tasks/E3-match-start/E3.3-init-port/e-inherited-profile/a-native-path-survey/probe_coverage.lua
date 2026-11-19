-- E3.3.e.1: code coverage of the menu path from power-on to the first kickoff entry (07:C478 with $58 = 0, $59 = 0).
-- Input pattern (KUNIO_COV.pattern):
--   "random": seeded (KUNIO_COV.seed) random single buttons / A+Start every 10 frames, held 6;
--   "default": P1 A+Start for the first 8 of every 120 frames (the E3.1.a route);
--   "script": KUNIO_COV.script = { {frame, p1buttons-string}, ... } held from that frame on (e.g. "right", "a,start").
-- Writes <output>.screens.txt (frame, $58, $59 on every change) and <output>.pcs.txt (one line per executed PRG ROM
-- offset in hex, with the first $58/$59 at which it ran). Read-only: no RAM/ROM writes.
local cfg = KUNIO_COV
local function read(a) return emu.read(a, emu.memType.nesInternalRam, false) end
local seen, order = {}, {}
local screens = io.open(cfg.output .. ".screens.txt", "w")
local last58, last59 = -1, -1
local finished = false
local held = {}
local names = {"up", "down", "left", "right", "a", "b", "start", "select"}
local randomHeld, randomUntil = {}, -1
if cfg.pattern == "random" then math.randomseed(cfg.seed or 1) end
local function buttons(frame)
    if cfg.pattern == "random" then
        -- every 10 frames: a new random choice (nothing, one button, or A+Start), held for 6 frames
        if frame >= randomUntil then
            randomHeld = {}
            local r = math.random(0, 10)
            if r >= 1 and r <= 8 then randomHeld[names[r]] = true
            elseif r == 9 then randomHeld.a = true; randomHeld.start = true end
            randomUntil = frame + 10
        end
        if randomUntil - frame <= 4 then return {} end
        return randomHeld
    end
    if cfg.pattern == "default" then
        local down = frame % 120 < 8
        return {a = down, start = down}
    end
    local b = {}
    for _, step in ipairs(cfg.script) do
        if frame >= step[1] then b = {} ; for name in string.gmatch(step[2], "[^,]+") do b[name] = true end end
    end
    -- hold each scripted press for 8 frames out of every 30 so that menus see new presses
    if frame % 30 >= 8 then return {} end
    return b
end
local function inject()
    emu.setInput(buttons(emu.getState().frameCount), 0, 0)
    emu.setInput({}, 0, 1)
end
emu.addEventCallback(inject, emu.eventType.inputPolled)
emu.addMemoryCallback(inject, emu.callbackType.exec, 0xEE06, 0xEE06, emu.cpuType.nes)
emu.addMemoryCallback(function(address)
    local a = emu.convertAddress(address, emu.memType.nesMemory, emu.cpuType.nes)
    if a.memType ~= emu.memType.nesPrgRom then return end
    if seen[a.address] == nil then
        seen[a.address] = string.format("%02X/%02X", read(0x58), read(0x59))
        order[#order + 1] = a.address
    end
end, emu.callbackType.exec, 0x8000, 0xFFFF, emu.cpuType.nes)
emu.addEventCallback(function()
    local s58, s59 = read(0x58), read(0x59)
    if s58 ~= last58 or s59 ~= last59 then
        screens:write(string.format("%d %02X %02X\n", emu.getState().frameCount, s58, s59))
        last58, last59 = s58, s59
    end
    if not finished and emu.getState().frameCount >= (cfg.frames or 4000) then
        finished = true
        local out = io.open(cfg.output .. ".pcs.txt", "w")
        for _, o in ipairs(order) do out:write(string.format("%05X %s\n", o, seen[o])) end
        out:close(); screens:write("end limit\n"); screens:close(); emu.stop(0)
    end
end, emu.eventType.endFrame)
emu.addMemoryCallback(function()
    if finished or cfg.stopAtKickoff == false then return end
    if read(0x58) == 0 and read(0x59) == 0 and read(0x58B) < 0x80 then
        finished = true
        local out = io.open(cfg.output .. ".pcs.txt", "w")
        for _, o in ipairs(order) do out:write(string.format("%05X %s\n", o, seen[o])) end
        out:close()
        screens:write(string.format("%d kickoff\n", emu.getState().frameCount)); screens:close()
        emu.stop(0)
    end
end, emu.callbackType.exec, 0xC478, 0xC478, emu.cpuType.nes)
