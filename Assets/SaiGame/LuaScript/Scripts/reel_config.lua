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
        bag           = 8,     -- off-cue stops: every bag of this many draws...
        bag_hits      = 2,     -- ...holds exactly this many wins
        cue_chance    = 0.15,  -- how often a try gets a shake at all
        cue_min       = 1.2,   -- the box shakes this many seconds after its timer starts, at the earliest
        cue_max       = 4.5,   -- ...and at the latest
        cue_window    = 0.3,   -- how long the shake is shown
        cue_grace     = 0.2,   -- extra time accepted after the shake ends
        tolerance     = 1.5    -- seconds the client clock may differ from the server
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

-- keeps the endless switches topped up
function apply_god(state, cfg)
    if god(state, cfg, "health") then state.hp = cfg.hp_max end
    if god(state, cfg, "tokens") then state.tokens = cfg.token_cap end
end

-- when the next shake happens, counted from state.last_stop; -1 means no shake this try
function new_cue(state, cfg)
    if god(state, cfg, "cue") or chance(state) < cfg.cue_chance then
        state.cue_at = cfg.cue_min + chance(state) * (cfg.cue_max - cfg.cue_min)
    else
        state.cue_at = -1
    end
end

-- fills in fields that older sessions do not have yet
function prepare(state, cfg, now)
    state.seed = state.seed or (now % 1000003)
    state.rng  = state.rng or 0
    state.done = state.done or {}
    if type(state.correct) ~= "number" then state.correct = 0 end
    if type(state.hp) ~= "number" then state.hp = cfg.hp_max end
    if type(state.tokens) ~= "number" then state.tokens = 0 end
    if type(state.cue_at) ~= "number" then new_cue(state, cfg) end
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

function key(n)
    return string.format("%.0f", n)
end

function next_reel(state)
    local n = 0
    while state.done[key(n)] do n = n + 1 end
    return n
end

function go_to_level(state, level, cfg)
    state.level      = level
    state.reel_count = 2 * level
    state.target     = new_target(state)
    state.done, state.correct = {}, 0
    state.last_miss  = nil
end

-- the fields every reel script sends back
function describe(state, cfg, out)
    out.level      = state.level
    out.reel_count = state.reel_count
    out.target     = state.target
    out.hp         = state.hp
    out.hp_max     = cfg.hp_max
    out.tokens     = state.tokens
    out.token_cap  = cfg.token_cap
    out.cue_at     = state.cue_at
    out.cue_window = cfg.cue_window
    out.last_miss  = state.last_miss
    out.debug      = cfg.debug == true
    out.god        = {
        hit    = god(state, cfg, "hit"),
        cue    = god(state, cfg, "cue"),
        health = god(state, cfg, "health"),
        tokens = god(state, cfg, "tokens")
    }
end
