-- Prepare an unmodified two-human cooperative match using private movie inputs.
-- Only the menu prefix of the supplied FM2 is used; this is not FM2 emulation.
-- Set KUNIO_A5_PREPARE={movie=..., savestate=..., log=..., screenshot=...}.
-- Mesen 2.1.1 / 137ae7ce only (setInput workaround, see a5_scenarios.lua).
local config = assert(KUNIO_A5_PREPARE, "Missing prepare configuration")
assert(not (config.waitForIdle and config.waitForKickoff), "Idle and kickoff preparation are mutually exclusive")
local movie = {}
for line in io.lines(config.movie) do
    if line:sub(1,1) == "|" then
        local command, p1, p2 = line:match("^|(%d+)|([^|]*)|([^|]*)|")
        assert(command == "0", "Reset/power commands in menu prefix are unsupported")
        movie[#movie+1] = {p1,p2}
        if #movie >= 4000 then break end
    end
end
local log = assert(io.open(config.log, "w"))
local names = {"right","left","down","up","start","select","b","a"}
local function read(a) return emu.read(a, emu.memType.nesInternalRam, false) end
local function inject()
    local frame = emu.getState().frameCount
    local row = movie[frame+1] or {"........","........"}
    if config.waitForIdle and frame >= 3482 then row = {"........","........"} end
    -- Choose 2P in the cooperative player-count menu before the next A press.
    if frame >= 660 and frame < 666 then row = {"R.......","........"} end
    for port=0,1 do
        local input = {}
        for i,name in ipairs(names) do input[name] = row[port+1]:sub(i,i) ~= "." end
        emu.setInput(input, 0, port)
    end
end
emu.addEventCallback(inject, emu.eventType.inputPolled)
emu.addMemoryCallback(inject, emu.callbackType.exec, 0xEE06, 0xEE06, emu.cpuType.nes)
local target = config.waitForKickoff and 0xB850 or 0xB4C9
emu.addMemoryCallback(function()
    local location = emu.convertAddress(target, emu.memType.nesMemory, emu.cpuType.nes)
    if location.address ~= 0x8000 + target or read(0x58) ~= 0 then return end
    if config.waitForKickoff then
        if read(0x5C) & 1 == 0 or read(0x4D6) ~= 0 then return end
    elseif read(0x5C) & 1 ~= 0 then return end
    if read(0x5D) ~= 2 or read(0x568) ~= 0 or read(0x569) ~= 10 then return end
    if config.waitForIdle then
        if emu.getState().frameCount < 3520 or read(0x459) ~= 0x81 or read(4) ~= 0 then return end
        if read(0x3E8) | read(0x3F6) | read(0x404) | read(0x412) ~= 0 then return end
    end
    local saved = assert(io.open(config.savestate, "wb"))
    saved:write(emu.createSavestate()); saved:close()
    if config.screenshot then
        local png = assert(io.open(config.screenshot, "wb"))
        png:write(emu.takeScreenshot()); png:close()
    end
    log:write("frame=" .. emu.getState().frameCount .. "\nmode=" .. read(0x57) ..
        "\nplayers=" .. read(0x5D) .. "\npad0=" .. read(0x568) .. "\npad1=" .. read(0x569) ..
        "\nmenu_override=Right at frames 660..665 (choose cooperative 2P)\n")
    log:close(); emu.stop(0)
end, emu.callbackType.exec, target, target, emu.cpuType.nes)
emu.addEventCallback(function()
    if emu.getState().frameCount >= 4000 then
        log:write("failed=no verified cooperative match within menu prefix\n")
        log:close(); emu.stop(1)
    end
end, emu.eventType.endFrame)
