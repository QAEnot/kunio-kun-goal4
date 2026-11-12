-- Headless A5 driver for Mesen 2.1.1 / 137ae7ce only.
-- KUNIO_A5 is supplied by scripts/Invoke-A5Capture.ps1. No ROM/RAM writes.
local config = assert(KUNIO_A5, "Missing KUNIO_A5 configuration")
local saved = assert(io.open(config.savestate, "rb"))
local state = saved:read("*a")
saved:close()
local role, gesture = config.scenario:match("^(%a+)%-(.+)$")
assert(role == "field" or role == "keeper", "Unknown role")
local port = role == "field" and 0 or 1
local masks = {idle=0, right=1, left=2, down=4, up=8,
    ["up-right"]=9, ["up-left"]=10, ["down-right"]=5, ["down-left"]=6,
    a=0x80, b=0x40, ab=0xC0, ["right-twice"]=1, ["right-release"]=1, ["up-right-release"]=9}
assert(masks[gesture] ~= nil, "Unknown gesture")
local names = {a=0x80, b=0x40, select=0x20, start=0x10, up=8, down=4, left=2, right=1}
local phase, firstFrame, logicalStep = 0, nil, 0
local function read(a) return emu.read(a, emu.memType.nesInternalRam, false) end
local function inject()
    if phase ~= 2 then return end
    local relative = logicalStep
    local mask = relative >= 2 and masks[gesture] or 0 -- release inherited buttons first
    if gesture == "a" or gesture == "b" or gesture == "ab" then
        if relative >= 4 then mask = 0 end -- two-logical-step button press
    elseif gesture == "right-twice" then
        mask = (relative == 2 or relative == 5) and 1 or 0
    elseif gesture == "right-release" or gesture == "up-right-release" then
        if relative >= 10 then mask = 0 end
    end
    for p=0,1 do
        local input = {}
        for name, bit in pairs(names) do input[name] = p == port and mask & bit ~= 0 end
        -- Pinned-build workaround: LuaApi::SetInput calls lua_settop(lua, 4),
        -- then reads argument 3 as port and a padded nil as subport. Argument
        -- 2 is ignored. Both values are 0 for P1; P2 needs (input, 0, 1).
        -- Do not reuse this call signature with a different Mesen build.
        emu.setInput(input, 0, p)
    end
end
-- Register before the recorder so before_EE06 logs the applied input.
emu.addEventCallback(inject, emu.eventType.inputPolled)
emu.addMemoryCallback(function()
    if phase == 2 then logicalStep = logicalStep + 1 end
end, emu.callbackType.exec, 0xEDCD, 0xEDCD, emu.cpuType.nes)
emu.addMemoryCallback(inject, emu.callbackType.exec, 0xEE06, 0xEE06, emu.cpuType.nes)
local ref
ref = emu.addMemoryCallback(function()
    if phase == 0 then
        phase = 1
        assert(emu.loadSavestate(state), "Cannot load A5 savestate")
        return
    end
    if phase ~= 1 then return end
    phase = 2
    emu.removeMemoryCallback(ref, emu.callbackType.exec, 0, 0xFFFF, emu.cpuType.nes)
    assert(read(0x58) == 0 and (config.allowKickoff or read(0x5C) & 1 == 0), "State is not an active match")
    assert(read(0x5D) == 2 and read(0x568) == 0 and read(0x569) == 10,
        "A5 requires a two-human cooperative match: P1=field 0, P2=keeper 10")
    firstFrame = emu.getState().frameCount
    KUNIO_CAPTURE = {
        outputFolder=config.outputFolder, stem=config.stem, scenario=config.scenario,
        maxInstructions=math.max(600000, (config.frames or 32) * 16000), maxFrames=config.frames or 32,
        executionMode="headless_testRunner", headless=true,
        onComplete=function(output, reason)
            assert(reason == "frame_window_limit", "A5 capture hit its instruction safety limit")
            local summary = assert(io.open(output .. ".scenario.txt", "w"))
            summary:write("scenario=" .. config.scenario .. "\ninput_port=" .. port ..
                "\ninitial_frame=" .. firstFrame .. "\nfinal_frame=" .. emu.getState().frameCount ..
                "\nfinal_field_action=" .. read(0x479) .. "\nfinal_keeper_action=" .. read(0x483) ..
                "\nlogical_steps=" .. logicalStep ..
                "\nminimum_frames_per_step=" .. read(0x5E6) .. "\n")
            summary:close()
        end,
    }
    dofile(config.recorder)
end, emu.callbackType.exec, 0, 0xFFFF, emu.cpuType.nes)
