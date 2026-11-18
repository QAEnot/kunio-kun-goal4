-- Mesen 2.1.1 / 137ae7ce. Power-on menu navigation, no emulated memory writes.
-- Save immediately before 05:BB47 initial match setup. The B6 experiment loads
-- this private state and changes options BEFORE the ROM derives match state.
local config = assert(KUNIO_B6_PREPARE, "Missing KUNIO_B6_PREPARE")
local log = assert(io.open(config.log, "w"))
local function read(a) return emu.read(a, emu.memType.nesInternalRam, false) end
local function inject()
    local pressed = emu.getState().frameCount % 120 < 8
    emu.setInput({a=pressed, start=pressed}, 0, 0)
    emu.setInput({}, 0, 1)
end
emu.addEventCallback(inject, emu.eventType.inputPolled)
emu.addMemoryCallback(inject, emu.callbackType.exec, 0xEE06, 0xEE06, emu.cpuType.nes)
emu.addMemoryCallback(function()
    local location = emu.convertAddress(0xBB47, emu.memType.nesMemory, emu.cpuType.nes)
    if location.memType ~= emu.memType.nesPrgRom or location.address ~= 0x17B47 then return end
    if read(0x58B) >= 0x80 then return end
    local saved = assert(io.open(config.savestate, "wb"))
    saved:write(emu.createSavestate()); saved:close()
    log:write("format=kunio-b6-prepare/1\nframe=" .. emu.getState().frameCount ..
        "\npc=05:BB47\ninput_method=power_on_A_Start_8_of_120_frames\n")
    log:close(); emu.stop(0)
end, emu.callbackType.exec, 0xBB47, 0xBB47, emu.cpuType.nes)
emu.addEventCallback(function()
    if emu.getState().frameCount >= 2500 then
        log:write("failed=initial_match_setup_not_reached\n"); log:close(); emu.stop(1)
    end
end, emu.eventType.endFrame)
