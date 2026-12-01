local function rand(state, lo, hi)
    state.rng = (state.rng or 0) + 1
    math.randomseed(state.seed + state.rng * 7919)
    return math.random(lo, hi)
end

local function new_target(state)
    if state.target == nil then
        return rand(state, 0, 7)
    end
    return (state.target + rand(state, 1, 7)) % 8
end

local sid   = payload.session_id
local level = tonumber(payload.level)

if not (sid and level) then output.error = "session_id and level are required"; return end
level = math.floor(level)
if level < 1 then output.error = "level must be at least 1"; return end
if level > 4503599627370495 then output.error = "level is too large"; return end

local state, err = game.battle_session_get(sid)
if err or not state then output.error = "Cannot find current session"; return end

state.seed = state.seed or (ctx.timestamp % 1000003)
state.rng  = state.rng or 0
state.level      = level
state.reel_count = 2 * level
state.target     = new_target(state)
state.done, state.correct = {}, 0
state.last_stop  = ctx.timestamp

local save_err = game.battle_session_update(sid, state)
if save_err then output.error = "Cannot save session: " .. tostring(save_err); return end

output.level      = state.level
output.reel_count = state.reel_count
output.target     = state.target