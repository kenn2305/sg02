require "reel_config"

local cfg = reel_config.settings()
if not cfg.debug then output.error = "Debug tools are switched off"; return end

local sid   = payload.session_id
local level = tonumber(payload.level)

if not (sid and level) then output.error = "session_id and level are required"; return end
level = math.floor(level)
if level < 1 then output.error = "level must be at least 1"; return end
if level > 4503599627370495 then output.error = "level is too large"; return end

local state, err = game.battle_session_get(sid)
if err or not state then output.error = "Cannot find current session"; return end
reel_config.prepare(state, cfg, ctx.timestamp)

state.special = nil
reel_config.go_to_level(state, level, cfg)
if state.hp <= 0 then state.hp = cfg.hp_max end

if not reel_config.save(sid, state, cfg, state.tokens, state.gold, output) then return end

reel_config.describe(state, cfg, output)
