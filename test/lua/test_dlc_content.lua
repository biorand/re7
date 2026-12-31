return function()
    local DlcContent = require("BioRand7/dlc_content")
    local base_game_only, mounted, accepted, mounts, warnings = false, false, true, 0, 0
    local methods = {
        get_DownloadableContentMounted = function() return mounted end,
        beginMountDownloadableContent = function()
            mounts = mounts + 1
            return accepted
        end,
    }
    sdk = {
        find_type_definition = function(name)
            assert(name == "via.storage.StorageService", name)
            return { get_method = function(_, method) return { call = methods[method] } end }
        end,
    }
    local feature = DlcContent.new({
        config = { get = function(_, key) if key == "base-game-only" then return base_game_only end end },
        log = { warn = function() warnings = warnings + 1 end },
    })
    base_game_only = true
    feature:install()
    assert(mounts == 0, "Base Game Only never opens the DLC files")
    base_game_only = false
    feature:install()
    assert(mounts == 1 and warnings == 0, "The DLC files are opened before the game loads its scenes")
    accepted = false
    feature:install()
    assert(warnings == 1, "A refusal is reported")
    mounted = true
    feature:install()
    assert(mounts == 2, "Open DLC files are left alone")
end
