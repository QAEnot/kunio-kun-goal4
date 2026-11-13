-- Headless event scout for Mesen 2.1.1 / 137ae7ce only. No ROM/RAM writes.
-- Loads a match savestate and plays it with neutral or seeded pseudo-random input, logging every change of screen $58, sub-screen $59 and
-- script flags $5C at the logic-step boundary 07:C478, and saving a savestate
-- every `every` frames so that each event can be recorded from shortly before it.
-- KUNIO_B5 = {savestate=..., outputFolder=..., frames=..., every=..., logEvery=..., seed=..., hold=...}
local config = assert(KUNIO_B5, "Missing KUNIO_B5 configuration")
local saved = assert(io.open(config.savestate, "rb"))
local state = saved:read("*a")
saved:close()
local folder = config.outputFolder
local log = assert(io.open(folder .. "events.csv", "w"))
log:write("frame,step,screen58,sub59,script5C,clock_min,clock_sec_hi,clock_sec_lo,score0,score1,ball_owner\n")
local names = {"a", "b", "select", "start", "up", "down", "left", "right"}
local function read(a) return emu.read(a, emu.memType.nesInternalRam, false) end
-- Input: neutral, or (config.seed set) a deterministic LCG choice per pad that is
-- kept for config.hold logic steps; Start and Select are never pressed.
local seed = config.seed
local masks = {0, 0}
local function choose()
    for p = 1, 2 do
        seed = (seed * 1103515245 + 12345) % 2147483648
        local r = seed // 65536
        local dirs = {0, 1, 2, 4, 8, 5, 6, 9, 10}
        local m = dirs[(r % 9) + 1]
        local b = (r // 9) % 8
        if b == 0 then m = m | 0x80 elseif b == 1 then m = m | 0x40 elseif b == 2 then m = m | 0xC0 end
        masks[p] = m
    end
end
local bits = {a=0x80, b=0x40, select=0x20, start=0x10, up=8, down=4, left=2, right=1}
local function neutral()
    for p = 0, 1 do
        local input = {}
        for name, bit in pairs(bits) do input[name] = masks[p + 1] & bit ~= 0 end
        emu.setInput(input, 0, p) -- pinned-build workaround, see a5_scenarios.lua
    end
end
local loaded, firstFrame, step, last = false, nil, 0, nil
local nextSave = nil
emu.addEventCallback(neutral, emu.eventType.inputPolled)
emu.addMemoryCallback(neutral, emu.callbackType.exec, 0xEE06, 0xEE06, emu.cpuType.nes)
local ref
ref = emu.addMemoryCallback(function()
    if not loaded then
        loaded = true
        assert(emu.loadSavestate(state), "Cannot load savestate")
        return
    end
    emu.removeMemoryCallback(ref, emu.callbackType.exec, 0, 0xFFFF, emu.cpuType.nes)
    firstFrame = emu.getState().frameCount
    nextSave = firstFrame
end, emu.callbackType.exec, 0, 0xFFFF, emu.cpuType.nes)
emu.addMemoryCallback(function()
    if firstFrame == nil then return end
    step = step + 1
    if seed and step % (config.hold or 6) == 1 then choose() end
    local frame = emu.getState().frameCount
    local key = read(0x58) .. "," .. read(0x59) .. "," .. read(0x5C)
    if key ~= last or step % (config.logEvery or 200) == 0 then
        log:write(frame .. "," .. step .. "," .. key .. "," .. read(0x5C1) .. "," .. read(0x5C0) .. "," ..
            read(0x5BF) .. "," .. read(0x52E) .. "," .. read(0x52F) .. "," .. read(0x4D6) .. "\n")
        log:flush()
        last = key
    end
    if frame >= nextSave then
        local out = assert(io.open(folder .. "scout-" .. frame .. ".mss", "wb"))
        out:write(emu.createSavestate()); out:close()
        local side = assert(io.open(folder .. "scout-" .. frame .. ".txt", "w"))
        side:write("frame=" .. frame .. "\nstep=" .. step .. "\nseed=" .. tostring(seed) ..
            "\nmask0=" .. masks[1] .. "\nmask1=" .. masks[2] .. "\n")
        side:close()
        nextSave = frame + (config.every or 600)
    end
end, emu.callbackType.exec, 0xC478, 0xC478, emu.cpuType.nes)
emu.addEventCallback(function()
    if firstFrame and emu.getState().frameCount - firstFrame >= config.frames then
        log:write("end," .. step .. ",,,,,,,,,\n")
        log:close()
        emu.stop(0)
    end
end, emu.eventType.endFrame)
