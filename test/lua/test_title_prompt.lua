return function()
    local TitlePrompt = require("BioRand7/title_prompt")
    local Context = require("BioRand7/context")

    local enabled = false
    local hooks, hook_count = {}, 0
    local menus
    local submenu_opens = 0

    local function title_screen(open)
        local screen = { open = open, closing = false, closes = 0 }
        function screen:call(signature)
            if signature == "get_IsOpen" then return self.open end
            if signature == "get_RequestClose" then return self.closing end
            assert(signature == "close", signature)
            self.closes = self.closes + 1
            self.closing = true
        end
        return screen
    end

    local game = {
        singleton = function(_, name)
            assert(name == "app.MenuManager")
            return menus
        end,
        object = function(_, pointer) return pointer end,
        hook = function(_, type_name, signature, before)
            if type_name == "app.SaveDataManager" then return end
            assert(type_name == "app.TitleScreen" and signature == "onOpenUpdate")
            hook_count = hook_count + 1
            hooks[signature] = before
        end,
    }
    local config = { get = function(_, key, default)
        assert(key == "skip-title-prompt" and default == false)
        if enabled == nil then return default end
        return enabled
    end }
    local context = setmetatable({ game = game, config = config, features = {} }, Context)
    local feature = TitlePrompt.new(context)
    context.features.title_prompt = feature
    context:install_session_hooks()

    feature:install()
    assert(hook_count == 0, "A disabled option installs no hook")
    enabled = nil
    feature:on_config_changed()
    assert(hook_count == 0, "Profiles without the option keep the prompt")

    enabled = true
    feature:on_config_changed()
    feature:on_config_changed()
    feature:install()
    assert(hook_count == 1, "The hook is installed once")
    local on_title_update = hooks["onOpenUpdate"]

    menus = { call = function(_, signature)
        assert(signature == "openTitleSubMenu")
        submenu_opens = submenu_opens + 1
    end }

    local opening = title_screen(false)
    on_title_update({ nil, opening })
    assert(submenu_opens == 0 and opening.closes == 0, "A title screen that is not open yet is left alone")

    local title = title_screen(true)
    on_title_update({ nil, title })
    assert(submenu_opens == 1 and title.closes == 1, "The open prompt is answered with the main menu")
    for _ = 1, 30 do on_title_update({ nil, title }) end
    assert(submenu_opens == 1 and title.closes == 1, "A closing prompt is answered only once")

    local again = title_screen(true)
    on_title_update({ nil, again })
    assert(submenu_opens == 2 and again.closes == 1, "Coming back to the title screen is answered again")

    menus = nil
    local orphan = title_screen(true)
    on_title_update({ nil, orphan })
    assert(orphan.closes == 0, "Without a menu manager the prompt stays")

    menus = { call = function() submenu_opens = submenu_opens + 1 end }
    enabled = false
    feature:on_config_changed()
    local kept = title_screen(true)
    on_title_update({ nil, kept })
    assert(kept.closes == 0 and submenu_opens == 2, "Turning the option off keeps the prompt, with the hook still installed")
    on_title_update({ nil, nil })
end
