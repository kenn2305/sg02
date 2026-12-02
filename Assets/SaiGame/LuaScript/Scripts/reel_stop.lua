local MULTIPLE, WINDOW = 7, 1.0
local TOLERANCE = 1.5

local function key(n) return string.format("%.0f", n) end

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

local sid  = payload.session_id
local reel = tonumber(payload.reel)
local el   = tonumber(payload.elapsed)

if not (sid and reel and el) then output.error = "session_id, reel and elapsed are required"; return end
reel = math.floor(reel)

local state, err = game.battle_session_get(sid)
if err or not state then output.error = "Cannot find current session"; return end

state.seed = state.seed or (ctx.timestamp % 1000003)
state.rng  = state.rng or 0
state.done = state.done or {}
if type(state.correct) ~= "number" then state.correct = 0 end

if reel < 0 or reel >= state.reel_count then output.error = "Invalid reel"; return end
if state.done[key(reel)] then output.error = "This reel is already correct"; return end

-- reels are solved in order: only the first unsolved one may be stopped
local next_reel = 0
while state.done[key(next_reel)] do next_reel = next_reel + 1 end
if reel ~= next_reel then output.error = "Solve the earlier reels first"; return end

local server_el = ctx.timestamp - state.last_stop
if el < 0 or math.abs(el - server_el) > TOLERANCE then
    el = server_el
end

local hit = el >= MULTIPLE and (el % MULTIPLE) < WINDOW
local symbol
if hit then
    symbol = state.target
else
    symbol = rand(state, 0, 7)
end

state.last_stop = ctx.timestamp
local correct = (symbol == state.target)
if correct then
    state.done[key(reel)] = true
    state.correct = state.correct + 1
end

local clear = state.correct >= state.reel_count
if clear then
    state.level      = state.level + 1
    state.reel_count = 2 * state.level
    state.target     = new_target(state)
    state.done, state.correct = {}, 0
end

local save_err = game.battle_session_update(sid, state)
if save_err then output.error = "Cannot save session: " .. tostring(save_err); return end

output.symbol       = symbol
output.hit          = hit
output.correct      = correct
output.elapsed_used = el
output.level_clear  = clear
output.level        = state.level
output.reel_count   = state.reel_count
output.target       = state.target