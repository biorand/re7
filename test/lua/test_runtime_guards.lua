return function()
    local previous_sdk, previous_thread, previous_clock = sdk, thread, os.clock
    local types = {}
    sdk = {
        PreHookResult = { SKIP_ORIGINAL = 1 },
        find_type_definition = function(name) return types[name] end,
        to_int64 = function(value) return value end,
        to_ptr = function(value) return value end,
    }
    local storage = {}
    thread = { get_hook_storage = function() return storage end }

    local Context = require("BioRand7/context")
    local Game = require("BioRand7/game")
    local errors, infos = {}, {}
    local context = setmetatable({
        features = {}, failed = {},
        log = {
            error = function(_, message) errors[#errors + 1] = message end,
            info = function(_, message) infos[#infos + 1] = message end,
        },
    }, Context)

    local resets = {}
    context:add("broken", {
        install = function() error("renamed method") end,
        reset = function() resets[#resets + 1] = "broken" end,
        on_config_changed = function() error("A failed feature must not be reconfigured") end,
    })
    context:add("throwing_reset", {
        install = function() end,
        reset = function() error("stale object") end,
        on_config_changed = function() error("bad config") end,
    })
    local reconfigured = 0
    context:add("healthy", {
        install = function() end,
        reset = function(_, reason) resets[#resets + 1] = "healthy:" .. reason end,
        on_config_changed = function() reconfigured = reconfigured + 1 end,
    })
    assert(#errors == 1 and errors[1]:find("broken install failed", 1, true) and errors[1]:find("renamed method", 1, true))
    assert(#infos == 2, "The features after a failed one must still load")
    assert(not context:usable("broken") and context:usable("healthy") and not context:usable("absent"))

    context:reset("load")
    table.sort(resets)
    assert(#resets == 2 and resets[1] == "broken" and resets[2] == "healthy:load",
        "One failing reset must not stop the others")
    assert(#errors == 2 and errors[2]:find("throwing_reset reset failed", 1, true))

    context.config = { reload = function() end, get = function(_, _, default) return default end }
    context:reload_config()
    assert(reconfigured == 1 and #errors == 3 and errors[3]:find("throwing_reset config reload failed", 1, true))

    local game = Game.new()
    local ok, message = pcall(game.method, game, "app.Gone", "update()")
    assert(not ok and message == "Missing game type app.Gone", message)
    types["app.Here"] = { get_method = function() end, get_field = function() end }
    ok, message = pcall(game.method, game, "app.Here", "update()")
    assert(not ok and message == "Missing game method app.Here.update()", message)
    ok, message = pcall(game.field, game, "app.Here", "Value")
    assert(not ok and message == "Missing game field app.Here.Value", message)
    assert(game:enemy_identity(nil) == nil)

    local hooks, settings, now = {}, {}, 100
    os.clock = function() return now end
    local difficulty = 2
    local feature_context = {
        game = {
            hook = function(_, type_name, signature, before, after)
                hooks[type_name .. ":" .. signature] = { before = before, after = after }
            end,
            object = function(_, value) return value end,
            difficulty = function() return difficulty end,
            singleton = function() return nil end,
            address = function(_, value) return value end,
            component = function() return nil end,
        },
        config = { get = function(_, key, default)
            if settings[key] == nil then return default end
            return settings[key]
        end },
        log = { warn = function() end, info = function() end },
        features = {},
    }

    local MadhouseSaves = require("BioRand7/madhouse_saves")
    local madhouse = MadhouseSaves.new(feature_context)
    madhouse:install()
    local flag_reads = 0
    local save_manager = { call = function(_, name)
        assert(name == "get_IsNowSaveHardSelectDispGUI")
        flag_reads = flag_reads + 1
        return false
    end }
    local key_menu = {}
    hooks["app.MenuManager:openSelectItemMenu"].after(key_menu)
    assert(madhouse.pending_menu == key_menu)
    now = 105
    hooks["app.SaveDataManager:doUpdate()"].before({ 0, save_manager })
    assert(flag_reads == 1 and madhouse.pending_menu == key_menu, "A fresh menu is still checked")
    now = 111
    hooks["app.SaveDataManager:doLateUpdate()"].before({ 0, save_manager })
    assert(madhouse.pending_menu == nil, "A menu that never became a save prompt must be dropped")
    for _ = 1, 30 do hooks["app.SaveDataManager:doUpdate()"].before({ 0, save_manager }) end
    assert(flag_reads == 1, "A dropped menu must cost nothing per frame")

    local EnemyDrops = require("BioRand7/enemy_drops")
    local drops = EnemyDrops.new(feature_context)
    feature_context.features.static_mia = {
        suppress = function() error("An enemy without a game object must not reach suppression") end,
        is_killed = function() return false end,
        begin_death = function() end,
        finish_death = function() end,
        is_static = function() return false end,
    }
    drops:install()
    local orphan = { call = function(_, name) assert(name == "get_GameObject") end }
    assert(hooks["app.EnemyActionController:spawn(app.EnemySpawnInfo, app.EnemySpawnInfoOptionBase)"]
        .before({ 0, orphan }) == nil)
    assert(hooks["app.EnemyActionController:forgetDie()"].before({ 0, orphan }) == nil)
    hooks["app.EnemyActionController:finishDead(System.Boolean, System.Boolean)"].before({ 0, nil })
    hooks["app.EnemyActionController:finishDead(System.Boolean, System.Boolean)"].before({ 0, orphan })
    hooks["app.EnemyDamageController:doDie(app.DamageController.DamageRecord)"].before({ 0, nil })
    settings["enemy-drop-ammo-min"], settings["enemy-drop-ammo-max"] = 1, 1
    local fixed_rng = { int = function(_, minimum) return minimum end }
    assert(drops:stack_amount("HandgunBullet", fixed_rng) == 30, "A missing GameManager means no difficulty scaling")
    settings["enemy-drop-ratio-handgunbullet"] = 1
    assert(#drops:candidates(fixed_rng, false) == 1, "A missing flow manager must not filter or throw")

    local ReloadSpeed = require("BioRand7/reload_speed")
    settings["weapon-mod-reload-speed"] = true
    settings["weapon-reload-speed-multiplier-handgun-g17"] = 2
    local reload = ReloadSpeed.new(feature_context)
    feature_context.game.static_field = function() return 7 end
    local fields = {
        CurrentWeaponID = 7,
        PlayerReloadSpeedRateTable = { call = function(_, _, level) assert(level == 0); return 1 end },
        MotionManager = { call = function() end },
    }
    reload:apply({
        get_field = function(_, name) return fields[name] end,
        set_field = function(_, name, value) fields[name] = value end,
    })
    assert(fields.ReloadSpeedRate == 2, "A missing stabilizer level counts as none")

    local Em8000KneeDown = require("BioRand7/em8000_knee_down")
    assert(Em8000KneeDown.new(feature_context):should_force(nil, { get_field = function() return 2 end }, 6) == false)

    local Static = require("BioRand7/spawn_group_static")
    local static = Static.new(feature_context)
    static:install()
    storage.biorand_group_saves = nil
    local save_data = {}
    assert(hooks["app.OtherObjectSave:getOtherObjectSaveData()"].after(save_data) == save_data,
        "A post-hook whose pre-hook did not run must return the native value")

    sdk, thread, os.clock = previous_sdk, previous_thread, previous_clock
end
