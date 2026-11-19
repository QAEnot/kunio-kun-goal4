-- Mesen's RGB for each of the 64 NES colour indices (E4.4.e). Before frame k (k = 3..66 after the savestate is
-- loaded) every palette RAM byte is set to index k - 3, so every pixel, backdrop included, shows that colour; at the
-- end of the frame the most frequent screen colour and its pixel count are recorded.
-- Configuration (set by scripts/Export-MesenPalette.ps1): KUNIO_PAL = { savestate=<.mss>, output=<text file> }.
-- Output: 64 lines "<index hex> <RRGGBB> <pixels>".
local config = KUNIO_PAL
local loaded, frame = false, 0
local results = {}
local function fill(c) for i = 0, 31 do emu.write(i, c, emu.memType.nesPaletteRam) end end
emu.addEventCallback(function()
    if not loaded then return end
    local c = frame - 3
    if c >= 0 and c < 64 then fill(c) end
end, emu.eventType.startFrame)
emu.addEventCallback(function()
    if not loaded then return end
    local c = frame - 3
    if c >= 0 and c < 64 then
        local counts, best, bestN = {}, 0, -1
        for _, v in ipairs(emu.getScreenBuffer()) do
            local rgb = v & 0xFFFFFF
            counts[rgb] = (counts[rgb] or 0) + 1
            if counts[rgb] > bestN then best, bestN = rgb, counts[rgb] end
        end
        results[#results + 1] = string.format("%02X %06X %d", c, best, bestN)
    end
    frame = frame + 1
    if frame >= 3 + 64 then
        local out = io.open(config.output, "w")
        out:write(table.concat(results, string.char(10)), string.char(10))
        out:close()
        emu.stop(0)
    end
end, emu.eventType.endFrame)
local ref
ref = emu.addMemoryCallback(function()
    emu.removeMemoryCallback(ref, emu.callbackType.exec, 0, 0xFFFF, emu.cpuType.nes)
    emu.loadSavestate(config.savestate)    -- any running state will do: the palette RAM is overwritten
    loaded = true
end, emu.callbackType.exec, 0, 0xFFFF, emu.cpuType.nes)
