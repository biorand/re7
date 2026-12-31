return function()
    local DlcEnemies = require("BioRand7/dlc_enemies")
    local now, player = 0, {}
    local values = { ["dlc-campaign-enemies"] = true, ["base-game-only"] = false }
    local singletons, lines = {}, {}
    local hooks = {}
    local contacts, storage = 0, {}
    local function scratch()
        return { call = function(_, method) if method == "get_NumContactPoints" then return contacts end end }
    end
    sdk = {
        PreHookResult = { SKIP_ORIGINAL = "skip" },
        to_ptr = function(value) return value end,
        create_instance = scratch,
    }
    thread = { get_hook_storage = function() return storage end }
    Vector3f = { new = function(x, y, z) return { x = x, y = y, z = z } end }
    local function standing_at(x)
        return { call = function() return { call = function() return { x = x, y = 0, z = 0 } end } end }
    end
    local rusher = { call = function() return { call = function() return standing_at(5) end } end }
    os.clock = function() return now end
    local feature = DlcEnemies.new({
        config = { get = function(_, key, default)
            if values[key] == nil then return default end
            return values[key]
        end },
        game = {
            player = function() return player end,
            object = function(_, pointer) return pointer end,
            component = function(_, object) return object end,
            static_field = function(_, _, name) return name == "SpawnOffsetYFromWaterSurface" and -0.5 or 0 end,
            method = function() return { call = function() end } end,
            singleton = function(_, name) return singletons[name] end,
            hook = function(_, kind, method, before, after)
                assert(hooks[kind .. "." .. method] == nil, "A hook must be installed once")
                hooks[kind .. "." .. method] = { before = before, after = after }
            end,
        },
        log = {
            info = function(_, message) lines[#lines + 1] = "info " .. message end,
            warn = function(_, message) lines[#lines + 1] = "warn " .. message end,
        },
    })
    values["dlc-campaign-enemies"] = false
    feature:install()
    assert(next(hooks) == nil, "A seed without DLC enemies hooks nothing")
    values["dlc-campaign-enemies"] = true
    feature:install()
    feature:install()
    local game_rank = hooks["app.CH8GameRankManager.getGameRank()"]
    local battle_rank = hooks["app.CH8BattleRankManager.get_rankParameter()"]
    assert(game_rank.before() == "skip", "The Not a Hero rank lookup throws in the campaign")
    assert(game_rank.after("native") == 0, "No campaign rank yet")
    assert(battle_rank.after("native") == "native", "No campaign rank parameter yet")
    local parameter = {}
    singletons["app.GameManager"] = { call = function() return 6 end }
    singletons["app.BattleRankManager"] = { call = function() return parameter end }
    assert(game_rank.after("native") == 6 and battle_rank.after("native") == parameter)
    local kneel = hooks["app.CH8Em4400.Action.CH8Kneel.request(app.ActionCode)"]
    assert(kneel.before() == "skip" and kneel.after("native") == 0, "Mama Mold never opens a finisher window Ethan cannot use")
    local rush = hooks["app.CH8Em4400.Action.CH8Rush.request(app.ActionCode)"]
    singletons["app.Collision.CollisionSystem"] = { call = function() return {} end }
    player = standing_at(0)
    assert(rush.before({ nil, rusher }) == nil and rush.after("native") == "native", "Mama Mold charges down a clear line")
    contacts = 1
    assert(rush.before({ nil, rusher }) == "skip" and rush.after("native") == 0, "Mama Mold never charges at a wall")
    assert(rush.after("native") == "native", "A refusal covers one request")
    singletons["app.Collision.CollisionSystem"] = nil
    assert(rush.before({ nil, rusher }) == nil, "A failed sight check lets the charge through")
    player = {}
    singletons["app.CH8GameManager"] = {}
    assert(game_rank.before() == nil and battle_rank.before() == nil, "Not a Hero keeps its own rank")
    assert(rush.before({ nil, rusher }) == nil, "Not a Hero keeps its own charge")
    assert(kneel.before() == nil and kneel.after("native") == "native", "Not a Hero keeps the kneel")
    assert(game_rank.after("native") == "native" and battle_rank.after("native") == "native")
    singletons["app.CH8GameManager"], singletons["app.GameManager"], singletons["app.BattleRankManager"] = nil, nil, nil

    local crawler = hooks["app.CH8Em4450ActionController.setSpawnInfo(app.EnemySpawnInfo, app.EnemySpawnInfoOptionBase)"]
    local killed = {}
    local function spawn_info_under(sac)
        local parent = sac and { call = function() return sac end }
        local transform = { call = function() return parent end }
        return { call = function() return { call = function() return transform end } end }
    end
    local function sac(alias)
        local fields = { UnitAlias = alias, EnemyInstance = {} }
        return { fields = fields, add_ref = function(self) return self end, get_field = function(_, name) return fields[name] end }
    end
    singletons["app.EnemyGeneratorManager"] = { call = function(_, _, info) killed[#killed + 1] = info end }
    local nest, husk = sac("Em4460"), sac("Em4470")
    crawler.before({ nil, nil, spawn_info_under(nil) })
    crawler.before({ nil, nil, spawn_info_under(sac("Em4400")) })
    feature:clear_hatched_sacs()
    assert(#killed == 0, "A Little Crawler that came from no egg sac clears nothing")
    crawler.before({ nil, nil, spawn_info_under(nest) })
    crawler.before({ nil, nil, spawn_info_under(husk) })
    assert(#killed == 0, "A sac is cleared after its crawler is set up")
    husk.fields.EnemyInstance = nil
    feature:clear_hatched_sacs()
    assert(#killed == 1 and killed[1] == nest, "A hatched sac goes away, unless it is already gone")
    feature:clear_hatched_sacs()
    assert(#killed == 1, "A sac is cleared once")
    crawler.before({ nil, nil, spawn_info_under(nest) })
    feature:reset()
    feature:clear_hatched_sacs()
    assert(#killed == 1, "A new session forgets the sacs of the last one")
    singletons["app.CH8GameManager"] = {}
    crawler.before({ nil, nil, spawn_info_under(nest) })
    singletons["app.CH8GameManager"] = nil
    feature:clear_hatched_sacs()
    assert(#killed == 1, "Not a Hero keeps its own sacs")
    singletons["app.EnemyGeneratorManager"] = nil

    local leap = hooks["app.CH8Em4450ActionController.doUpdate()"]
    local battle, requested = { isAirAttackCollision = false }, {}
    local leaper = {
        get_field = function(_, name)
            assert(name == "battleCondition")
            return battle and {
                get_field = function(_, field) return battle[field] end,
                set_field = function(_, field, value) battle[field] = value end,
            }
        end,
        call = function(_, method)
            assert(method == "get_GameObject")
            return { call = function(_, request, id)
                assert(request == "addManualRequest")
                requested[#requested + 1] = id
            end }
        end,
    }
    leap.before({ nil, leaper })
    assert(#requested == 0, "A crawler that is not leaping strikes nothing")
    battle.isAirAttackCollision = true
    leap.before({ nil, leaper })
    assert(#requested == 1 and requested[1] == 2, "A leap turns its attack shape on")
    assert(battle.isAirAttackCollision == false, "The native update must not look for the Not a Hero player status")
    battle.isAirAttackCollision = true
    singletons["app.CH8GameManager"] = {}
    leap.before({ nil, leaper })
    singletons["app.CH8GameManager"] = nil
    assert(#requested == 1 and battle.isAirAttackCollision, "Not a Hero keeps its own leap")
    battle = nil
    leap.before({ nil, leaper })
    assert(#requested == 1, "A crawler without a battle state is left alone")

    local grab = hooks["app.CH8Em4450.Action.CH8Grapple.request(app.ActionCode)"]
    local bursts = {}
    local grabber = { call = function(_, method)
        assert(method == "get_myActionController")
        return { call = function(_, name, value) bursts[#bursts + 1] = name .. "=" .. tostring(value) end }
    end }
    assert(grab.before({ nil, grabber }) == "skip" and grab.after("native") == 0, "The grab needs the Not a Hero player")
    assert(table.concat(bursts, " ") == "clearAttackToGrapple=nil explosionSelf=true", "A crawler that lands bursts")
    singletons["app.CH8GameManager"] = {}
    assert(grab.before({ nil, grabber }) == nil and grab.after("native") == "native", "Not a Hero keeps the grab")
    assert(#bursts == 2)
    singletons["app.CH8GameManager"] = nil

    local spawn = hooks["app.CH9Em7500ActionController.setSpawnInfo(app.EnemySpawnInfo, app.EnemySpawnInfoOptionBase)"]
    local function component()
        local fields, owner = {}, 0
        return {
            fields = fields,
            add_ref = function(self) return self end,
            get_field = function(_, name) return fields[name] end,
            set_field = function(_, name, value) fields[name] = value end,
            read_qword = function() return 77 end,
            write_qword = function(_, _, value) owner = value end,
            owner = function() return owner end,
        }
    end
    local think = component()
    local alligator = { call = function() return { call = function() return think end } end }
    local spawn_info = { call = function() return standing_at(3) end }
    sdk.typeof = function(name) return name end
    sdk.create_instance = component
    spawn.before({ nil, alligator, spawn_info })
    assert(next(think.fields) == nil, "No End of Zoe board, no change")
    local water = component()
    singletons["app.AI.CH9AIWorldBlackBoard"] = water
    singletons["app.CH8GameManager"] = {}
    spawn.before({ nil, alligator, spawn_info })
    assert(water.fields.WaterHeight == nil, "The DLC keeps its own water")
    singletons["app.CH8GameManager"] = nil
    spawn.before({ nil, alligator, spawn_info })
    assert(water.fields.WaterHeight == 0.5, "The game takes the offset off the water height, which leaves the floor")
    local wading = think.fields["<PlayerStatus>k__BackingField"]
    local movement = wading.fields.PlayerMovement
    assert(movement.fields["<isInWaterArea>k__BackingField"] == true, "An alligator only hunts a wading player")
    assert(movement.owner() == 77, "A component without an owner reads as destroyed")
    spawn.before({ nil, alligator, spawn_info })
    assert(think.fields["<PlayerStatus>k__BackingField"] == wading, "One stand-in serves every alligator")
    singletons["app.AI.CH9AIWorldBlackBoard"] = nil

    local joe = {}
    sdk.create_instance = function(name)
        assert(name == "app.CH9PlayerStatus", name)
        return { add_ref = function() return joe end }
    end
    local board_fields = {}
    local board = {
        get_field = function(_, name) return board_fields[name] end,
        set_field = function(_, name, value) board_fields[name] = value end,
    }
    feature:supply_joe_status()
    singletons["app.AI.CH9AIWorldBlackBoard"] = board
    feature:supply_joe_status()
    assert(board_fields.LastestPlayerStatus == nil, "The board waits for a player")
    board_fields.LastestPlayer = {}
    singletons["app.CH8GameManager"] = {}
    feature:supply_joe_status()
    assert(board_fields.LastestPlayerStatus == nil, "Not a Hero keeps its own board")
    singletons["app.CH8GameManager"] = nil
    feature:supply_joe_status()
    assert(board_fields.LastestPlayerStatus == joe, "Swamp enemies read Joe's status, which Ethan lacks")
    local native = {}
    board_fields.LastestPlayerStatus = native
    feature:supply_joe_status()
    assert(board_fields.LastestPlayerStatus == native, "A native status is never replaced")
    singletons["app.AI.CH9AIWorldBlackBoard"] = nil
    sdk.create_instance = scratch

    values["dlc-campaign-enemies"] = false
    feature:update()
    assert(#lines == 0, "A seed without DLC enemies must stay silent")

    values["dlc-campaign-enemies"], values["base-game-only"] = true, true
    feature:update()
    assert(#lines == 0, "Base Game Only must switch the watch off")

    values["base-game-only"] = false
    player = nil
    feature:update()
    assert(#lines == 0, "Nothing is checked before a player exists")

    player = {}
    feature:update()
    assert(#lines == 0, "The check must wait for its interval")
    now = 2
    feature:update()
    assert(#lines == 4, "Every missing host must be reported")
    assert(lines[1] == "warn dlc_enemies: app.CH8GameRankManager is missing, DLC enemies will not act", lines[1])

    now = 4
    feature:update()
    assert(#lines == 4, "A state must be reported once")

    singletons["app.CH8GameRankManager"] = {}
    now = 6
    feature:update()
    assert(#lines == 5 and lines[5] == "info dlc_enemies: app.CH8GameRankManager is ready", lines[5])

    feature:reset()
    now = 6.5
    feature:update()
    assert(#lines == 9, "A new session must report every host again")
end
