require "reel_config"

local cfg = reel_config.settings()
local now = ctx.timestamp

local session_id = game.battle_session_current_id()
local state = session_id and game.battle_session_get(session_id) or nil

local function main()
    if not state then
        state = { level = 1, reel_count = 2, seed = now % 1000003, rng = 0, last_stop = now }
        reel_config.prepare(state, cfg, now)
        state.target = reel_config.new_target(state)

        local err
        session_id, err = game.battle_session_create(state)
        if err then output.error = err; return false end
    else
        reel_config.prepare(state, cfg, now)
        if state.target == nil then state.target = reel_config.new_target(state) end
        -- coming back counts as a reroll, unless the run waits for the token bar
        if state.hp > 0 then state.last_miss = nil end
        state.last_stop = now
        reel_config.new_cue(state, cfg)
        local err = game.battle_session_update(session_id, state)
        if err then output.error = err; return false end
    end
    return true
end

if not main() then return end

output.session_id  = session_id
output.correct     = state.correct
output.done        = state.done
output.server_time = now
reel_config.describe(state, cfg, output)
