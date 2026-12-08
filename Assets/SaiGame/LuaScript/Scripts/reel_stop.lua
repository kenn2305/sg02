require "reel_config"

local cfg = reel_config.settings()
local now = ctx.timestamp

local sid  = payload.session_id
local reel = tonumber(payload.reel)

if not (sid and reel) then output.error = "session_id and reel are required"; return end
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
-- a Special box is rolled with reel_action, not stopped
if state.special and state.special.reel == reel then output.error = "Roll or skip the Special box with reel_action"; return end

local k = reel_config.key(reel)
local kind = state.kinds[k]
local tokens_before, gold_before = state.tokens, state.gold
local bounced = state.bounce_reel == reel
local symbol, correct, effect, ghost

if kind == "debuff" or kind == "boss" then
    -- no target here: the drum picks an effect and the box counts as done
    effect = reel_config.apply_effect(state, cfg, kind)
    symbol, correct = effect.face, true
else
    -- a bouncing box always lands on the target
    if bounced or reel_config.god(state, cfg, "hit") or reel_config.lucky(state, cfg) then
        symbol = state.target
    else
        symbol = (state.target + reel_config.rand(state, 1, 7)) % 8
    end
    correct = symbol == state.target
end

-- Haunted: a Boss or Debuff box may have to be rolled once more (once per box); the miss costs no health
if effect and effect.effect ~= "haunted" and state.haunted > 0 and not state.haunt_done[k]
   and reel_config.chance(state) < cfg.haunt_chance then
    state.haunt_done[k] = true
    correct, ghost = false, true
end

if correct then
    state.done[k] = true
    state.correct = state.correct + 1
    state.last_miss = nil
    state.bounce_reel = nil
    if not effect then reel_config.add_tokens(state, cfg, 1) end
elseif ghost then
    state.last_miss = reel
else
    state.hp = state.hp - cfg.miss_damage
    state.last_miss = reel
    if reel_config.chance(state) < cfg.token_on_miss then reel_config.add_tokens(state, cfg, 1) end
end
-- a rolled bouncing box shakes off one stop of the debuffs
local cleansed = (bounced and not effect) and reel_config.cleanse(state, cfg.cleanse_bounce) or 0
-- Haunted counts down on every stop (not on the stop that just caught it)
if state.haunted > 0 and not (effect and effect.effect == "haunted") then state.haunted = state.haunted - 1 end
-- Super Special: a token on every stop, hit or miss
if state.rain > 0 then
    state.rain = state.rain - 1
    reel_config.add_tokens(state, cfg, 1)
end

reel_config.apply_god(state, cfg)

-- out of health: a full bar can still save the run, otherwise start over
local dead = false
if state.hp <= 0 then
    state.hp = 0
    if state.tokens < cfg.token_cap then
        dead = true
        reel_config.lose_run(state, cfg)
    end
end

local clear = not dead and state.correct >= state.reel_count
if clear then
    reel_config.go_to_level(state, state.level + 1, cfg)
    state.hp = math.min(cfg.hp_max, state.hp + cfg.clear_heal)
end
if not dead and not clear then
    reel_config.roll_bounce(state, cfg)
    reel_config.maybe_special(state, cfg, reel)
end

local save_err = game.battle_session_update(sid, state)
if save_err then output.error = "Cannot save session: " .. tostring(save_err); return end
-- only after the run is saved: a failed save must not leave items behind
reel_config.sync_run_items(state, cfg, tokens_before, gold_before, output)

output.symbol       = symbol
output.hit          = bounced
output.cleansed     = cleansed
output.correct      = correct
output.haunted_roll = ghost == true
output.effect       = effect
output.kind         = kind
output.level_clear  = clear
output.dead         = dead
reel_config.describe(state, cfg, output)
