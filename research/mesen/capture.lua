-- Mesen 2.1.1 (137ae7ce), NES only. See research/notes/MESEN_SETUP_WINDOWS.md.
-- No emulated memory writes, resets or input injection.
local outputFolder = "E:/kunio-kun/research/traces/"
local maxInstructions = 100000
local maxFrames = nil -- For movement experiments: set 8 and raise safety limit to 150000.
local captureAllWrites = true
assert(io and io.open, "Enable Lua io/os access in Mesen scripting settings")
assert(os and os.date, "Enable Lua io/os access in Mesen scripting settings")
local stem = outputFolder .. "capture-" .. os.date("%Y%m%d-%H%M%S")
local output, suffix = stem .. ".csv", 0
while true do
    local existing = io.open(output, "r")
    if not existing then break end
    existing:close()
    suffix = suffix + 1
    output = stem .. "-" .. suffix .. ".csv"
end
local file = assert(io.open(output, "w"))
local metadata = assert(io.open(output .. ".meta.txt", "w"))
metadata:write("script_target=Mesen 2.1.1; actual version must be recorded manually\n")
metadata:write("rom_sha256=UNKNOWN; verify local ROM separately\n")
metadata:write("maxInstructions=" .. maxInstructions .. "\nmaxFrames=" .. tostring(maxFrames) .. "\n")
local startFrame, lastFrame, stopReason = nil, nil, "manual_script_stop"
file:write("frame,pc,a,x,y,sp,p,write_addr,write_value,prg_mode,r6,r7,event,instruction_id,pc_prg_offset,write_frame\n")
local current, count = nil, 0
local select, mode, r6, r7 = nil, nil, nil, nil
local function numeric(state, key)
    assert(type(state[key]) == "number", "Missing state key: " .. key)
    return state[key]
end
local function cell(value)
    if value == nil then return "" end
    return tostring(value)
end
local function emit(event, address, value, writeFrame)
    local row = {}
    for _, key in ipairs({"frame", "pc", "a", "x", "y", "sp", "p"}) do
        row[#row + 1] = cell(current[key])
    end
    row[#row + 1] = cell(address)
    row[#row + 1] = cell(value)
    local known = current.mode ~= nil and current.r6 ~= nil and current.r7 ~= nil
    row[#row + 1] = known and cell(current.mode) or ""
    row[#row + 1] = known and cell(current.r6) or ""
    row[#row + 1] = known and cell(current.r7) or ""
    row[#row + 1] = event
    row[#row + 1] = tostring(count)
    row[#row + 1] = cell(current.prg)
    row[#row + 1] = cell(writeFrame)
    file:write(table.concat(row, ",") .. "\n")
end
local function instruction(address)
    if count >= maxInstructions then
        stopReason = "instruction_limit"
        file:flush()
        current = nil
        emu.breakExecution()
        return
    end
    local s = emu.getState()
    local frame = numeric(s, "frameCount")
    if startFrame == nil then startFrame = frame end
    if maxFrames and frame - startFrame >= maxFrames then
        stopReason = "frame_window_limit"
        file:flush()
        current = nil
        emu.breakExecution()
        return
    end
    lastFrame = frame
    count = count + 1
    current = {frame=numeric(s, "frameCount"), pc=address,
        a=numeric(s, "cpu.a"), x=numeric(s, "cpu.x"), y=numeric(s, "cpu.y"),
        sp=numeric(s, "cpu.sp"), p=numeric(s, "cpu.ps"), mode=mode, r6=r6, r7=r7}
    local location = emu.convertAddress(address, emu.memType.nesMemory, emu.cpuType.nes)
    if location.memType == emu.memType.nesPrgRom and location.address >= 0 then
        current.prg = location.address -- PRG-relative, not whole-file offset
    end
    emit("exec")
    if count % 4096 == 0 then file:flush() end
end
local function write(address, value)
    if not current then return end -- attach before RESET; no fabricated instruction PC
    emit("write", address, value, numeric(emu.getState(), "frameCount"))
    if address >= 0x8000 then
        local register = address & 0xE001
        if register == 0x8000 then
            select = value & 7
            mode = (value >> 6) & 1
        elseif register == 0x8001 then
            if select == 6 then r6 = value end
            if select == 7 then r7 = value end
            if select == nil then r6, r7 = nil, nil end
        end
    end
    -- Intentionally return nil: never replace a bus value.
end
emu.addMemoryCallback(instruction, emu.callbackType.exec, 0, 0xFFFF, emu.cpuType.nes)
emu.addMemoryCallback(write, emu.callbackType.write,
    captureAllWrites and 0 or 0x8000, 0xFFFF, emu.cpuType.nes)
emu.addEventCallback(function()
    current, select, mode, r6, r7 = nil, nil, nil, nil, nil
end, emu.eventType.reset)
emu.addEventCallback(function()
    error("Savestate load invalidates this capture: stop script and start a new file")
end, emu.eventType.stateLoaded)
emu.addEventCallback(function()
    file:flush(); file:close()
    metadata:write("exec_count=" .. count .. "\nfirst_frame=" .. tostring(startFrame) ..
        "\nlast_frame=" .. tostring(lastFrame) .. "\nstop_reason=" .. stopReason .. "\n")
    metadata:close()
end, emu.eventType.scriptEnded)
emu.log("Capture ready: " .. output .. "; limit=" .. maxInstructions)
