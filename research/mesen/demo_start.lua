-- E4.12: Start during the attract demo. From power-on, the client's autoplay pads (seed 12345, a new pair every
-- sixth step) and Start on pad 1 in the demo's play (00/02) when step % 13 == 0, as tests/Game.Core.Tests/Start/
-- DemoStartTests.cs. Mesen 2.1.1 / 137ae7ce, headless --testRunner; RAM and ROM only read.
-- KUNIO_DEMO = {output=<path without extension>, first=<first step to log>, last=<last step>}
-- Writes <output>.demo.txt:
--   "poweron <hex RAM>" (first instruction), "screen <step> <$58> <$59>" on every change,
--   "ram <step> <hex RAM>" at 07:C478 of the steps first..last+1,
--   "read <step> <pc> <addr> <value> last_write <addr> <value>" for every CPU read of $2000-$3FFF in first..last,
--   "end <reason>".
local config = assert(KUNIO_DEMO, "Missing KUNIO_DEMO configuration")
local out = assert(io.open(config.output .. ".demo.txt", "w"))
local function read(a) return emu.read(a, emu.memType.nesInternalRam, false) end
local function dump()
    local hex = {}
    for i = 0, 0x7FF do hex[#hex + 1] = string.format("%02X", read(i)) end
    return table.concat(hex)
end
local bits = {a=0x80, b=0x40, select=0x20, start=0x10, up=8, down=4, left=2, right=1}
local dirs = {0x00, 0x08, 0x04, 0x02, 0x01, 0x0A, 0x09, 0x06, 0x05}
local buttons = {0x00, 0x80, 0x40, 0xC0}
local seed, autoStep, step = 12345, 0, 0
local pads = {0, 0}
local last58, last59 = -1, -1
local lastWriteAddr, lastWriteValue = -1, -1
local done = false
local function lcg()
    seed = (seed * 1103515245 + 12345) & 0xFFFFFFFF
    return (seed >> 16) & 0xFFFF
end
local function nextPads()
    local a, b = 0, 0
    if autoStep % 6 == 0 then
        local x = lcg(); a = dirs[x % 9 + 1] | buttons[(x // 9) % 4 + 1]
        x = lcg(); b = dirs[x % 9 + 1] | buttons[(x // 9) % 4 + 1]
    end
    autoStep = autoStep + 1
    if read(0x58) == 0 and read(0x59) == 2 and step % 13 == 0 then a = 0x10 end
    return a, b
end
local function inject()
    for p = 0, 1 do
        local input = {}
        for name, bit in pairs(bits) do input[name] = pads[p + 1] & bit ~= 0 end
        emu.setInput(input, 0, p)
    end
end
local function finish(reason)
    if done then return end
    done = true
    out:write("end " .. reason .. "\n")
    out:close()
    emu.stop(0)
end
local first
first = emu.addMemoryCallback(function()
    out:write("poweron " .. dump() .. "\n")
    emu.removeMemoryCallback(first, emu.callbackType.exec, 0, 0xFFFF, emu.cpuType.nes)
end, emu.callbackType.exec, 0, 0xFFFF, emu.cpuType.nes)
emu.addMemoryCallback(function()
    if done then return end
    if read(0x58) ~= last58 or read(0x59) ~= last59 then
        last58, last59 = read(0x58), read(0x59)
        out:write(string.format("screen %d %02X %02X\n", step, last58, last59))
    end
    if step >= config.first and step <= config.last + 1 then out:write("ram " .. step .. " " .. dump() .. "\n") end
    if step > config.last then finish("last_step") return end
    pads[1], pads[2] = nextPads()
    step = step + 1
end, emu.callbackType.exec, 0xC478, 0xC478, emu.cpuType.nes)
emu.addMemoryCallback(function(address, value)
    lastWriteAddr, lastWriteValue = address, value
end, emu.callbackType.write, 0x2000, 0x3FFF, emu.cpuType.nes)
emu.addMemoryCallback(function(address, value)
    if done or step - 1 < config.first or step - 1 > config.last then return end
    local pc = emu.getState()["cpu.pc"]
    out:write(string.format("read %d %04X %04X %02X last_write %04X %02X\n", step - 1, pc, address, value, lastWriteAddr, lastWriteValue))
end, emu.callbackType.read, 0x2000, 0x3FFF, emu.cpuType.nes)
emu.addEventCallback(inject, emu.eventType.inputPolled)
emu.addMemoryCallback(inject, emu.callbackType.exec, 0xEE06, 0xEE06, emu.cpuType.nes)
