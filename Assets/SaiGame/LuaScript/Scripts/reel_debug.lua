require "reel_config"

-- testing only (God mode). Does nothing once reel_config.settings().debug is false.
-- payload: session_id, and any of
--   always_hit, always_cue, endless_health, endless_tokens (true / false), hp, tokens (numbers)

local cfg = reel_config.settings()
local now = ctx.timestamp
if not cfg.debug then output.error = "Debug tools are switched off"; return end

local sid = payload.session_id
if not sid then output.error = "session_id is required"; return end

local state, err = game.battle_session_get(sid)
if err or not state then output.error = "Cannot find current session"; return end
reel_config.prepare(state, cfg, now)
if type(state.god) ~= "table" then state.god = {} end

local function switch(field, name)
    if payload[field] ~= nil then state.god[name] = payload[field] == true end
end
switch("always_hit", "hit")
switch("always_cue", "cue")
switch("endless_health", "health")
switch("endless_tokens", "tokens")

local function clamp(v, hi) return math.max(0, math.min(hi, math.floor(v))) end
local tokens_before = state.tokens
if tonumber(payload.hp) then state.hp = clamp(tonumber(payload.hp), cfg.hp_max) end
if tonumber(payload.tokens) then state.tokens = clamp(tonumber(payload.tokens), cfg.token_cap) end
reel_config.apply_god(state, cfg)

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

state.last_stop = now
reel_config.new_cue(state, cfg)

local save_err = game.battle_session_update(sid, state)
if save_err then output.error = "Cannot save session: " .. tostring(save_err); return end

reel_config.describe(state, cfg, output)
