require "reel_config"

local cfg = reel_config.settings()
if not cfg.debug then output.error = "Debug tools are switched off"; return end

local sid = payload.session_id
if not sid then output.error = "session_id is required"; return end

local state, err = game.battle_session_get(sid)
if err or not state then output.error = "Cannot find current session"; return end
reel_config.prepare(state, cfg, ctx.timestamp)
if type(state.god) ~= "table" then state.god = {} end

local function switch(field, name)
    if payload[field] ~= nil then state.god[name] = payload[field] == true end
end

local function sliders()
    for _, name in ipairs({ "special_rate", "super_chance" }) do
        local v = tonumber(payload[name])
        if v then state.god[name] = math.max(0, math.min(1, v)) end
    end
end

local function clamp(v, hi) return math.max(0, math.min(hi, math.floor(v))) end

local function counters()
    if tonumber(payload.gold) then state.gold = math.floor(tonumber(payload.gold)) end
    if tonumber(payload.hp) then state.hp = clamp(tonumber(payload.hp), cfg.hp_max) end
    if tonumber(payload.tokens) then state.tokens = clamp(tonumber(payload.tokens), cfg.token_cap) end
end

local function spawn()
    local kind, first = payload.spawn, reel_config.next_reel(state)
    if first >= state.reel_count then return end
    local hostile = kind == "boss" or kind == "debuff"
    if not hostile and kind ~= "special" and kind ~= "super" and kind ~= "imposter" then return end
    if state.special and state.special.reel == first then state.special = nil end
    state.bounce_reel = nil
    if hostile then
        state.kinds[reel_config.key(first)] = kind
        return
    end
    state.kinds[reel_config.key(first)] = nil
    state.special = { reel = first, super = kind == "super", imposter = kind == "imposter" }
end

switch("always_hit", "hit")
switch("always_bounce", "bounce")
switch("endless_health", "health")
switch("endless_tokens", "tokens")
sliders()

local tokens_before, gold_before = state.tokens, state.gold
counters()
reel_config.apply_god(state, cfg)
spawn()
reel_config.roll_bounce(state, cfg)

if not reel_config.save(sid, state, cfg, tokens_before, gold_before, output) then return end

reel_config.describe(state, cfg, output)
