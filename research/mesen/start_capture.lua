-- E3.4: power-on to the first match step (07:C478 with $58 = 0, $59 = 0) with a scripted menu route
-- (start_scenarios.lua). Mesen 2.1.1 / 137ae7ce only, headless --testRunner. RAM and ROM are only read.
-- KUNIO_START = {scenario=..., scenarios=<path of start_scenarios.lua>, output=<path without extension>, screens=<n>}
-- Writes <output>.start.txt (kunio-capture-start/1 plus poweron_ram=, steps=, scenario=) and <output>.meta.txt.
-- With screens = n > 0 also <output>.screens.txt: "loop <frame>" at the first 07:C478, then at the end of every n-th
-- frame (endFrame, scanline 240) "screen <frame> <$58> <$59> <256x240 RGB hex from Mesen's palette>".
local config = assert(KUNIO_START, "Missing KUNIO_START configuration")
dofile(config.scenarios)
local actions = {}
for i, a in ipairs(assert(START_SCENARIOS[config.scenario], "Unknown scenario " .. config.scenario)) do actions[i] = a end
local bits = {a=0x80, b=0x40, select=0x20, start=0x10, up=8, down=4, left=2, right=1}
local function mask(names)
    local m = 0
    for name in string.gmatch(names or "", "[^,]+") do m = m | assert(bits[name], "button " .. name) end
    return m
end
local function read(a) return emu.read(a, emu.memType.nesInternalRam, false) end
local function dump()
    local hex = {}
    for i = 0, 0x7FF do hex[#hex + 1] = string.format("%02X", read(i)) end
    return table.concat(hex)
end
local pads, pressed, steps, poweron, done = {0, 0}, false, 0, nil, false
-- The driver of start_scenarios.lua (same as tests/Game.Core.Tests/Start/StartRoutes.cs).
local function nextPads()
    if pressed then pressed = false; return 0, 0 end
    while #actions > 0 do
        local a = actions[1]
        if a.till and read(a.till) == a.value then
            table.remove(actions, 1)
        else
            local sub = read(0x59) & 0x7F
            if (a.screen >= 0 and read(0x58) ~= a.screen) or (a.sub >= 0 and sub ~= a.sub) or (a.state >= 0 and read(0x5C9) ~= a.state) then
                return 0, 0
            end
            if not a.till then table.remove(actions, 1) end
            pressed = true
            return mask(a.p1), mask(a.p2)
        end
    end
    return 0, 0
end
local function inject()
    for p = 0, 1 do
        local input = {}
        for name, bit in pairs(bits) do input[name] = pads[p + 1] & bit ~= 0 end
        emu.setInput(input, 0, p)
    end
end
local screens = nil
if (config.screens or 0) > 0 then screens = assert(io.open(config.output .. ".screens.txt", "w")) end
local loopSeen = false
local meta = assert(io.open(config.output .. ".meta.txt", "w"))
meta:write("scenario=" .. config.scenario .. "\n")
local function finish(reason)
    if done then return end
    done = true
    meta:write("steps=" .. steps .. "\nstop_reason=" .. reason .. "\n")
    meta:close()
    if screens then screens:write("end\n"); screens:close(); screens = nil end
    emu.stop(0)
end
local function snapshot(address)
    local s = emu.getState()
    local snap = assert(io.open(config.output .. ".start.txt", "w"))
    snap:write("format=kunio-capture-start/1\n")
    snap:write("frame=" .. tostring(s.frameCount) .. "\npc=" .. address .. "\n")
    for _, pair in ipairs({{"a", "cpu.a"}, {"x", "cpu.x"}, {"y", "cpu.y"}, {"sp", "cpu.sp"}, {"p", "cpu.ps"}}) do
        snap:write(pair[1] .. "=" .. tostring(s[pair[2]]) .. "\n")
    end
    for window = 0, 3 do
        local location = emu.convertAddress(0x8000 + window * 0x2000, emu.memType.nesMemory, emu.cpuType.nes)
        local known = location.memType == emu.memType.nesPrgRom and location.address >= 0
        snap:write("prg_window" .. window .. "=" .. (known and tostring(location.address) or "") .. "\n")
    end
    snap:write("ram=" .. dump() .. "\n")
    snap:write("poweron_ram=" .. poweron .. "\nsteps=" .. steps .. "\nscenario=" .. config.scenario .. "\n")
    snap:close()
end
-- Power-on RAM: read at the first executed instruction (the reset vector), before any CPU write.
local first
first = emu.addMemoryCallback(function()
    poweron = dump()
    emu.removeMemoryCallback(first, emu.callbackType.exec, 0, 0xFFFF, emu.cpuType.nes)
end, emu.callbackType.exec, 0, 0xFFFF, emu.cpuType.nes)
emu.addMemoryCallback(function(address)
    if done then return end
    if screens and not loopSeen then loopSeen = true; screens:write("loop " .. tostring(emu.getState()["ppu.frameCount"]) .. "\n") end
    if read(0x58) == 0 and read(0x59) == 0 then
        snapshot(address)
        finish("first_match_step")
        return
    end
    steps = steps + 1
    if steps > 20000 then finish("step_limit") return end
    pads[1], pads[2] = nextPads()
end, emu.callbackType.exec, 0xC478, 0xC478, emu.cpuType.nes)
emu.addEventCallback(inject, emu.eventType.inputPolled)
emu.addMemoryCallback(inject, emu.callbackType.exec, 0xEE06, 0xEE06, emu.cpuType.nes)
if screens then
    emu.addEventCallback(function()
        if done or not screens then return end
        local frame = emu.getState()["ppu.frameCount"]
        if frame % config.screens ~= 0 then return end
        local buffer = emu.getScreenBuffer()
        local t = {}
        for i = 1, #buffer do t[i] = string.format("%06X", buffer[i] & 0xFFFFFF) end
        screens:write(string.format("screen %d %02X %02X %s\n", frame, read(0x58), read(0x59), table.concat(t)))
    end, emu.eventType.endFrame)
end
