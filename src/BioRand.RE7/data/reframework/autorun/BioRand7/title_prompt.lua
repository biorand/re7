local TitlePrompt = {}
TitlePrompt.__index = TitlePrompt

function TitlePrompt.new(context)
    return setmetatable({ context = context, hooked = false }, TitlePrompt)
end

function TitlePrompt:answer(title)
    if not self.context.config:get("skip-title-prompt", false) then return end
    if title == nil or not title:call("get_IsOpen") or title:call("get_RequestClose") then return end
    local menus = self.context.game:singleton("app.MenuManager")
    if menus == nil then return end
    menus:call("openTitleSubMenu")
    title:call("close")
end

function TitlePrompt:install()
    if self.hooked or not self.context.config:get("skip-title-prompt", false) then return end
    self.hooked = true
    local game = self.context.game
    game:hook("app.TitleScreen", "onOpenUpdate", function(args)
        self:answer(game:object(args[2]))
    end)
end

function TitlePrompt:on_config_changed()
    self:install()
end

return TitlePrompt
