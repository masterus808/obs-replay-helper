-- Play ShareX's completion sound and hand off routing/notification asynchronously.
obs = obslua

local script_dir = script_path()
if not string.match(script_dir, "[/\\]$") then script_dir = script_dir .. "/" end

-- User configuration: edit these values as needed.
local CONFIG = {
	triggerSfx = true,
	triggerNotification = true,
	createSubdirectories = true,
	matchNvidiaFilenames = true,
	replayRootPath = "OBS", -- use the saved replay's parent folder
	wavPath = script_dir .. "TaskCompletedSound.wav",
}

local ffi = require("ffi")
ffi.cdef[[
typedef unsigned short wchar_t;
typedef struct {
	unsigned short wYear, wMonth, wDayOfWeek, wDay;
	unsigned short wHour, wMinute, wSecond, wMilliseconds;
} SYSTEMTIME;
int PlaySoundW(const wchar_t *sound, void *module, unsigned int flags);
int MultiByteToWideChar(unsigned int codePage, unsigned long flags, const char *input, int inputLength, wchar_t *output, int outputLength);
void GetLocalTime(SYSTEMTIME *systemTime);
void *ShellExecuteW(void *window, const wchar_t *operation, const wchar_t *file, const wchar_t *parameters, const wchar_t *directory, int show);
]]
local winmm = ffi.load("winmm")
local shell32 = ffi.load("shell32")
local kernel32 = ffi.load("kernel32")

local SND_ASYNC = 0x0001
local SND_NODEFAULT = 0x0002
local SND_FILENAME = 0x00020000
local toast_path = string.gsub(script_dir .. "replay-toast.vbs", "/", "\\")

local function to_wide(value)
	local length = kernel32.MultiByteToWideChar(65001, 0, value, #value, nil, 0)
	local buffer = ffi.new("wchar_t[?]", length + 1)
	if length > 0 then kernel32.MultiByteToWideChar(65001, 0, value, #value, buffer, length) end
	buffer[length] = 0
	return buffer
end

local sound_wide = to_wide(string.gsub(CONFIG.wavPath, "/", "\\"))
local function quote_arg(value) return '"' .. value .. '"' end

local function launch_helper(parameters)
	shell32.ShellExecuteW(nil, to_wide("open"), to_wide("wscript.exe"), to_wide(parameters), nil, 0)
end

local function wav_exists()
	local file = io.open(CONFIG.wavPath, "rb")
	if file then file:close(); return true end
	return false
end

local function nvidia_style_timestamp()
	local now = ffi.new("SYSTEMTIME[1]")
	kernel32.GetLocalTime(now)
	local t = now[0]
	return string.format("%04d.%02d.%02d - %02d.%02d.%02d.%02d",
		tonumber(t.wYear), tonumber(t.wMonth), tonumber(t.wDay), tonumber(t.wHour),
		tonumber(t.wMinute), tonumber(t.wSecond), math.floor(tonumber(t.wMilliseconds) / 10))
end

local function on_event(event)
	if event ~= obs.OBS_FRONTEND_EVENT_REPLAY_BUFFER_SAVED then return end
	local replay_path = obs.obs_frontend_get_last_replay()
	if CONFIG.triggerSfx then
		if wav_exists() then
			local ok = winmm.PlaySoundW(sound_wide, nil, SND_FILENAME + SND_ASYNC + SND_NODEFAULT)
			if ok == 0 then obs.script_log(obs.LOG_WARNING, "Windows could not play the configured WAV file.") end
		else
			obs.script_log(obs.LOG_WARNING, "Configured WAV is missing; check wavPath.")
		end
	end
	-- Routing always runs; the notification itself is controlled independently.
	local args = quote_arg(toast_path)
	args = args .. " " .. quote_arg(replay_path or "")
	args = args .. " " .. tostring(CONFIG.triggerNotification)
	args = args .. " " .. quote_arg(CONFIG.replayRootPath)
	args = args .. " " .. tostring(CONFIG.createSubdirectories)
	args = args .. " " .. tostring(CONFIG.matchNvidiaFilenames)
	args = args .. " " .. quote_arg(nvidia_style_timestamp())
	launch_helper(args)
end

function script_description()
	return "Configurable replay sound, notifications, save location, folders, and filenames."
end

function script_load(settings)
	obs.obs_frontend_add_event_callback(on_event)
	obs.script_log(obs.LOG_INFO, "Replay completion sound loaded.")
end
