-- Headless event-window recorder for Mesen 2.1.1 / 137ae7ce only. No ROM/RAM writes.
-- Resumes a b5_scout.lua savestate with the scout's input generator state (step,
-- seed, current masks from the sidecar) so that play continues exactly as in the
-- scout run, and starts research/mesen/capture.lua immediately or at the first
-- 07:C478 at or after frame startAt.
-- KUNIO_B5C = {savestate=..., step=..., seed=..., mask0=..., mask1=..., hold=...,
--              frames=..., startAt=..., stem=..., scenario=..., outputFolder=..., recorder=...,
--              menuTarget=...}  -- optional: in the half-time menu ($58 = 2, $59 = $84, $05C9 = 1) move the
--              cursor $05CA with real pad presses (right = other column, down = next row) to menuTarget and press A once;
--              afterwards the seeded generator continues. RAM is only read, never written.
local config = assert(KUNIO_B5C, "Missing KUNIO_B5C configuration")
local saved = assert(io.open(config.savestate, "rb"))
local state = saved:read("*a")
saved:close()
local seed, step, masks = config.seed, config.step, {config.mask0, config.mask1}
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
local function inject()
    for p = 0, 1 do
        local input = {}
        for name, bit in pairs(bits) do input[name] = masks[p + 1] & bit ~= 0 end
        emu.setInput(input, 0, p) -- pinned-build workaround, see a5_scenarios.lua
    end
end
local function read(a) return emu.read(a, emu.memType.nesInternalRam, false) end
local menuDone = false
local function driveMenu()
    if menuDone or not config.menuTarget then return false end
    if read(0x58) ~= 2 or read(0x59) ~= 0x84 or read(0x5C9) ~= 1 then return false end
    local p = read(0x5CC) + 1
    masks[1], masks[2] = 0, 0
    if step % 2 == 0 then return true end            -- release between presses (new-press edges)
    if read(0x5CA) == config.menuTarget then
        masks[p] = 0x80
        menuDone = true
        emu.log(string.format("menu: A on cursor %d at frame %d", config.menuTarget, emu.getState().frameCount))
    else
        -- the half-time menu is two columns of three (05:90D2): right switches column, down cycles the rows
        local cur = read(0x5CA)
        masks[p] = ((cur >= 3) ~= (config.menuTarget >= 3)) and 0x01 or 0x04
    end
    return true
end
local phase, recording = 0, false
local function startRecorder()
    recording = true
    KUNIO_CAPTURE = {
        outputFolder=config.outputFolder, stem=config.stem, scenario=config.scenario,
        maxInstructions=config.frames * 20000, maxFrames=config.frames,
        executionMode="headless_testRunner", headless=true,
    }
    dofile(config.recorder)
end
-- The savestate was taken inside the scout's 07:C478 callback, after that step's
-- counter update; the first C478 after loading is the next step.
emu.addMemoryCallback(function()
    if phase ~= 2 then return end
    step = step + 1
    if not driveMenu() and seed and step % (config.hold or 6) == 1 then choose() end
    -- Started inside this callback, the recorder's first complete step is the next one.
    if not recording and emu.getState().frameCount >= (config.startAt or 0) then startRecorder() end
end, emu.callbackType.exec, 0xC478, 0xC478, emu.cpuType.nes)
emu.addEventCallback(inject, emu.eventType.inputPolled)
emu.addMemoryCallback(inject, emu.callbackType.exec, 0xEE06, 0xEE06, emu.cpuType.nes)
local ref
ref = emu.addMemoryCallback(function()
    if phase == 0 then
        phase = 1
        assert(emu.loadSavestate(state), "Cannot load savestate")
        return
    end
    if phase ~= 1 then return end
    phase = 2
    emu.removeMemoryCallback(ref, emu.callbackType.exec, 0, 0xFFFF, emu.cpuType.nes)
    if (config.startAt or 0) == 0 then startRecorder() end
end, emu.callbackType.exec, 0, 0xFFFF, emu.cpuType.nes)
