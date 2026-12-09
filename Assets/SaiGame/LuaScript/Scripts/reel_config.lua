function settings()
    return {
        debug         = false,

        hp_max        = 100,
        miss_damage   = 5,
        clear_heal    = 20,
        token_code    = "insurance_token",
        token_cap     = 8,
        token_on_hit  = 0.20,
        token_on_miss = 0.15,
        skip_heal     = 50,
        bag           = 4,
        bag_hits      = 1,

        bounce_chance = 0.15,

        debuff_from   = 3,
        hostile_share = 0.40,
        hostile_growth = 0.015,
        hostile_share_max = 0.60,
        boss_every    = 5,
        boss_late_from = 15,
        boss_every_late = 4,
        debuff_spawn  = 0.25,
        debuff_growth = 0.015,
        debuff_spawn_max = 0.40,
        boss_spawn    = 0.10,
        hostile_max   = 0.70,
        special_chance = 0.30,
        super_chance  = 0.20,
        spawn_reach   = 3,
        free_tokens   = 1,

        gold_code     = "gold_coin",
        gold_floor    = 0,
        gold_roll     = 20,
        gold_pack     = 15,
        gold_skip     = 10,
        gold_surplus  = 5,
        gold_debuff   = 5,
        gold_boss     = 20,

        reward_weights       = { 35, 25, 20, 15, 5 },
        reward_weights_super = { 30, 30, 25, 10, 5 },
        heal_small    = 25,
        token_bonus   = 2,
        skip_token_chance = 0.25,
        rain_turns    = 10,
        complete_share       = 0.10,
        complete_share_super = 0.20,

        win_chance    = 0.15,
        boss_win_chance = 0.05,
        win_gold      = 5,
        win_tokens    = 3,
        win_heal      = 0.10,

        sword_damage  = 20,
        thief_share   = 0.35,
        thief_tokens  = 1,
        lock_tokens   = 3,
        collector_tokens = 4,
        skull_share   = 0.10,
        poison_turns  = 10,
        poison_share  = 0.02,
        poison_hurt   = 20,
        poison_heal_cut = 10,
        cleanse_bounce = 1,
        cleanse_super  = 3,
        boss_damage   = 0.30,
        haunt_debuff  = 0.30,
        haunt_boss    = 0.10,
        haunted_turns = 10,
        zombie_share  = 0.10,
        zombie_debuff = 0.20,
        zombie_boss   = 0.15,
        betrayer_turns  = 10,
        betrayer_damage = 0.10,
        betrayer_tokens = 2,
        imposter_turns  = 20,
        imposter_chance = 0.50,
        imposter_gold   = 0.20,
        imposter_damage = 0.30
    }
end

function rand(state, lo, hi)
    state.rng = (state.rng or 0) + 1
    math.randomseed(state.seed + state.rng * 7919)
    return math.random(lo, hi)
end

function chance(state)
    return (rand(state, 0, 999999) / 1000000)
end

function pick(state, weights)
    local total = 0
    for _, w in ipairs(weights) do total = total + w end
    local r = rand(state, 1, total)
    for i, w in ipairs(weights) do
        r = r - w
        if r <= 0 then return i - 1 end
    end
    return #weights - 1
end

