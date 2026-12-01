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

local session_id = game.battle_session_current_id()
local state = session_id and game.battle_session_get(session_id) or nil

local function main()
    if not state then
        state = {
            level      = 1,
            reel_count = 2,
            seed       = ctx.timestamp % 1000003,
            rng        = 0,
            done       = {},
            correct    = 0,
            last_stop  = ctx.timestamp,
        }
        state.target = new_target(state)

        local err
        session_id, err = game.battle_session_create(state)
        if err then output.error = err; return false end
    else
        state.seed = state.seed or (ctx.timestamp % 1000003)
        state.rng  = state.rng or 0
        state.done = state.done or {}
        if type(state.correct) ~= "number" then state.correct = 0 end
        if state.target == nil then state.target = new_target(state) end
        state.last_stop = ctx.timestamp
        local err = game.battle_session_update(session_id, state)
        if err then output.error = err; return false end
    end
    return true
end

if not main() then return end

output.session_id  = session_id
output.level       = state.level
output.reel_count  = state.reel_count
output.target      = state.target
output.correct     = state.correct
output.done        = state.done
output.server_time = ctx.timestamp