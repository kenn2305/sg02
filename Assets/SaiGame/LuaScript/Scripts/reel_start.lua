require "reel_config"
require "reel_secret"

local cfg = reel_config.settings()
local now = ctx.timestamp

-- The server expires a session 30 minutes after it was made, but scripts can still read and save it.
-- payload.session_id names the last run, so it carries on instead of starting again at level 1.
local session_id = game.battle_session_current_id() or payload.session_id
local state = session_id and game.battle_session_get(session_id) or nil

-- without this the rewards could be worked out from the time the run was made.
-- Only salt after the session exists: the client can read the data a session was created with.
local function salt_seed()
    if state.salted then return end
    state.seed = (state.seed * reel_secret.salt()) % 2147483647
    state.salted = true
end

local function main()
    if not state then
        state = { level = 1, reel_count = 2, seed = now % 1000003, rng = 0 }
        reel_config.prepare(state, cfg, now)
        state.target = reel_config.new_target(state)

        local err
        session_id, err = game.battle_session_create(state)
        if err then output.error = err; return false end
    else
        reel_config.prepare(state, cfg, now)
        if state.target == nil then state.target = reel_config.new_target(state) end
    end

    salt_seed()
    local err = game.battle_session_update(session_id, state)
    if err then output.error = err; return false end
    return true
end

if not main() then return end

output.session_id  = session_id
output.correct     = state.correct
reel_config.describe(state, cfg, output)
