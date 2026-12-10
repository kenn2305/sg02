require "reel_config"
require "reel_secret"

local cfg = reel_config.settings()
local now = ctx.timestamp

local session_id = game.battle_session_current_id() or payload.session_id
local state = session_id and game.battle_session_get(session_id) or nil

local function salt_seed()
    if state.salted then return end
    state.seed = (state.seed * reel_secret.salt()) % 2147483647
    state.salted = true
end

local function create_run()
    state = { level = 1, reel_count = 2, seed = now % 1000003, rng = 0 }
    reel_config.prepare(state, cfg, now)
    state.target = reel_config.new_target(state)
    state.events, state.fired = nil, nil

    local err
    session_id, err = game.battle_session_create(state)
    return err
end

local function resume_run()
    reel_config.prepare(state, cfg, now)
    if state.target == nil then state.target = reel_config.new_target(state) end
    state.events, state.fired = nil, nil
end

if not state then
    output.error = create_run()
    if output.error then return end
else
    resume_run()
end
state.shopping = false      -- the client starts a level once its shop board is gone: no more trading

salt_seed()
output.error = game.battle_session_update(session_id, state)
if output.error then return end

output.session_id  = session_id
output.correct     = state.correct
reel_config.describe(state, cfg, output)