function take(state, pool)
    return table.remove(pool, rand(state, 1, #pool))
end

function key(n)
    return string.format("%.0f", n)
end

function record(state, kind, amount, source)
    if amount ~= 0 and state.events then
        state.events[#state.events + 1] = { type = kind, amount = amount, source = source }
    end
end

function record_box(state, event, box, kind, source)
    if state.events then
        state.events[#state.events + 1] = { type = event, box = box, kind = kind, source = source }
    end
end

function change_hp(state, amount, source)
    if amount < 0 and state.poison > 0 then
        amount = -math.ceil(-amount * (100 + settings().poison_hurt) / 100)
    end
    state.hp = state.hp + amount
    record(state, "hp", amount, source)
    return amount
end

function heal(state, cfg, most, source)
    if state.poison > 0 then most = math.floor(most * (100 - cfg.poison_heal_cut) / 100) end
    local healed = math.min(cfg.hp_max, state.hp + most) - state.hp
    change_hp(state, healed, source)
    return healed
end

function change_gold(state, amount, source)
    state.gold = state.gold + amount
    record(state, "gold", amount, source)
end

function lose_gold_share(state, share, source)
    local lost = state.gold > 0 and math.floor(state.gold * share) or 0
    change_gold(state, -lost, source)
    return lost
end

function add_tokens(state, cfg, n, source)
    local used = math.min(cfg.token_cap - state.tokens, n)
    state.tokens = state.tokens + used
    record(state, "tokens", used, source)
    change_gold(state, (n - used) * cfg.gold_surplus, "surplus")
end

function lose_tokens(state, n, source)
    local lost = math.min(n, state.tokens)
    state.tokens = state.tokens - lost
    record(state, "tokens", -lost, source)
    return lost
end

function spend_tokens(state, source)
    record(state, "tokens", -state.tokens, source)
    state.tokens = 0
end

function god(state, cfg, name)
    return cfg.debug == true and type(state.god) == "table" and state.god[name] == true
end

function god_value(state, cfg, name, default)
    if cfg.debug == true and type(state.god) == "table" and type(state.god[name]) == "number" then return state.god[name] end
    return default
end

function apply_god(state, cfg)
    if god(state, cfg, "health") then state.hp = cfg.hp_max end
    if god(state, cfg, "tokens") then state.tokens = cfg.token_cap end
end

function prepare(state, cfg, now)
    state.events = {}
    state.seed = state.seed or (now % 1000003)
    state.rng  = state.rng or 0
    state.done = state.done or {}
    if type(state.correct) ~= "number" then state.correct = 0 end
    if type(state.hp) ~= "number" then state.hp = cfg.hp_max end
    if type(state.tokens) ~= "number" then state.tokens = 0 end
    if type(state.gold) ~= "number" then state.gold = 0 end
    if type(state.poison) ~= "number" then state.poison = 0 end
    if type(state.rain) ~= "number" then state.rain = 0 end
    if type(state.imposter) ~= "number" then state.imposter = 0 end
    if type(state.betrayer) ~= "number" then state.betrayer = 0 end
    if type(state.haunted) ~= "number" then state.haunted = state.haunted == true and cfg.haunted_turns or 0 end
    if type(state.kinds) ~= "table" and state.level and state.reel_count then build_kinds(state, cfg) end
end

function new_target(state)
    if state.target == nil then
        return rand(state, 0, 7)
    end
    return (state.target + rand(state, 1, 7)) % 8
end

function next_reel(state)
    local n = 0
    while state.done[key(n)] do n = n + 1 end
    return n
end

function mark_done(state, reel)
    local k = key(reel)
    if not state.done[k] then
        state.done[k] = true
        state.correct = state.correct + 1
        if state.last_miss == reel then state.last_miss = nil end
    end
    if state.bounce_reel == reel then state.bounce_reel = nil end
end

function lucky(state, cfg)
    if (state.bag_left or 0) <= 0 then
        state.bag_left, state.bag_hits = cfg.bag, cfg.bag_hits
    end
    local win = rand(state, 1, state.bag_left) <= state.bag_hits
    state.bag_left = state.bag_left - 1
    if win then state.bag_hits = state.bag_hits - 1 end
    return win
end

function reels_for(level)
    if level <= 5 then return 2 * level end
    return 10 + math.floor(4 * math.log(level / 5) / math.log(2) + 0.5)
end

function go_to_level(state, level, cfg)
    state.shop_rerolls = 0
    state.level      = level
    state.reel_count = reels_for(level)
    state.target     = new_target(state)
    state.done, state.correct = {}, 0
    state.last_miss  = nil
    state.bounce_reel = nil
    build_kinds(state, cfg)
end

-- Shop reroll price: 2,2,3,3,4,4,5,5,6,6 then +1 every 4 rerolls; back to 2 on every new level (card-system.md)
function shop_price(state)
    local n = state.shop_rerolls or 0
    if n < 10 then return 2 + math.floor(n / 2) end
    return 6 + math.floor((n - 8) / 4)
end

function finish_level(state, cfg)
    if state.correct < state.reel_count then return false end
    go_to_level(state, state.level + 1, cfg)
    heal(state, cfg, cfg.clear_heal, "level_clear")
    return true
end

function die_if_empty(state, cfg)
    if state.hp > 0 then return false end
    state.hp = 0
    if state.tokens >= cfg.token_cap then return false end
    state.hp, state.tokens, state.gold, state.shop_rerolls = cfg.hp_max, 0, 0, 0
    state.poison, state.rain, state.haunted, state.imposter, state.betrayer = 0, 0, 0, 0, 0
    state.special = nil
    go_to_level(state, 1, cfg)
    return true
end

function hostile_room(state, cfg)
    local n = 0
    for _, v in pairs(state.kinds) do if v == "boss" or v == "debuff" then n = n + 1 end end
    return math.max(0, math.floor(state.reel_count * cfg.hostile_max) - n)
end

function build_kinds(state, cfg)
    local held = state.special
    state.kinds, state.special = {}, nil
    if held then place_special(state, cfg, held.super, held.imposter) end
    if state.level < cfg.debuff_from then return end
    local n = state.reel_count
    local gap = state.level >= cfg.boss_late_from and cfg.boss_every_late or cfg.boss_every
    for i = gap - 1, n - 1, gap do state.kinds[key(i)] = "boss" end
    local share = math.min(cfg.hostile_share_max, cfg.hostile_share + cfg.hostile_growth * (state.level - cfg.debuff_from))
    local want = math.min(math.max(1, math.ceil(n * share) - math.floor(n / gap)), hostile_room(state, cfg))
    local pool = {}
    for i = 0, n - 1 do
        if not state.kinds[key(i)] and not (state.special and state.special.reel == i) then pool[#pool + 1] = i end
    end
    for _ = 1, math.min(want, #pool) do state.kinds[key(take(state, pool))] = "debuff" end
end

function ahead(state, cfg)
    local pool, seen, i = {}, 0, next_reel(state)
    while i < state.reel_count and seen < cfg.spawn_reach do
        local k = key(i)
        if not state.done[k] then
            seen = seen + 1
            if state.kinds[k] == nil and not (state.special and state.special.reel == i)
               and i ~= state.bounce_reel and i ~= state.last_miss then pool[#pool + 1] = i end
        end
        i = i + 1
    end
    return pool
end

function grow(state, cfg, kind)
    local pool = ahead(state, cfg)
    if #pool == 0 or hostile_room(state, cfg) <= 0 then return end
    local box = take(state, pool)
    state.kinds[key(box)] = kind
    record_box(state, "box", box, kind, "spawn")
end

function spawn(state, cfg, lurking)
    if state.correct >= state.reel_count then return end
    local hostiles = state.level >= cfg.debuff_from
    local boss = hostiles and cfg.boss_spawn or 0
    local debuff = hostiles and math.min(cfg.debuff_spawn_max, cfg.debuff_spawn + cfg.debuff_growth * (state.level - cfg.debuff_from)) or 0
    local special = god_value(state, cfg, "special_rate", cfg.special_chance)
    local r = chance(state)
    if r < special then drop_special(state, cfg, lurking)
    elseif r < special + boss then grow(state, cfg, "boss")
    elseif r < special + boss + debuff then grow(state, cfg, "debuff") end
end

function infect(state, cfg, share, source)
    local pool, first = {}, next_reel(state)
    for i = first + 1, state.reel_count - 1 do
        local k = key(i)
        if not state.done[k] and state.kinds[k] == nil
           and not (state.special and state.special.reel == i) then pool[#pool + 1] = i end
    end
    local want = math.max(1, math.min(math.ceil((state.reel_count - first - 1) * share), hostile_room(state, cfg)))
    local turned = 0
    for _ = 1, math.min(want, #pool) do
        local box = take(state, pool)
        state.kinds[key(box)] = "debuff"
        record_box(state, "box", box, "debuff", source)
        turned = turned + 1
    end
    return turned
end

function revive(state, cfg, source)
    local pool = {}
    for i = 0, state.reel_count - 1 do if state.done[key(i)] then pool[#pool + 1] = i end end
    local want, risen = math.ceil(#pool * cfg.zombie_share), 0
    for _ = 1, math.min(want, #pool) do
        local box = take(state, pool)
        local k = key(box)
        state.done[k] = nil
        state.correct = state.correct - 1
        state.kinds[k] = nil
        local r, kind = chance(state), ""
        if r < cfg.zombie_boss then kind = "boss"
        elseif r < cfg.zombie_boss + cfg.zombie_debuff then kind = "debuff" end
        if kind ~= "" then state.kinds[k] = kind end
        record_box(state, "revive", box, kind, source)
        risen = risen + 1
    end
    return risen
end

function haunt(state, cfg, reel)
    if state.haunted <= 0 or state.kinds[key(reel)] ~= nil or (state.special and state.special.reel == reel) then return nil end
    if hostile_room(state, cfg) <= 0 then return nil end
    local r = chance(state)
    local kind = nil
    if r < cfg.haunt_boss then kind = "boss"
    elseif r < cfg.haunt_boss + cfg.haunt_debuff then kind = "debuff" end
    if kind then
        state.kinds[key(reel)] = kind
        record_box(state, "box", reel, kind, "haunted")
    end
    return kind
end

function roll_bounce(state, cfg)
    local first = next_reel(state)
    if state.bounce_reel ~= first then state.bounce_reel = nil end
    local kind = state.kinds[key(first)]
    if kind == "boss" or kind == "debuff" or (state.special and state.special.reel == first) then
        state.bounce_reel = nil; return
    end
    if first < state.reel_count and state.bounce_reel == nil
       and (god(state, cfg, "bounce") or chance(state) < cfg.bounce_chance) then
        state.bounce_reel = first
    end
end

function place_special(state, cfg, super, imposter)
    local pool = ahead(state, cfg)
    if #pool == 0 then return false end
    state.special = { reel = take(state, pool), super = super == true, imposter = imposter == true }
    return true
end

function drop_special(state, cfg, lurking)
    if state.special ~= nil then return end
    local imposter = lurking and chance(state) < cfg.imposter_chance
    local super = not imposter and chance(state) < god_value(state, cfg, "super_chance", cfg.super_chance)
    if place_special(state, cfg, super, imposter) then
        record_box(state, "special", state.special.reel, super and "super" or "special", "drop")
    end
end

function tag(state, from, box)
    for i = from, #state.events do state.events[i].at = box end
end

function betray(state, cfg)
    if state.betrayer <= 0 then return nil end
    state.betrayer = state.betrayer - 1
    local hurt = change_hp(state, -math.ceil(cfg.hp_max * cfg.betrayer_damage), "betrayer")
    return { hp = hurt, tokens = -lose_tokens(state, cfg.betrayer_tokens, "betrayer") }
end

function gold_reward(name, amount)
    return { name = name, give = function(state, cfg, info, super)
        info.gold = amount * (super and 2 or 1)
        change_gold(state, info.gold, name)
    end }
end

function special_rewards(cfg)
    return {
        gold_reward("gold", cfg.gold_roll),
        gold_reward("pack", cfg.gold_pack),
        { name = "heal", give = function(state, _, info, super)
            info.hp = heal(state, cfg, super and cfg.hp_max or cfg.heal_small, "heal")
        end },
        { name = "tokens", give = function(state, _, info, super)
            if super then
                state.rain = cfg.rain_turns
                info.turns = cfg.rain_turns
            else
                add_tokens(state, cfg, cfg.token_bonus, "tokens")
                info.tokens = cfg.token_bonus
            end
        end },
        { name = "complete", give = function(state, _, info, super)
            local share = super and cfg.complete_share_super or cfg.complete_share
            info.free = math.ceil(state.reel_count * share)
        end },
    }
end

function imposter_bite(state, cfg, face)
    local lost = lose_gold_share(state, cfg.imposter_gold, "imposter")
    local damage = math.ceil(cfg.hp_max * cfg.imposter_damage)
    local hurt = change_hp(state, -damage, "imposter")
    return { face = face, kind = "imposter", gold = -lost, hp = hurt }
end

function open_special(state, cfg, free)
    local sp = state.special
    local weights = sp.super and cfg.reward_weights_super or cfg.reward_weights
    if free then weights = { weights[1], weights[2], weights[3], weights[4] } end
    local face = pick(state, weights)
    local info
    if sp.imposter then
        info = free and { face = face, kind = "dodged" } or imposter_bite(state, cfg, face)
    else
        local reward = special_rewards(cfg)[face + 1]
        info = { face = face, kind = reward.name }
        reward.give(state, cfg, info, sp.super)
        info.betrayed = betray(state, cfg)
    end
    info.cleansed = sp.super and cleanse(state, cfg.cleanse_super) or 0
    info.super = sp.super
    return info
end

function free_solve(state, cfg, want)
    local solved = {}
    for _ = 1, want do
        if state.correct >= state.reel_count or state.hp <= 0 then break end
        local box = next_reel(state)
        local from = #state.events + 1
        local entry = { box = box + 1 }
        if state.special and state.special.reel == box then
            entry.kind = state.special.super and "super" or "special"
            entry.special = open_special(state, cfg, true)
            mark_done(state, box)
            use_special(state)
        else
            local kind = state.kinds[key(box)]
            local hostile = kind == "boss" or kind == "debuff"
            if hostile then entry.kind = kind end
            mark_done(state, box)
            if not hostile then add_tokens(state, cfg, cfg.free_tokens, "free") end
        end
        spawn(state, cfg, state.imposter > 0)
        tag(state, from, box)
        solved[#solved + 1] = entry
    end
    return solved
end

function special_skip(state, cfg)
    local mult = state.special.super and 2 or 1
    local info = { gold = cfg.gold_skip * mult, tokens = 0 }
    change_gold(state, info.gold, "special_skip")
    if chance(state) < cfg.skip_token_chance then
        info.tokens = mult
        add_tokens(state, cfg, mult, "special_skip")
    end
    return info
end

function use_special(state)
    local sp = state.special
    state.kinds[key(sp.reel)] = sp.imposter and "used_imposter" or sp.super and "used_super" or "used_special"
    state.special = nil
end

function damage_effect(name, damage, tokens)
    return { name = name, apply = function(state, _, info)
        info.hp = change_hp(state, -damage, name)
        if tokens then info.tokens = -lose_tokens(state, tokens, name) end
    end }
end

function thief_effect()
    return { name = "coin_thief", apply = function(state, cfg, info)
        info.gold = -lose_gold_share(state, cfg.thief_share, "coin_thief")
        info.tokens = -lose_tokens(state, cfg.thief_tokens, "coin_thief")
    end }
end

function token_effect(name, tokens)
    return { name = name, apply = function(state, _, info)
        info.tokens = -lose_tokens(state, tokens, name)
    end }
end

function infect_effect(name, share)
    return { name = name, apply = function(state, cfg, info)
        info.boxes = infect(state, cfg, share, name)
    end }
end

function curse_effect(name, turns)
    return { name = name, apply = function(state, _, info)
        state[name] = turns
        info.turns = turns
    end }
end

function jackpot_effect()
    return { name = "win", apply = function(state, cfg, info)
        info.hp = heal(state, cfg, math.ceil(cfg.hp_max * cfg.win_heal), "win")
        info.tokens = cfg.win_tokens
        add_tokens(state, cfg, cfg.win_tokens, "win")
    end }
end

function drum_effects(cfg, kind)
    if kind == "boss" then
        local damage = math.ceil(cfg.hp_max * cfg.boss_damage)
        return {
            damage_effect("red_sword", damage),
            damage_effect("card_collector", damage, cfg.collector_tokens),
            curse_effect("haunted", cfg.haunted_turns),
            { name = "zombie", apply = function(state, c, info) info.boxes = revive(state, c, "zombie") end },
            curse_effect("imposter", cfg.imposter_turns),
            curse_effect("betrayer", cfg.betrayer_turns),
        }
    end
    return {
        damage_effect("sword", cfg.sword_damage),
        thief_effect(),
        token_effect("card_lock", cfg.lock_tokens),
        infect_effect("skull", cfg.skull_share),
        curse_effect("poison", cfg.poison_turns),
    }
end

function apply_effect(state, cfg, kind)
    local drum = drum_effects(cfg, kind)
    local win = kind == "boss" and cfg.boss_win_chance or cfg.win_chance
    -- the jackpot faces sit between the effect faces (the drum textures follow the same layout)
    local faces = kind == "boss" and { effect = { 0, 1, 3, 4, 5, 7 }, jackpot = { 2, 6 } }
        or { effect = { 0, 2, 3, 5, 7 }, jackpot = { 1, 4, 6 } }
    local face, effect
    if chance(state) < win then
        face = faces.jackpot[rand(state, 1, #faces.jackpot)]
        effect = jackpot_effect()
    else
        local pick = rand(state, 1, #drum)
        face = faces.effect[pick]
        effect = drum[pick]
    end
    local info = { face = face, effect = effect.name }
    effect.apply(state, cfg, info)
    if effect.name == "win" then
        change_gold(state, (kind == "boss" and cfg.gold_boss or cfg.gold_debuff) * cfg.win_gold, effect.name)
    end
    return info
end

function cleanse(state, n)
    local cut = math.min(n, state.poison)
    state.poison = state.poison - cut
    local more = math.min(n - cut, state.haunted)
    state.haunted = state.haunted - more
    local last = math.min(n - cut - more, state.imposter)
    state.imposter = state.imposter - last
    local rest = math.min(n - cut - more - last, state.betrayer)
    state.betrayer = state.betrayer - rest
    local cleared = cut + more + last + rest
    record(state, "cleanse", cleared, "cleanse")
    return cleared
end

function sync_item(code, change, out, field)
    if change == 0 then return end
    local def, err = game.get_item_def_by_code(code)
    if not err then
        if change > 0 then err = game.grant_item(def.id, change)
        else err = game.deduct_item(def.id, -change) end
    end
    if err then
        game.log(code .. " inventory sync failed: " .. tostring(err))
        out[field] = tostring(err)
    end
end

function save(sid, state, cfg, tokens_before, gold_before, out)
    local events = state.events
    state.events = nil
    local err = game.battle_session_update(sid, state)
    if err then out.error = "Cannot save session: " .. tostring(err); return false end
    sync_item(cfg.token_code, state.tokens - tokens_before, out, "inventory_error")
    sync_item(cfg.gold_code, math.max(0, state.gold) - math.max(0, gold_before), out, "gold_inventory_error")
    if events and #events > 0 then out.events = events end
    return true
end

function describe(state, cfg, out)
    out.level       = state.level
    out.reel_count  = state.reel_count
    out.target      = state.target
    out.hp          = state.hp
    out.hp_max      = cfg.hp_max
    out.tokens      = state.tokens
    out.token_cap   = cfg.token_cap
    out.gold        = state.gold
    out.shop_price  = shop_price(state)
    out.shop_rerolls = state.shop_rerolls or 0
    out.bounce_reel = state.bounce_reel or -1
    out.poison      = state.poison
    out.rain        = state.rain
    out.haunted     = state.haunted
    out.imposter    = state.imposter
    out.betrayer    = state.betrayer
    out.last_miss   = state.last_miss
    out.done        = state.done
    out.kinds       = {}
    for k, v in pairs(state.kinds or {}) do out.kinds[k] = v end
    if state.special then out.kinds[key(state.special.reel)] = state.special.super and "super" or "special" end
    out.debug       = cfg.debug == true
    out.god         = {
        hit    = god(state, cfg, "hit"),
        bounce = god(state, cfg, "bounce"),
        health = god(state, cfg, "health"),
        tokens = god(state, cfg, "tokens"),
        special_rate = god_value(state, cfg, "special_rate", cfg.special_chance),
        super_chance = god_value(state, cfg, "super_chance", cfg.super_chance)
    }
end
