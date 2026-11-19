-- Focused, read-only $0300 write history. Run before the shared startup probe.
local c = assert(KUNIO_START_PROBE)
local f = assert(io.open(c.folder .. c.stem .. ".counter.csv", "w"))
f:write("frame,value,writer_pc,writer_prg\n")
emu.addMemoryCallback(function(address, value)
    local s = emu.getState()
    local a = emu.convertAddress(s["cpu.pc"], emu.memType.nesMemory, emu.cpuType.nes)
    f:write(s.frameCount .. "," .. value .. "," .. s["cpu.pc"] .. "," .. a.address .. "\n")
end, emu.callbackType.write, 0x300, 0x300, emu.cpuType.nes)
emu.addMemoryCallback(function()
    local function read(a) return emu.read(a, emu.memType.nesInternalRam, false) end
    if read(0x58) == 0 and read(0x59) == 0 and read(0x58B) < 128 then
        f:flush(); f:close()
    end
end, emu.callbackType.exec, 0xC478, 0xC478, emu.cpuType.nes)
