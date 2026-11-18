-- Option-intervention experiment, NOT an unmodified menu-selection recording.
-- ROM is read-only. Only documented RAM options are changed, before match init.
-- Pinned Mesen 2.1.1 / 137ae7ce (three-argument setInput workaround).
local config = assert(KUNIO_B6, "Missing KUNIO_B6")
local saved = assert(io.open(config.savestate, "rb"))
local state = saved:read("*a"); saved:close()
local side = assert(io.open(config.outputFolder .. config.stem .. ".configuration.txt", "w"))
local function read(a) return emu.read(a, emu.memType.nesInternalRam, false) end
local function write(a, v) emu.write(a, v, emu.memType.nesInternalRam) end
local function mapped(pc, offset)
    local a = emu.convertAddress(pc, emu.memType.nesMemory, emu.cpuType.nes)
    return a.memType == emu.memType.nesPrgRom and a.address == offset
end
local phase, initialized, weatherSet, recording = 0, false, false, false
local step, seed, masks = 0, config.seed or 12345, {0, 0, 0, 0}
local bits = {a=0x80, b=0x40, select=0x20, start=0x10, up=8, down=4, left=2, right=1}
local function inject()
    local menu = not recording and read(0x58) ~= 0
    local pressed = emu.getState().frameCount % 120 < 8
    for p = 0, 3 do
        local input = {}
        local mask = menu and (p == 0 and pressed and 0x90 or 0) or masks[p + 1]
        for name, bit in pairs(bits) do input[name] = mask & bit ~= 0 end
        emu.setInput(input, 0, p)
    end
end
local function choose()
    local dirs = {0, 1, 2, 4, 8, 5, 6, 9, 10}
    for p = 1, config.players do
        seed = (seed * 1103515245 + 12345) % 2147483648
        local r = seed // 65536
        local m, b = dirs[(r % 9) + 1], (r // 9) % 8
        if b == 0 then m = m | 0x80 elseif b == 1 then m = m | 0x40 elseif b == 2 then m = m | 0xC0 end
        masks[p] = m
    end
end
emu.addEventCallback(inject, emu.eventType.inputPolled)
emu.addMemoryCallback(inject, emu.callbackType.exec, 0xEE06, 0xEE06, emu.cpuType.nes)
local loader
loader = emu.addMemoryCallback(function(pc)
    if phase == 0 then
        phase = 1; assert(emu.loadSavestate(state), "Cannot load B6 pre-init state"); return
    end
    if phase ~= 1 then return end
    assert(pc == 0xBB47 and mapped(pc, 0x17B47), "Expected pre-init state at 05:BB47")
    phase = 2
    emu.removeMemoryCallback(loader, emu.callbackType.exec, 0, 0xFFFF, emu.cpuType.nes)
    write(0x57, config.mode); write(0x5D, config.players)
    write(0x5CC, 0) -- first series participant, normally selected by the menus
    write(0x52C, config.team0); write(0x52D, config.team1)
    -- Menu defaults 05:86B3; discard roster alterations specific to the base 1P mode.
    for i = 0, 11 do write(0x532 + i, i // 2) end
    write(0x530, 0); write(0x531, 0)
    side:write("format=kunio-b6-config/1\nscenario=" .. config.scenario ..
        "\ninput_method=pre_init_savestate_option_intervention\noption_hook=05:BB47\n" ..
        "requested_mode=" .. config.mode .. "\nrequested_players=" .. config.players ..
        "\nrequested_team0=" .. config.team0 .. "\nrequested_team1=" .. config.team1 ..
        "\nrequested_weather=" .. config.weather .. "\nrequested_wind=" .. config.wind ..
        "\nrequested_ground=" .. config.ground .. "\nseed=" .. seed .. "\n")
    initialized = true
end, emu.callbackType.exec, 0, 0xFFFF, emu.cpuType.nes)
emu.addMemoryCallback(function()
    if not initialized or weatherSet or not mapped(0xBB66, 0x17B66) then return end
    -- After random option selection 05:B9C4, before rain count 05:BB66 and
    -- derived field/control state 05:BB84, then team stats far $1F at 05:97D7.
    write(0x494, config.weather); write(0x495, config.wind); write(0x5FB, config.ground)
    weatherSet = true
    side:write("weather_hook=05:BB66\nweather_frame=" .. emu.getState().frameCount .. "\n"); side:flush()
end, emu.callbackType.exec, 0xBB66, 0xBB66, emu.cpuType.nes)
emu.addMemoryCallback(function()
    if not initialized or recording or not mapped(0xBB84, 0x17B84) then return end
    -- The baseline's team-selection menus run AFTER BB47 and can replace IDs.
    -- Reapply the requested pair before each pre-game derived-field/stats pass.
    write(0x57, config.mode); write(0x5D, config.players)
    write(0x52C, config.team0); write(0x52D, config.team1)
    for i = 0, 11 do write(0x532 + i, i // 2) end
    write(0x530, 0); write(0x531, 0)
    side:write("team_hook=05:BB84 frame=" .. emu.getState().frameCount .. "\n"); side:flush()
end, emu.callbackType.exec, 0xBB84, 0xBB84, emu.cpuType.nes)
emu.addMemoryCallback(function()
    if phase ~= 2 or not weatherSet then return end
    if read(0x58) == 0 then
        step = step + 1
        if step % 6 == 1 then choose() end
        if not recording and read(0x59) == 2 and read(0x58B) < 0x80 then
            recording = true
            side:write("capture_start_frame=" .. emu.getState().frameCount .. "\n")
            for _, a in ipairs({0x57,0x5D,0x52C,0x52D,0x494,0x495,0x5FB,0x5E5,0x5F2,0x5F3,0x5F4,0x603}) do
                side:write(string.format("observed_%04X=%d\n", a, read(a)))
            end
            side:close()
            KUNIO_CAPTURE = {outputFolder=config.outputFolder, stem=config.stem, scenario=config.scenario,
                maxInstructions=config.frames * 20000, maxFrames=config.frames,
                executionMode="headless_testRunner", headless=true}
            dofile(config.recorder)
        end
    end
end, emu.callbackType.exec, 0xC478, 0xC478, emu.cpuType.nes)
emu.addEventCallback(function()
    if not recording and emu.getState().frameCount >= 5000 then
        side:write("failed=active_match_not_reached\n"); side:close(); emu.stop(1)
    end
end, emu.eventType.endFrame)
