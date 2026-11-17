-- Read-only ROM/RAM probe for E2.2; output stays in ignored research/traces/.
-- KUNIO_DEMO_PROBE = {output="absolute path", startToExit=false, frameLimit=12000}
-- Pinned Mesen 2.1.1 / 137ae7ce, cold boot, no savestate or memory pokes.
local config = assert(KUNIO_DEMO_PROBE)
local log = assert(io.open(config.output, "w"))
local function read(a) return emu.read(a, emu.memType.nesInternalRam, false) end
local demoSteps, gateCalls, firstGate, lastGate = 0, 0, nil, nil
local last, finished = nil, false
local function row(kind, detail)
    log:write(kind .. ",frame=" .. emu.getState().frameCount .. ",screen=" .. read(0x58) ..
        ",sub=" .. read(0x59) .. ",demo=" .. read(0x58B) .. ",lo=" .. read(0x589) ..
        ",hi=" .. read(0x58A) .. ",pad=" .. read(0x08) .. "," .. (detail or "") .. "\n")
    log:flush()
end
local function finish(reason, code)
    if finished then return end
    finished = true
    row("end", "reason=" .. reason .. ",gate_calls=" .. gateCalls .. ",first_gate=" ..
        tostring(firstGate) .. ",last_gate=" .. tostring(lastGate))
    log:close()
    emu.stop(code)
end
local function pads()
    for port=0,3 do
        emu.setInput({a=false,b=false,select=false,start=port==0 and config.startToExit and
            demoSteps>=8 and demoSteps<11,up=false,down=false,left=false,right=false},0,port)
    end
end
emu.addEventCallback(pads, emu.eventType.inputPolled)
emu.addMemoryCallback(pads,emu.callbackType.exec,0xEE06,0xEE06,emu.cpuType.nes)
emu.addMemoryCallback(function(address,value)
    row("write058B", "value=" .. value .. ",pc=" .. emu.getState()["cpu.pc"])
end,emu.callbackType.write,0x058B,0x058B,emu.cpuType.nes)
emu.addMemoryCallback(function()
    local frame=emu.getState().frameCount
    gateCalls=gateCalls+1
    firstGate=firstGate or frame
    lastGate=frame
    if gateCalls<=3 or read(0x589)==1 or read(0x08)&0x30~=0 then row("gate") end
end,emu.callbackType.exec,0xC4DB,0xC4DB,emu.cpuType.nes)
emu.addMemoryCallback(function()
    local key=read(0x58) .. ":" .. read(0x59) .. ":" .. read(0x58B)
    if key~=last then row("screen"); last=key end
    if read(0x58)==0 and read(0x58B)>=0x80 then demoSteps=demoSteps+1 end
    if demoSteps>0 and read(0x58)==1 then finish("demo_exit",0) end
end,emu.callbackType.exec,0xC478,0xC478,emu.cpuType.nes)
emu.addEventCallback(function()
    if emu.getState().frameCount>=(config.frameLimit or 12000) then finish("frame_limit",1) end
end,emu.eventType.endFrame)
