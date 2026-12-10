require "reel_config"

local cfg = reel_config.settings()
local sid    = payload.session_id
local reel   = tonumber(payload.reel)
local action = payload.action

if not (sid and reel and action) then output.error = "session_id, reel and action are required"; return end
reel = math.floor(reel)

local state, err = game.battle_session_get(sid)
if err or not state then output.error = "Cannot find current session"; return end
reel_config.prepare(state, cfg, ctx.timestamp)

local tokens_before, gold_before = state.tokens, state.gold
local result = { level_clear = false, dead = false }

local function special_refusal()
    if not state.special or state.special.reel ~= reel then return "No Special box here" end
    if state.hp <= 0 then return "Out of health: use the token bar" end
    return nil
end

local function next_box_refusal()
    if reel ~= reel_config.next_reel(state) or reel >= state.reel_count then return "Invalid reel" end
    return nil
end

local actions = {}

function actions.special_roll()
    local refused = special_refusal()
    if refused then return refused end
    state.shopping = false
    local info = reel_config.open_special(state, cfg, false)
    reel_config.mark_done(state, reel)
    reel_config.use_special(state)
    if state.hp > 0 then
        local from = #state.events + 1
        reel_config.spawn(state, cfg, state.imposter > 0)
        reel_config.tag(state, from, reel)
        if info.free then info.solved = reel_config.free_solve(state, cfg, info.free) end
    end
    reel_config.apply_god(state, cfg)
    result.special = info
    result.dead = reel_config.die_if_empty(state, cfg, reel)
    result.level_clear = not result.dead and reel_config.finish_level(state, cfg)
end

function actions.special_skip()
    local refused = special_refusal()
    if refused then return refused end
    state.shopping = false
    local super, imposter = state.special.super, state.special.imposter == true
    local info = reel_config.special_skip(state, cfg)
    info.super, info.imposter = super, imposter
    reel_config.mark_done(state, reel)
    reel_config.use_special(state)
    reel_config.apply_god(state, cfg)
    result.special = info
    result.level_clear = reel_config.finish_level(state, cfg)
    if not result.level_clear then reel_config.spawn(state, cfg, state.imposter > 0) end
end

function actions.reroll()
    local refused = next_box_refusal()
    if refused then return refused end
    if state.last_miss ~= reel then return "This reel was not missed" end
    if state.hp <= 0 then return "Out of health: use the token bar" end
    if state.poison > 0 then reel_config.lose_gold_share(state, cfg.poison_share, "poison") end
    reel_config.act(state, "GREMLIN", function() reel_config.change_gold(state, 2, "GREMLIN") end)
    state.last_miss = nil
    result.haunted_turned = reel_config.haunt(state, cfg, reel)
end

function actions.shop_reroll()
    if not state.shopping then return "The shop is closed" end
    local price = reel_config.shop_price(state)
    if not reel_config.can_pay(state, cfg, price) then return "Not enough gold" end
    if price == 0 then
        reel_config.spend(state, "BABAU")      -- the free reroll does not raise the next price
    else
        reel_config.change_gold(state, -price, "shop_reroll")
        state.shop_rerolls = (state.shop_rerolls or 0) + 1
    end
    reel_config.roll_offers(state)
end

-- card and to are 0-based positions, as the client counts them
function actions.card_buy()
    return reel_config.buy_card(state, cfg, math.floor(tonumber(payload.card) or -1) + 1)
end

function actions.card_sell()
    return reel_config.sell_card(state, math.floor(tonumber(payload.card) or -1) + 1)
end

function actions.card_move()
    return reel_config.move_card(state, math.floor(tonumber(payload.card) or -1) + 1, math.floor(tonumber(payload.to) or -1) + 1)
end

function actions.skip()
    local refused = next_box_refusal()
    if refused then return refused end
    if state.hp > 0 and state.last_miss ~= reel and state.kinds[reel_config.key(reel)] ~= "debuff" then return "This reel was not missed" end
    if state.tokens < cfg.token_cap then return "The token bar is not full" end
    state.shopping = false
    reel_config.spend_tokens(state, "skip")
    reel_config.heal(state, cfg, cfg.skip_heal, "skip")
    reel_config.mark_done(state, reel)
    state.last_miss = nil
    state.bounce_reel = nil
    reel_config.apply_god(state, cfg)
    result.level_clear = reel_config.finish_level(state, cfg)
    if not result.level_clear then reel_config.spawn(state, cfg, state.imposter > 0) end
end

local run = actions[action]
if run then
    output.error = run()
else
    output.error = next_box_refusal() or "Unknown action"
end
if output.error then return end

if not reel_config.save(sid, state, cfg, tokens_before, gold_before, output) then return end

output.action      = action
output.level_clear = result.level_clear
output.dead        = result.dead
output.special     = result.special
output.haunted_turned = result.haunted_turned
reel_config.describe(state, cfg, output)
