-- Mesen 2.1.1 (137ae7ce), NES only. See research/notes/MESEN_SETUP_WINDOWS.md.
-- Passive recorder. An external harness may supply KUNIO_CAPTURE and inject
-- explicitly documented inputs; this recorder never changes emulated memory.
local config = KUNIO_CAPTURE or {}
local outputFolder = config.outputFolder or "E:/kunio-kun/research/traces/"
local maxInstructions = config.maxInstructions or 100000
local maxFrames = config.maxFrames -- nil means instruction limit only.
local captureAllWrites = true
-- Free-text scenario label written to the metadata, e.g. "field-idle", "keeper-A".
local scenario = config.scenario or "unnamed"
-- Stage A5: snapshot RAM + PRG mapping before the first traced instruction,
-- and log controller state at every input poll.
local writeStartSnapshot = true
local logInput = true
assert(io and io.open, "Enable Lua io/os access in Mesen scripting settings")
assert(os and os.date, "Enable Lua io/os access in Mesen scripting settings")
local stem = outputFolder .. (config.stem or ("capture-" .. os.date("%Y%m%d-%H%M%S")))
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
metadata:write("scenario=" .. scenario .. "\n")
metadata:write("execution_mode=" .. (config.executionMode or "manual_gui") .. "\n")
metadata:write("start_snapshot=" .. (writeStartSnapshot and (output .. ".start.txt") or "disabled") .. "\n")
metadata:write("input_log=" .. (logInput and (output .. ".input.csv") or "disabled") .. "\n")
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
-- Format kunio-capture-start/1 (read by tests/Nes.Oracle/CaptureStart.cs).
-- All values decimal; ram is 2048 bytes of internal RAM as hex; prg_windowN is
-- the PRG-relative offset Mesen reports for $8000 + N*$2000 (empty if unmapped).
local function writeSnapshot(s, address)
    metadata:write("actual_region=" .. tostring(s.region) .. "\n")
    local snap = assert(io.open(output .. ".start.txt", "w"))
    snap:write("format=kunio-capture-start/1\n")
    snap:write("frame=" .. numeric(s, "frameCount") .. "\npc=" .. address .. "\n")
    for _, pair in ipairs({{"a", "cpu.a"}, {"x", "cpu.x"}, {"y", "cpu.y"}, {"sp", "cpu.sp"}, {"p", "cpu.ps"}}) do
        snap:write(pair[1] .. "=" .. numeric(s, pair[2]) .. "\n")
    end
    for window = 0, 3 do
        local location = emu.convertAddress(0x8000 + window * 0x2000, emu.memType.nesMemory, emu.cpuType.nes)
        local known = location.memType == emu.memType.nesPrgRom and location.address >= 0
        snap:write("prg_window" .. window .. "=" .. (known and tostring(location.address) or "") .. "\n")
    end
    local hex = {}
    for i = 0, 0x7FF do
        hex[#hex + 1] = string.format("%02X", emu.read(i, emu.memType.nesInternalRam, false))
    end
    snap:write("ram=" .. table.concat(hex) .. "\n")
    -- Raw mapper keys from Mesen's state table, unparsed: names vary by version.
    local keys = {}
    for key, _ in pairs(s) do
        if type(key) == "string" and string.find(key, "mapper", 1, true) then keys[#keys + 1] = key end
    end
    table.sort(keys)
    for _, key in ipairs(keys) do
        snap:write("state." .. key .. "=" .. tostring(s[key]) .. "\n")
    end
    snap:close()
end
local inputFile = nil
local portsFile = assert(io.open(output .. ".ports.csv", "w"))
portsFile:write("instruction_id,address,value\n")
local closed = false
local function closeCapture()
    if closed then return end
    closed = true
    file:flush(); file:close()
    if inputFile then inputFile:close() end
    portsFile:close()
    metadata:write("exec_count=" .. count .. "\nfirst_frame=" .. tostring(startFrame) ..
        "\nlast_frame=" .. tostring(lastFrame) .. "\nstop_reason=" .. stopReason .. "\n")
    metadata:close()
end
local function finish(reason)
    stopReason = reason
    current = nil
    closeCapture()
    if config.onComplete then config.onComplete(output, reason, count) end
    if config.headless then emu.stop(0) else emu.breakExecution() end
end
if logInput then
    inputFile = assert(io.open(output .. ".input.csv", "w"))
    -- buttons: A=$80 B=$40 Select=$20 Start=$10 Up=$08 Down=$04 Left=$02 Right=$01
    -- raw: '+'-joined keys that Mesen reported true (kept for verification).
    inputFile:write("frame,instruction_id,port,buttons,raw,source\n")
end
local buttonBits = {a=0x80, b=0x40, select=0x20, start=0x10, up=0x08, down=0x04, left=0x02, right=0x01}
local function pollInput(source)
    if closed or not inputFile or count == 0 then return end
    local frame = numeric(emu.getState(), "frameCount")
    for port = 0, 3 do
        local ok, state = pcall(emu.getInput, port)
        if ok and type(state) == "table" and next(state) ~= nil then
            local mask, pressed = 0, {}
            for key, value in pairs(state) do
                if value == true then
                    pressed[#pressed + 1] = tostring(key)
                    mask = mask | (buttonBits[key] or 0)
                end
            end
            table.sort(pressed)
            inputFile:write(frame .. "," .. count .. "," .. port .. "," .. mask .. "," .. table.concat(pressed, "+") .. "," .. source .. "\n")
        end
    end
end
local function instruction(address)
    if closed then return end
    if count >= maxInstructions then
        finish("instruction_limit")
        return
    end
    local s = emu.getState()
    local frame = numeric(s, "frameCount")
    if startFrame == nil then
        startFrame = frame
        if writeStartSnapshot then writeSnapshot(s, address) end
    end
    if maxFrames and frame - startFrame >= maxFrames then
        finish("frame_window_limit")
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
-- Capture the actual serial port values, including open-bus bits and DPCM
-- effects. Replay uses these observations rather than guessing controller I/O.
emu.addMemoryCallback(function(address, value)
    if current and not closed then portsFile:write(count .. "," .. address .. "," .. value .. "\n") end
end, emu.callbackType.read, 0x4016, 0x4017, emu.cpuType.nes)
emu.addEventCallback(function()
    if count > 0 and not closed then
        stopReason = "reset_invalidated_capture"
        current = nil
        closeCapture()
        if config.headless then emu.stop(1) else emu.breakExecution() end
        return
    end
    current, select, mode, r6, r7 = nil, nil, nil, nil, nil
end, emu.eventType.reset)
emu.addEventCallback(function() pollInput("inputPolled") end, emu.eventType.inputPolled)
emu.addMemoryCallback(function() pollInput("before_EE06") end,
    emu.callbackType.exec, 0xEE06, 0xEE06, emu.cpuType.nes)
emu.addEventCallback(function()
    stopReason = "savestate_invalidated_capture"
    current = nil
    closeCapture()
    error("Savestate load invalidates this capture: stop script and start a new file")
end, emu.eventType.stateLoaded)
emu.addEventCallback(function()
    closeCapture()
end, emu.eventType.scriptEnded)
emu.log("Capture ready: " .. output .. "; limit=" .. maxInstructions)
