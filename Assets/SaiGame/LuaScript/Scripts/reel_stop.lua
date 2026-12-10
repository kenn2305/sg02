require "reel_config"

local cfg = reel_config.settings()
local sid  = payload.session_id
local reel = tonumber(payload.reel)

if not (sid and reel) then output.error = "session_id and reel are required"; return end
reel = math.floor(reel)

local state, err = game.battle_session_get(sid)
if err or not state then output.error = "Cannot find current session"; return end
reel_config.prepare(state, cfg, ctx.timestamp)

local function refusal()
    if reel < 0 or reel >= state.reel_count then return "Invalid reel" end
    if state.done[reel_config.key(reel)] then return "This reel is already correct" end
    if reel ~= reel_config.next_reel(state) then return "Solve the earlier reels first" end
    if state.hp <= 0 then return "Out of health: use the token bar" end
    if state.last_miss == reel then return "Reroll this reel first" end
    if state.special and state.special.reel == reel then return "Roll or skip the Special box with reel_action" end
    return nil
end

output.error = refusal()
if output.error then return end

local kind = state.kinds[reel_config.key(reel)]
local tokens_before, gold_before = state.tokens, state.gold
local bounced = state.bounce_reel == reel
state.shopping = false
local symbol, correct, effect

if kind == "debuff" or kind == "boss" then
    effect = reel_config.apply_effect(state, cfg, kind)
    symbol, correct = effect.face, true
else
    if bounced or reel_config.god(state, cfg, "hit") or reel_config.lucky(state, cfg) then
        symbol = state.target
    else
        symbol = (state.target + reel_config.rand(state, 1, 7)) % 8
    end
    correct = symbol == state.target
end

if correct then
    reel_config.mark_done(state, reel)
    state.last_miss = nil
    state.bounce_reel = nil
    if not effect and reel_config.chance(state) < cfg.token_on_hit then reel_config.add_tokens(state, cfg, 1, "hit") end
else
    reel_config.change_hp(state, -cfg.miss_damage, "miss")
    state.last_miss = reel
    if reel_config.chance(state) < cfg.token_on_miss then reel_config.add_tokens(state, cfg, 1, "miss") end
end

if not effect then reel_config.card_rolled(state, cfg, symbol, correct) end

local cleansed = (bounced and not effect) and reel_config.cleanse(state, cfg.cleanse_bounce) or 0
local caught = effect and effect.effect
local lurking = state.imposter > 0 and caught ~= "imposter"
if lurking then state.imposter = state.imposter - 1 end
if state.poison > 0 and caught ~= "poison" then state.poison = state.poison - 1 end
if state.haunted > 0 and caught ~= "haunted" then state.haunted = state.haunted - 1 end
if state.rain > 0 then
    state.rain = state.rain - 1
    reel_config.add_tokens(state, cfg, 1, "rain")
end

reel_config.apply_god(state, cfg)

local dead = reel_config.die_if_empty(state, cfg, reel)
local clear = not dead and reel_config.finish_level(state, cfg)
if not dead and not clear then
    if correct then reel_config.spawn(state, cfg, lurking) end
    reel_config.roll_bounce(state, cfg)
end

if not reel_config.save(sid, state, cfg, tokens_before, gold_before, output) then return end

output.symbol       = symbol
output.hit          = bounced
output.cleansed     = cleansed
output.correct      = correct
output.effect       = effect
output.kind         = kind
output.level_clear  = clear
output.dead         = dead
reel_config.describe(state, cfg, output)
