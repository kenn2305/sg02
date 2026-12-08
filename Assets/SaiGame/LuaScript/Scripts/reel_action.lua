require "reel_config"

-- payload.action:
--   "reroll"        spins a missed box again (costs gold while poisoned)
--   "skip"          spends a full token bar on a missed box, or on a Debuff box in play
--   "special_roll"  rolls the Special box `reel` for its reward; the box counts as done
--   "special_skip"  gives the Special box up for a little gold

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

local tokens_before, gold_before = state.tokens, state.gold
local k = reel_config.key(reel)
local clear, info, turned, dead = false, nil, nil, false

local function finish_level()
    clear = state.correct >= state.reel_count
    if clear then
        reel_config.go_to_level(state, state.level + 1, cfg)
        state.hp = math.min(cfg.hp_max, state.hp + cfg.clear_heal)
    end
end

if action == "special_roll" or action == "special_skip" then
    local sp = state.special
    if not sp or sp.reel ~= reel then output.error = "No Special box here"; return end
    -- out of health the token bar comes first
    if state.hp <= 0 then output.error = "Out of health: use the token bar"; return end
    if action == "special_roll" then
        info = reel_config.special_roll(state, cfg)
        info.cleansed = sp.super and reel_config.cleanse(state, cfg.cleanse_super) or 0
        if not state.done[k] then
            state.done[k] = true
            state.correct = state.correct + 1
            if state.last_miss == reel then state.last_miss = nil end
        end
        if state.bounce_reel == reel then state.bounce_reel = nil end
        info.super = sp.super
        reel_config.use_special(state)
        reel_config.apply_god(state, cfg)
        dead = reel_config.die_if_empty(state, cfg)     -- an Imposter can kill
        if not dead then finish_level() end
    else
        info = reel_config.special_skip(state, cfg)
        info.super, info.imposter = sp.super, sp.imposter == true
        -- the box stays a stopped Special: it counts as done, like a rolled one
        if not state.done[k] then
            state.done[k] = true
            state.correct = state.correct + 1
            if state.last_miss == reel then state.last_miss = nil end
        end
        if state.bounce_reel == reel then state.bounce_reel = nil end
        reel_config.use_special(state)
        reel_config.apply_god(state, cfg)
        finish_level()
    end
else
    if reel ~= reel_config.next_reel(state) or reel >= state.reel_count then output.error = "Invalid reel"; return end
    if action == "reroll" then
        if state.last_miss ~= reel then output.error = "This reel was not missed"; return end
        if state.hp <= 0 then output.error = "Out of health: use the token bar"; return end
        if state.poison > 0 then
            state.poison = state.poison - 1
            if state.gold > 0 then state.gold = state.gold - math.floor(state.gold * cfg.poison_share) end
        end
        state.last_miss = nil
        turned = reel_config.haunt(state, cfg, reel)
    elseif action == "skip" then
        -- out of health a full bar saves the run on any box (a sword or an Imposter leaves no missed one)
        if state.hp > 0 and state.last_miss ~= reel and state.kinds[k] ~= "debuff" then output.error = "This reel was not missed"; return end
        if state.tokens < cfg.token_cap then output.error = "The token bar is not full"; return end
        state.tokens = 0
        state.hp = math.min(cfg.hp_max, state.hp + cfg.skip_heal)
        state.done[k] = true
        state.correct = state.correct + 1
        state.last_miss = nil
        state.bounce_reel = nil
        reel_config.apply_god(state, cfg)
        finish_level()
    else
        output.error = "Unknown action"; return
    end
end

local save_err = game.battle_session_update(sid, state)
if save_err then output.error = "Cannot save session: " .. tostring(save_err); return end
-- only after the run is saved: a failed save must not leave items behind
reel_config.sync_run_items(state, cfg, tokens_before, gold_before, output)

output.action      = action
output.level_clear = clear
output.dead        = dead
output.special     = info
output.haunted_turned = turned
reel_config.describe(state, cfg, output)
