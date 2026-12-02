require "reel_config"

local cfg = reel_config.settings()
local now = ctx.timestamp

local sid  = payload.session_id
local reel = tonumber(payload.reel)
local el   = tonumber(payload.elapsed)

if not (sid and reel and el) then output.error = "session_id, reel and elapsed are required"; return end
reel = math.floor(reel)

local state, err = game.battle_session_get(sid)
if err or not state then output.error = "Cannot find current session"; return end
reel_config.prepare(state, cfg, now)

if reel < 0 or reel >= state.reel_count then output.error = "Invalid reel"; return end
if state.done[reel_config.key(reel)] then output.error = "This reel is already correct"; return end
-- reels are solved in order: only the first unsolved one may be stopped
if reel ~= reel_config.next_reel(state) then output.error = "Solve the earlier reels first"; return end
if state.hp <= 0 then output.error = "Out of health: use the token bar"; return end
if state.last_miss == reel then output.error = "Reroll this reel first"; return end

local server_el = now - state.last_stop
if el < 0 or math.abs(el - server_el) > cfg.tolerance then
    el = server_el
end

-- pressed while the box was shaking: always right. The client measures the press,
-- so a slow server never turns a quick reaction into a miss.
local cue = state.cue_at
local hit = reel_config.god(state, cfg, "hit")
    or (cue >= 0 and el >= cue and el <= cue + cfg.cue_window + cfg.cue_grace)

local symbol
if hit or reel_config.lucky(state, cfg) then
    symbol = state.target
else
    symbol = (state.target + reel_config.rand(state, 1, 7)) % 8
end
local correct = symbol == state.target
local tokens_before = state.tokens

state.last_stop = now
if correct then
    state.done[reel_config.key(reel)] = true
    state.correct = state.correct + 1
    state.last_miss = nil
    state.tokens = math.min(cfg.token_cap, state.tokens + 1)
else
    state.hp = state.hp - cfg.miss_damage
    state.last_miss = reel
    if reel_config.chance(state) < cfg.token_on_miss then
        state.tokens = math.min(cfg.token_cap, state.tokens + 1)
    end
end

reel_config.apply_god(state, cfg)

-- out of health: a full bar can still save the run, otherwise start over
local dead = false
if state.hp <= 0 then
    state.hp = 0
    if state.tokens < cfg.token_cap then
        dead = true
        state.hp = cfg.hp_max
        state.tokens = 0
        reel_config.go_to_level(state, 1, cfg)
    end
end

local clear = not dead and state.correct >= state.reel_count
if clear then
    reel_config.go_to_level(state, state.level + 1, cfg)
    state.hp = math.min(cfg.hp_max, state.hp + cfg.clear_heal)
end
reel_config.new_cue(state, cfg)

-- mirror the bar into the player's inventory
local change = state.tokens - tokens_before
if change ~= 0 then
    local def, def_err = game.get_item_def_by_code(cfg.token_code)
    local sync_err = def_err
    if not def_err then
        if change > 0 then sync_err = game.grant_item(def.id, change)
        else sync_err = game.deduct_item(def.id, -change) end
    end
    if sync_err then
        game.log("token inventory sync failed: " .. tostring(sync_err))
        output.inventory_error = tostring(sync_err)
    end
end

local save_err = game.battle_session_update(sid, state)
if save_err then output.error = "Cannot save session: " .. tostring(save_err); return end

output.symbol       = symbol
output.hit          = hit
output.correct      = correct
output.elapsed_used = el
output.level_clear  = clear
output.dead         = dead
reel_config.describe(state, cfg, output)
