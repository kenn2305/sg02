-- reel_config (library): every tunable rule of the reel game lives here.
-- Edit settings() on the dashboard to rebalance without a new build.

function settings()
    return {
        -- RELEASE: set to false. While true, any signed-in player can use God mode
        -- (reel_debug and reel_set_level) to change their own run.
        debug         = true,

        hp_max        = 100,   -- full health
        miss_damage   = 5,     -- health lost on a miss
        clear_heal    = 30,    -- health back when a level is cleared
        token_code    = "insurance_token",
        token_cap     = 8,     -- tokens for a full bar
        token_on_miss = 0.25,  -- chance of a token on a miss (a hit always gives one)
        skip_heal     = 50,    -- health back when a full bar skips a box
        bag           = 8,     -- normal stops: every bag of this many draws...
        bag_hits      = 2,     -- ...holds exactly this many wins

        bounce_chance = 0.10,  -- after a stop, the chance that the box in play bounces (its roll always hits)

        -- box kinds
        debuff_from   = 3,     -- Debuff boxes start at this level
        debuff_share  = 0.14,  -- share of a level's boxes that are Debuff boxes (at least one)
        boss_every    = 5,     -- every box whose number is a multiple of this is a Boss box
        special_start = 0.20,  -- chance after a stop that a Special box drops
        special_step  = 0.01,  -- the chance falls this much each time a Special is rolled
        special_floor = 0.01,  -- ...but never below this
        special_reach = 2,     -- a Special drops on a box this close to the one in play (both sides)
        super_chance  = 0.05,  -- share of the Special drops that are Super Specials
        special_on_debuff = 0.10, -- chance that Debuff boxes are allowed as a landing spot for a Special (never Boss boxes)

        -- gold (a currency item on the server, see gold_code; the run keeps the exact figure, which may go below 0)
        gold_code     = "gold_coin",
        gold_roll     = 20,    -- Special reward "gold" (Super pays double)
        gold_pack     = 15,    -- stand-in for a card pack until cards exist (Super pays double)
        gold_skip     = 10,    -- gold for skipping a Special (Super pays double)
        gold_surplus  = 5,     -- gold for each token that does not fit in the bar
        gold_debuff   = 5,     -- gold for rolling a Debuff box
        gold_boss     = 20,    -- gold for rolling a Boss box

        -- Special rewards, in the order of the faces on the drum: gold, pack, heal, tokens, complete boxes
        reward_weights       = { 35, 25, 20, 15, 5 },
        reward_weights_super = { 30, 30, 25, 10, 5 },
        heal_small    = 25,
        token_bonus   = 2,     -- tokens for the "tokens" reward and for skipping a Special (a Super gives double)
        skip_token_chance = 0.25,
        rain_turns    = 10,    -- Super: this many stops give a token whether they hit or not
        complete_share       = 0.10,
        complete_share_super = 0.20,

        -- Debuff and Boss effects
        sword_damage  = 20,
        thief_share   = 0.10,  -- share of the gold Coin Thief steals
        skull_share   = 0.02,  -- share of the remaining boxes Skull turns into Debuff boxes (rounded up)
        poison_turns  = 10,
        poison_cost   = 2,     -- gold lost on each reroll while poisoned
        cleanse_bounce = 1,    -- stops of Poison removed when a bouncing box is rolled
        cleanse_super  = 3,    -- ... when a Super Special is rolled
        boss_damage   = 0.30,  -- share of full health Red Sword takes
        haunt_chance  = 0.30,  -- Haunted: chance that a Boss or Debuff box has to be rolled once more
        haunted_turns = 10     -- stops Haunted lasts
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

-- weighted draw, returns a face number counted from 0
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

function new_target(state)
    if state.target == nil then
        return rand(state, 0, 7)
    end
    return (state.target + rand(state, 1, 7)) % 8
end

-- a God mode switch, only honoured while debug is on
function god(state, cfg, name)
    return cfg.debug == true and type(state.god) == "table" and state.god[name] == true
end

-- a God mode number (a slider), only honoured while debug is on; `default` otherwise
function god_value(state, cfg, name, default)
    if cfg.debug == true and type(state.god) == "table" and type(state.god[name]) == "number" then return state.god[name] end
    return default
end

-- keeps the endless switches topped up
function apply_god(state, cfg)
    if god(state, cfg, "health") then state.hp = cfg.hp_max end
    if god(state, cfg, "tokens") then state.tokens = cfg.token_cap end
end

function key(n)
    return string.format("%.0f", n)
end

function next_reel(state)
    local n = 0
    while state.done[key(n)] do n = n + 1 end
    return n
end

-- fills in fields that older sessions do not have yet
function prepare(state, cfg, now)
    state.seed = state.seed or (now % 1000003)
    state.rng  = state.rng or 0
    state.done = state.done or {}
    if type(state.correct) ~= "number" then state.correct = 0 end
    if type(state.hp) ~= "number" then state.hp = cfg.hp_max end
    if type(state.tokens) ~= "number" then state.tokens = 0 end
    if type(state.gold) ~= "number" then state.gold = 0 end
    if type(state.haunt_done) ~= "table" then state.haunt_done = {} end
    if type(state.poison) ~= "number" then state.poison = 0 end
    if type(state.rain) ~= "number" then state.rain = 0 end
    if type(state.haunted) ~= "number" then state.haunted = state.haunted == true and cfg.haunted_turns or 0 end
    if type(state.kinds) ~= "table" and state.level and state.reel_count then build_kinds(state, cfg) end
end

-- draw without putting back: a losing streak is bounded
function lucky(state, cfg)
    if (state.bag_left or 0) <= 0 then
        state.bag_left, state.bag_hits = cfg.bag, cfg.bag_hits
    end
    local win = rand(state, 1, state.bag_left) <= state.bag_hits
    state.bag_left = state.bag_left - 1
    if win then state.bag_hits = state.bag_hits - 1 end
    return win
end

-- ---------------------------------------------------------------- inventory

-- mirrors a change of a counter into the player's inventory (the item must exist on the server)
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

-- tokens and gold; the inventory holds no debt, so a negative run balance counts as 0 there
function sync_run_items(state, cfg, tokens_before, gold_before, out)
    sync_item(cfg.token_code, state.tokens - tokens_before, out, "inventory_error")
    sync_item(cfg.gold_code, math.max(0, state.gold) - math.max(0, gold_before), out, "gold_inventory_error")
end

-- ---------------------------------------------------------------- box kinds

-- the boxes the player can see around the one in play
function window(state, cfg)
    local first = next_reel(state)
    return math.max(0, first - cfg.special_reach), math.min(state.reel_count - 1, first + cfg.special_reach)
end

-- a Special drops on one of the visible boxes, done or not; never on a Boss box, and only rarely on a Debuff box
function place_special(state, cfg, super, avoid)
    local lo, hi = window(state, cfg)
    local on_debuff = chance(state) < cfg.special_on_debuff
    local pool = {}
    for i = lo, hi do
        local kind = state.kinds[key(i)]
        if i ~= state.bounce_reel and i ~= avoid and (kind == nil or (kind == "debuff" and on_debuff)) then pool[#pool + 1] = i end   -- never on the bouncing box
    end
    if #pool == 0 then return false end
    state.special = { reel = pool[rand(state, 1, #pool)], super = super == true }
    return true
end

-- Debuff and Boss boxes are fixed for the whole level; a Special on hold moves to the new level
function build_kinds(state, cfg)
    local n = state.reel_count
    local held = state.special
    state.kinds, state.special = {}, nil
    -- every box whose number (1-based) is a multiple of boss_every is a Boss; short levels may have none
    for i = 0, n - 1 do
        if (i + 1) % cfg.boss_every == 0 then state.kinds[key(i)] = "boss" end
    end
    if state.level >= cfg.debuff_from then
        local want = math.max(1, math.ceil(n * cfg.debuff_share))
        local pool = {}
        for i = 0, n - 1 do if state.kinds[key(i)] ~= "boss" then pool[#pool + 1] = i end end
        for _ = 1, math.min(want, #pool) do
            local at = rand(state, 1, #pool)
            state.kinds[key(pool[at])] = "debuff"
            table.remove(pool, at)
        end
    end
    if held then place_special(state, cfg, held.super) end
end

-- boxes in a level: 2 per level up to level 5, then it grows slowly (10 at level 5, 14 at 10, 18 at 20, 22 at 40)
function reels_for(level)
    if level <= 5 then return 2 * level end
    return 10 + math.floor(4 * math.log(level / 5) / math.log(2) + 0.5)
end

function go_to_level(state, level, cfg)
    state.level      = level
    state.reel_count = reels_for(level)
    state.target     = new_target(state)
    state.done, state.correct = {}, 0
    state.last_miss  = nil
    state.bounce_reel = nil
    state.haunt_done = {}      -- Poison, Rain and Haunted carry over to the next level
    build_kinds(state, cfg)
end

-- losing a run costs everything: gold, tokens, effects and the Special chance
function lose_run(state, cfg)
    state.hp, state.tokens, state.gold = cfg.hp_max, 0, 0
    state.poison, state.rain, state.haunted = 0, 0, 0
    state.special, state.special_rate = nil, nil
    go_to_level(state, 1, cfg)
end

-- ---------------------------------------------------------------- bounce and Special

-- the box in play bounces for good until it is rolled: its roll always hits
function roll_bounce(state, cfg)
    local first = next_reel(state)
    if state.bounce_reel ~= first then state.bounce_reel = nil end
    local kind = state.kinds[key(first)]
    if kind == "boss" or kind == "debuff" or (state.special and state.special.reel == first) then
        state.bounce_reel = nil; return      -- Boss, Debuff and Special boxes never bounce
    end
    if first < state.reel_count and state.bounce_reel == nil
       and (god(state, cfg, "bounce") or chance(state) < cfg.bounce_chance) then
        state.bounce_reel = first
    end
end

-- takes up to n stops off the running turn-based debuffs (Poison first, then Haunted); returns how many went
function cleanse(state, n)
    local cut = math.min(n, state.poison)
    state.poison = state.poison - cut
    local more = math.min(n - cut, state.haunted)
    state.haunted = state.haunted - more
    return cut + more
end

-- after a stop: maybe a Special box drops, one at a time; super_chance of the drops are Super Specials
-- `stopped` is the box that was just stopped: a Special never drops on it
function maybe_special(state, cfg, stopped)
    if state.special ~= nil then return end
    local rate = god_value(state, cfg, "special_rate", math.max(cfg.special_floor, state.special_rate or cfg.special_start))
    if chance(state) < rate then
        place_special(state, cfg, chance(state) < god_value(state, cfg, "super_chance", cfg.super_chance), stopped)
    end
end

-- solves up to `want` random unfinished boxes at once (any kind, never the Special being rolled); returns them in box order
function give_boxes(state, want)
    local pool = {}
    for i = 0, state.reel_count - 1 do
        if not state.done[key(i)] and i ~= state.special.reel then pool[#pool + 1] = i end
    end
    local picked = {}
    for _ = 1, math.min(want, #pool) do
        picked[#picked + 1] = table.remove(pool, rand(state, 1, #pool))
    end
    table.sort(picked)
    local solved = {}
    for _, i in ipairs(picked) do
        state.done[key(i)] = true
        state.correct = state.correct + 1
        if state.last_miss == i then state.last_miss = nil end
        if state.bounce_reel == i then state.bounce_reel = nil end
        solved[#solved + 1] = { box = i + 1, kind = state.kinds[key(i)] }   -- no effect and no gold for a Boss or Debuff box
    end
    return solved
end

function add_tokens(state, cfg, n)
    local used = math.min(cfg.token_cap - state.tokens, n)
    state.tokens = state.tokens + used
    state.gold = state.gold + (n - used) * cfg.gold_surplus
end

-- rolls the Special box: returns the face it lands on and what it paid
function special_roll(state, cfg)
    local sp = state.special
    local face = pick(state, sp.super and cfg.reward_weights_super or cfg.reward_weights)
    local mult = sp.super and 2 or 1
    local info = { face = face, kind = ({ "gold", "pack", "heal", "tokens", "complete" })[face + 1] }
    if face == 0 then
        info.gold = cfg.gold_roll * mult
    elseif face == 1 then
        info.gold = cfg.gold_pack * mult      -- shortcut: cards do not exist yet, a pack pays gold; replace in the card update
    elseif face == 2 then
        local before = state.hp
        state.hp = sp.super and cfg.hp_max or math.min(cfg.hp_max, state.hp + cfg.heal_small)
        info.hp = state.hp - before
    elseif face == 3 then
        if sp.super then
            state.rain = cfg.rain_turns
            info.turns = cfg.rain_turns
        else
            add_tokens(state, cfg, cfg.token_bonus)
            info.tokens = cfg.token_bonus
        end
    else
        local share = sp.super and cfg.complete_share_super or cfg.complete_share
        info.solved = give_boxes(state, math.ceil(state.reel_count * share))
    end
    if info.gold then state.gold = state.gold + info.gold end
    return info
end

-- skips the Special box: a little gold and maybe a token
function special_skip(state, cfg)
    local mult = state.special.super and 2 or 1
    local info = { gold = cfg.gold_skip * mult, tokens = 0 }
    state.gold = state.gold + info.gold
    if chance(state) < cfg.skip_token_chance then
        info.tokens = mult
        add_tokens(state, cfg, mult)
    end
    return info
end

-- ---------------------------------------------------------------- Debuff and Boss boxes

-- Skull: some of the remaining boxes turn into Debuff boxes
function skull(state, cfg)
    local pool, first = {}, next_reel(state)
    for i = first + 1, state.reel_count - 1 do
        local k = key(i)
        if not state.done[k] and state.kinds[k] == nil
           and not (state.special and state.special.reel == i) then pool[#pool + 1] = k end
    end
    local want = math.ceil((state.reel_count - first - 1) * cfg.skull_share)
    local turned = 0
    for _ = 1, math.min(want, #pool) do
        local at = rand(state, 1, #pool)
        state.kinds[pool[at]] = "debuff"
        table.remove(pool, at)
        turned = turned + 1
    end
    return turned
end

-- rolls a Debuff or Boss box: the drum picks the effect. Returns the face and what happened.
function apply_effect(state, cfg, kind)
    -- faces of the drums (a library may only define functions, so these are not top-level)
    local list = kind == "boss" and { "red_sword", "card_collector", "haunted" }
        or { "sword", "coin_thief", "card_lock", "skull", "poison" }
    local face = rand(state, 1, #list) - 1
    local name = list[face + 1]
    local info = { face = face, effect = name }
    if name == "sword" then
        state.hp = state.hp - cfg.sword_damage
        info.hp = -cfg.sword_damage
    elseif name == "coin_thief" then
        local take = state.gold > 0 and math.floor(state.gold * cfg.thief_share) or 0
        state.gold = state.gold - take
        info.gold = -take
    elseif name == "skull" then
        info.boxes = skull(state, cfg)
    elseif name == "poison" then
        state.poison = cfg.poison_turns
        info.turns = cfg.poison_turns
    elseif name == "red_sword" or name == "card_collector" then
        -- shortcut: with no cards yet, Card Collector hits like Red Sword (the rule for an empty hand)
        local dmg = math.ceil(cfg.hp_max * cfg.boss_damage)
        state.hp = state.hp - dmg
        info.hp = -dmg
    elseif name == "haunted" then
        state.haunted = cfg.haunted_turns
        info.turns = cfg.haunted_turns
    end
    info.paid = kind == "boss" and cfg.gold_boss or cfg.gold_debuff
    state.gold = state.gold + info.paid
    return info
end

-- the fields every reel script sends back
function describe(state, cfg, out)
    out.level       = state.level
    out.reel_count  = state.reel_count
    out.target      = state.target
    out.hp          = state.hp
    out.hp_max      = cfg.hp_max
    out.tokens      = state.tokens
    out.token_cap   = cfg.token_cap
    out.gold        = state.gold
    out.bounce_reel = state.bounce_reel or -1
    out.poison      = state.poison
    out.rain        = state.rain
    out.haunted     = state.haunted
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
        special_rate = god_value(state, cfg, "special_rate", math.max(cfg.special_floor, state.special_rate or cfg.special_start)),
        super_chance = god_value(state, cfg, "super_chance", cfg.super_chance)
    }
end
