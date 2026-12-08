require "reel_config"

-- testing only (God mode). Does nothing once reel_config.settings().debug is false.
-- payload: session_id, and any of
--   always_hit, always_bounce, endless_health, endless_tokens (true / false), hp, tokens, gold (numbers)
--   spawn: "special", "super", "imposter", "boss" or "debuff" turns the box in play into that kind
--   special_rate, super_chance (0..1): overrides the chance a Special drops after a stop / is a Super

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
switch("always_bounce", "bounce")
switch("endless_health", "health")
switch("endless_tokens", "tokens")

-- sliders: chance (0..1) that a Special drops after a stop, and that a dropped Special is a Super
for _, name in ipairs({ "special_rate", "super_chance" }) do
    local v = tonumber(payload[name])
    if v then state.god[name] = math.max(0, math.min(1, v)) end
end

local function clamp(v, hi) return math.max(0, math.min(hi, math.floor(v))) end
local tokens_before, gold_before = state.tokens, state.gold
if tonumber(payload.gold) then state.gold = math.floor(tonumber(payload.gold)) end
if tonumber(payload.hp) then state.hp = clamp(tonumber(payload.hp), cfg.hp_max) end
if tonumber(payload.tokens) then state.tokens = clamp(tonumber(payload.tokens), cfg.token_cap) end
reel_config.apply_god(state, cfg)

-- spawn: turns the box in play into "special", "super", "imposter", "boss" or "debuff"
local spawn, first = payload.spawn, reel_config.next_reel(state)
if first < state.reel_count and (spawn == "special" or spawn == "super" or spawn == "imposter" or spawn == "boss" or spawn == "debuff") then
    local k = reel_config.key(first)
    if state.special and state.special.reel == first then state.special = nil end
    if spawn == "boss" or spawn == "debuff" then
        state.kinds[k] = spawn
        state.bounce_reel = nil
    else
        state.kinds[k] = nil
        state.special = { reel = first, super = spawn == "super", imposter = spawn == "imposter" }
        state.bounce_reel = nil      -- Special boxes never bounce
    end
end
reel_config.roll_bounce(state, cfg)

local save_err = game.battle_session_update(sid, state)
if save_err then output.error = "Cannot save session: " .. tostring(save_err); return end
reel_config.sync_run_items(state, cfg, tokens_before, gold_before, output)

reel_config.describe(state, cfg, output)
