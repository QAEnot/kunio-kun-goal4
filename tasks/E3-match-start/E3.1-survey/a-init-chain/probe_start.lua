-- Read-only startup survey, pinned Mesen 2.1.1 / 137ae7ce.
-- KUNIO_START_PROBE={folder=..., stem=...}; never writes emulated memory.
local c = assert(KUNIO_START_PROBE)
local log = assert(io.open(c.folder .. c.stem .. ".boundaries.txt", "w"))
local writes = assert(io.open(c.folder .. c.stem .. ".writes.csv", "w"))
writes:write("frame,address,value,writer_pc,writer_prg\n")
local function read(a) return emu.read(a, emu.memType.nesInternalRam, false) end
local writeCount = 0
local function mapped(pc, bank)
    local a = emu.convertAddress(pc, emu.memType.nesMemory, emu.cpuType.nes)
    return a.memType == emu.memType.nesPrgRom and a.address == bank * 0x4000 + pc - (bank == 7 and 0xC000 or 0x8000)
end
local function snapshot(name)
    local hex = {}
    for a = 0, 0x7FF do hex[#hex+1] = string.format("%02X", read(a)) end
    log:write("boundary=" .. name .. "\nframe=" .. emu.getState().frameCount .. "\nwrite_count=" .. writeCount .. "\nram=" .. table.concat(hex) .. "\n")
    log:flush()
end
local armed, finished, last = false, false, ""
local function inject()
    local down = emu.getState().frameCount % 120 < 8
    emu.setInput({a=down, start=down}, 0, 0)
    emu.setInput({}, 0, 1)
end
emu.addEventCallback(inject, emu.eventType.inputPolled)
emu.addMemoryCallback(inject, emu.callbackType.exec, 0xEE06, 0xEE06, emu.cpuType.nes)
local hooks = {
    {5,0x86B3,"menu-defaults"}, {5,0xB3D8,"initial-reset-caller"}, {5,0xBB47,"match-reset"},
    {5,0xB9C4,"random-options"}, {5,0xBB66,"rain-parameter"},
    {5,0x924D,"menu-selection"}, {5,0x9277,"selection-fade"}, {5,0x929B,"start-selection"},
    {7,0xC335,"condition-wrapper"}, {0,0xBF06,"conditions"},
    {5,0x92A7,"field-caller"}, {5,0xBB84,"field-control"},
    {5,0x92AA,"stats-caller"}, {1,0xBC12,"team-stats"},
    {5,0x929E,"conditions-return"}, {5,0x92AD,"stats-return"},
    {5,0x90A9,"menu-display-tail",true}, {5,0x90C6,"menu-display-return",true},
    {5,0x807A,"menu-dispatch-return",true}, {7,0xC4BA,"main-menu-return",true},
    {5,0x97C3,"options-exit"}, {5,0x97D4,"options-field-caller"},
}
for _, h in ipairs(hooks) do
    emu.addMemoryCallback(function()
        if finished or (h[4] and not armed) or not mapped(h[2],h[1]) then return end
        if h[2] == 0x924D and read(0x58B) < 128 then
            local y = read(0x5CA) * 2 + (read(0x57) >= 128 and 0 or 1)
            if emu.read(0x92BF + y, emu.memType.nesMemory, false) == 0 then armed = true end
        end
        snapshot(h[3])
    end, emu.callbackType.exec, h[2], h[2], emu.cpuType.nes)
end
emu.addMemoryCallback(function(address,value)
    if not armed or finished then return end
    local s=emu.getState()
    local pc=s["cpu.pc"]
    local a=emu.convertAddress(pc,emu.memType.nesMemory,emu.cpuType.nes)
    writeCount=writeCount+1
    writes:write(s.frameCount .. "," .. (address & 0x7FF) .. "," .. value .. "," .. pc .. "," .. a.address .. "\n")
end,emu.callbackType.write,0,0x1FFF,emu.cpuType.nes)
emu.addMemoryCallback(function()
    if finished then return end
    local key=read(0x58).."/"..read(0x59)
    if key~=last then snapshot("screen-"..key); last=key end
    if armed and read(0x58)==0 and read(0x59)==0 and read(0x58B)<128 then
        snapshot("first-kickoff-entry")
        finished=true; writes:close(); log:close(); emu.stop(0)
    end
end,emu.callbackType.exec,0xC478,0xC478,emu.cpuType.nes)
emu.addEventCallback(function()
    if not finished and emu.getState().frameCount >= 2500 then
        log:write("failed=no-first-kickoff\n"); log:close(); writes:close(); finished=true; emu.stop(1)
    end
end,emu.eventType.endFrame)
