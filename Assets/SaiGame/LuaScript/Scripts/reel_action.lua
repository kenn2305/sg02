require "reel_config"

-- payload.action: "reroll" spins a missed box again, "skip" spends a full token bar on it,
-- "ready" restarts the clock when the player can see the box again (after a level change)

local cfg = reel_config.settings()
local now = ctx.timestamp

local sid    = payload.session_id
local reel   = tonumber(payload.reel)
local action = payload.action

if not (sid and reel and action) then output.error = "session_id, reel and action are required"; return end
reel = math.floor(reel)

local state, err = game.battle_session_get(sid)
if err or not state then output.error = "Cannot find current session"; return end
reel_config.prepare(state, cfg, now)

if reel ~= reel_config.next_reel(state) or reel >= state.reel_count then output.error = "Invalid reel"; return end
if action ~= "ready" and state.last_miss ~= reel then output.error = "This reel was not missed"; return end

local clear = false
if action == "ready" then
    if state.hp <= 0 then output.error = "Out of health: use the token bar"; return end
elseif action == "reroll" then
    if state.hp <= 0 then output.error = "Out of health: use the token bar"; return end
elseif action == "skip" then
    if state.tokens < cfg.token_cap then output.error = "The token bar is not full"; return end
    local used = state.tokens
    local def, def_err = game.get_item_def_by_code(cfg.token_code)
    local sync_err = def_err or game.deduct_item(def.id, used)
    if sync_err then
        game.log("token inventory sync failed: " .. tostring(sync_err))
        output.inventory_error = tostring(sync_err)
    end
    state.tokens = 0
    state.hp = math.min(cfg.hp_max, state.hp + cfg.skip_heal)
    state.done[reel_config.key(reel)] = true
    state.correct = state.correct + 1
    clear = state.correct >= state.reel_count
    if clear then
        reel_config.go_to_level(state, state.level + 1, cfg)
        state.hp = math.min(cfg.hp_max, state.hp + cfg.clear_heal)
    end
else
    output.error = "Unknown action"; return
end

reel_config.apply_god(state, cfg)

if action ~= "ready" then state.last_miss = nil end
state.last_stop = now
reel_config.new_cue(state, cfg)

local save_err = game.battle_session_update(sid, state)
if save_err then output.error = "Cannot save session: " .. tostring(save_err); return end

output.action      = action
output.level_clear = clear
reel_config.describe(state, cfg, output)
