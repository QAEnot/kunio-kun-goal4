-- PPU frame dumps for the software-PPU comparison (E4.2.c). Read-only: nothing is written to the
-- emulated machine. Configured by the wrapper that scripts/Invoke-PpuDump.ps1 generates:
--   KUNIO_PPU = { savestate=..., frames={n1, n2, ...}, output=<path prefix> }
-- For each n (frames after the savestate is loaded, n >= 2) it writes <output>-f<n>.txt:
--   1. the PPU state at the end of frame n-1 (endFrame event, scanline 240): name-table RAM,
--      palette RAM, OAM, PPUCTRL/PPUMASK rebuilt from Mesen's decoded fields, loopy v/t/x/w,
--      MMC3 bank select, CHR R0..R5, $A000;
--   2. every CPU access that can change the PPU or CHR mapping until the end of frame n, with the
--      scanline and dot: writes to $2000-$2007, $4014 (with the 256-byte source page), $8000-$FFFF,
--      and reads of $2002/$2007;
--   3. the screen of frame n (256x240, RGB from Mesen's palette).
-- Format: one record per line, hexadecimal fields, see tests/Game.Presentation.Tests/MesenFrameTests.cs.
local config = KUNIO_PPU
local wanted = {}
local last = 0
for _, n in ipairs(config.frames) do wanted[n] = true; if n > last then last = n end end

local saved = assert(io.open(config.savestate, "rb"))
local savestate = saved:read("*a")
saved:close()
local loaded = false
local frame = 0          -- frames completed since the savestate was loaded
local out = nil

local function hex(memType, size)
    local t = {}
    for i = 0, size - 1 do t[#t + 1] = string.format("%02X", emu.read(i, memType, false)) end
    return table.concat(t)
end

local function bit(value, mask) if value then return mask end return 0 end

local function snapshot()
    local s = emu.getState()
    local control = bit(s["ppu.control.verticalWrite"], 0x04)
        | bit(s["ppu.control.spritePatternAddr"] ~= 0, 0x08)
        | bit(s["ppu.control.backgroundPatternAddr"] ~= 0, 0x10)
        | bit(s["ppu.control.largeSprites"], 0x20)
        | bit(s["ppu.control.nmiOnVerticalBlank"], 0x80)
        | ((s["ppu.tmpVideoRamAddr"] >> 10) & 3)
    local mask = bit(s["ppu.mask.grayscale"], 0x01) | bit(s["ppu.mask.backgroundMask"], 0x02)
        | bit(s["ppu.mask.spriteMask"], 0x04) | bit(s["ppu.mask.backgroundEnabled"], 0x08)
        | bit(s["ppu.mask.spritesEnabled"], 0x10) | bit(s["ppu.mask.intensifyRed"], 0x20)
        | bit(s["ppu.mask.intensifyGreen"], 0x40) | bit(s["ppu.mask.intensifyBlue"], 0x80)
    out:write(string.format("state frame=%d scanline=%d cycle=%d screen=%02X sub=%02X irq_disabled=%d\n",
        s["ppu.frameCount"], s["ppu.scanline"], s["ppu.cycle"],
        emu.read(0x58, emu.memType.nesInternalRam, false), emu.read(0x59, emu.memType.nesInternalRam, false),
        (s["cpu.ps"] & 0x04) ~= 0 and 1 or 0))
    out:write("vram ", hex(emu.memType.nesNametableRam, 0x800), "\n")
    out:write("palette ", hex(emu.memType.nesPaletteRam, 0x20), "\n")
    out:write("oam ", hex(emu.memType.nesSpriteRam, 0x100), "\n")
    out:write(string.format("regs %02X %02X %04X %04X %X %d %02X %02X %02X %02X %02X %02X %02X %X\n",
        control, mask, s["ppu.videoRamAddr"], s["ppu.tmpVideoRamAddr"], s["ppu.xScroll"],
        s["ppu.writeToggle"] and 1 or 0, s["mapper.reg8000"],
        s["mapper.registers0"], s["mapper.registers1"], s["mapper.registers2"],
        s["mapper.registers3"], s["mapper.registers4"], s["mapper.registers5"], s["mapper.regA000"] & 1))
end

local function position()
    local s = emu.getState()
    return s["ppu.scanline"], s["ppu.cycle"]
end

local function onWrite(address, value)
    if out == nil then return end
    local line, dot = position()
    if address == 0x4014 then
        local page = {}
        for i = 0, 255 do page[#page + 1] = string.format("%02X", emu.read((value << 8) + i, emu.memType.nesMemory, false)) end
        out:write(string.format("w %d %d 4014 %02X %s\n", line, dot, value, table.concat(page)))
    else
        out:write(string.format("w %d %d %04X %02X\n", line, dot, address, value))
    end
end

local function onRead(address, value)
    if out == nil then return end
    local a = address & 0x2007
    if a ~= 0x2002 and a ~= 0x2007 then return end
    local line, dot = position()
    out:write(string.format("r %d %d %04X\n", line, dot, a))
end

local function screen()
    local buffer = emu.getScreenBuffer()
    local t = {}
    for i = 1, #buffer do t[i] = string.format("%06X", buffer[i] & 0xFFFFFF) end
    out:write("screen ", table.concat(t), "\n")
end

emu.addMemoryCallback(onWrite, emu.callbackType.write, 0x2000, 0x3FFF, emu.cpuType.nes)
emu.addMemoryCallback(onWrite, emu.callbackType.write, 0x4014, 0x4014, emu.cpuType.nes)
emu.addMemoryCallback(onWrite, emu.callbackType.write, 0x8000, 0xFFFF, emu.cpuType.nes)
emu.addMemoryCallback(onRead, emu.callbackType.read, 0x2000, 0x3FFF, emu.cpuType.nes)

emu.addEventCallback(function()
    if not loaded then return end
    frame = frame + 1
    if out ~= nil then
        screen()
        out:write("end\n")
        out:close()
        out = nil
    end
    if frame >= last then emu.stop(0); return end
    if wanted[frame + 1] then
        out = io.open(string.format("%s-f%d.txt", config.output, frame + 1), "w")
        snapshot()
    end
end, emu.eventType.endFrame)

local ref
ref = emu.addMemoryCallback(function()
    emu.removeMemoryCallback(ref, emu.callbackType.exec, 0, 0xFFFF, emu.cpuType.nes)
    assert(emu.loadSavestate(savestate), "Cannot load savestate")
    loaded = true
end, emu.callbackType.exec, 0, 0xFFFF, emu.cpuType.nes)
