-- Read-only origin tracking from power-on; private outputs only.
-- Run before the E3.1.a probe, with its KUNIO_START_PROBE configuration.
local c = assert(KUNIO_START_PROBE)
local last, draws, steps, initial = {}, 0, 0, nil
local function read(a) return emu.read(a, emu.memType.nesInternalRam, false) end
local function mapped(pc, bank)
    local a = emu.convertAddress(pc, emu.memType.nesMemory, emu.cpuType.nes)
    return a.memType == emu.memType.nesPrgRom and
        a.address == bank * 0x4000 + pc - (bank == 7 and 0xC000 or 0x8000)
end
emu.addMemoryCallback(function(address, value)
    local s = emu.getState()
    local pc = s["cpu.pc"]
    local prg = emu.convertAddress(pc, emu.memType.nesMemory, emu.cpuType.nes)
    last[address & 0x7FF] = {value, s.frameCount, pc, prg.address}
end, emu.callbackType.write, 0, 0x1FFF, emu.cpuType.nes)
emu.addMemoryCallback(function()
    if mapped(0xEE35, 7) then draws = draws + 1 end
end, emu.callbackType.exec, 0xEE35, 0xEE35, emu.cpuType.nes)
emu.addMemoryCallback(function()
    if initial then return end
    initial = {}
    for a = 0, 0x7FF do initial[#initial + 1] = string.format("%02X", read(a)) end
end, emu.callbackType.exec, 0xFD8F, 0xFD8F, emu.cpuType.nes)
emu.addMemoryCallback(function()
    if read(0x58) == 0 and read(0x59) == 0 and read(0x58B) < 128 then
        local f = assert(io.open(c.folder .. c.stem .. ".origins.csv", "w"))
        f:write("address,value,frame,writer_pc,writer_prg\n")
        for a = 0, 0x7FF do
            local w = last[a] or {read(a), -1, -1, -1}
            f:write(a .. "," .. read(a) .. "," .. w[2] .. "," .. w[3] .. "," .. w[4] .. "\n")
        end
        f:close()
        f = assert(io.open(c.folder .. c.stem .. ".inheritance.txt", "w"))
        f:write("rng_calls=" .. draws .. "\ncompleted_menu_steps=" .. steps ..
            "\nframe=" .. emu.getState().frameCount .. "\nreset_ram=" .. table.concat(initial or {}) .. "\n")
        f:close()
    else
        steps = steps + 1
    end
end, emu.callbackType.exec, 0xC478, 0xC478, emu.cpuType.nes)
