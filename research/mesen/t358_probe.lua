-- E12.a probe of the T358 hack: sizes, mapper register writes ($4020-$5FFF, $8000-$FFFF), PC per frame, screenshots.
-- Mesen 2.1.1 headless --testRunner; set KUNIO_T358 = <output path> in a wrapper. The ROM file is never written.
local out = assert(io.open(assert(KUNIO_T358, "Missing KUNIO_T358 output path"), "w"))
local w, order, frame = {}, {}, 0
local info = emu.getRomInfo()
for k, v in pairs(info) do out:write("rominfo ", tostring(k), "=", tostring(v), "\n") end
for _, n in ipairs({"nesPrgRom","nesChrRom","nesChrRam","nesWorkRam","nesSaveRam","nesNametableRam"}) do
  local t = emu.memType[n]; if t then out:write("size ", n, "=", tostring(emu.getMemorySize(t)), "\n") end
end
-- boot: LDA #$10 / STA $4567 at $AE20 reads as LDA #$80 / STA $A001 (enable $6000 RAM); nothing is written to the ROM
local patch = {[0xAE21]=0x80,[0xAE23]=0x01,[0xAE24]=0xA0}
local hits = 0
for a, v in pairs(patch) do emu.write(0x2000 + (a & 0x1FFF), v, emu.memType.nesPrgRom) end  -- emulator's copy only, the file is untouched
local pcs = {}
local function onw(addr, value)
  local key = addr >= 0x8000 and (addr & 0xE001) or addr
  local e = w[key]
  if not e then e = {n=0, first=frame, vals={}, nv=0}; w[key] = e; order[#order+1] = key end
  e.n = e.n + 1
  if not e.vals[value] then e.vals[value] = true; e.nv = e.nv + 1 end
end
emu.addMemoryCallback(onw, emu.callbackType.write, 0x4020, 0x5FFF)
emu.addMemoryCallback(onw, emu.callbackType.write, 0x8000, 0xFFFF)
emu.addEventCallback(function()
  frame = frame + 1; if frame == 2 then emu.reset() end
  if frame == 240 or frame == 900 then
    local png = emu.takeScreenshot(); local f = io.open(assert(KUNIO_T358, "Missing KUNIO_T358 output path") .. "." .. frame .. ".png", "wb"); f:write(png); f:close()
  end
  local pc = emu.getState()['cpu.pc']; if frame <= 30 or frame % 100 == 0 then pcs[#pcs+1] = string.format('%d:%04X', frame, pc) end
  if frame == 900 then
    out:write('hits ', tostring(hits), ' pcs ', table.concat(pcs, ' '), string.char(10))
    for _, k in ipairs(order) do local e = w[k]; local vs = {}; for v in pairs(e.vals) do vs[#vs+1] = v end; table.sort(vs)
      local s = {}; for i = 1, math.min(#vs, 40) do s[i] = string.format("%02X", vs[i]) end
      out:write(string.format("write %04X n=%d first=%d distinct=%d: %s\n", k, e.n, e.first, e.nv, table.concat(s, " "))) end
    local st = emu.getState()
    for k, v in pairs(st) do if type(k)=="string" and (k:find("mapper") or k:find("cpu.pc")) then out:write("state ", k, "=", tostring(v), "\n") end end
    out:close(); emu.stop(0)
  end
end, emu.eventType.endFrame)
