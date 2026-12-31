local Config = require("BioRand7/config")
local Game = require("BioRand7/game")
local Logger = require("BioRand7/logger")

local Context = {}
Context.__index = Context

function Context.new()
    local config = Config.new()
    return setmetatable({
        config = config,
        game = Game.new(),
        log = Logger.new("BioRand7", config),
        features = {},
        failed = {},
    }, Context)
end

function Context:guard(name, action, method, ...)
    local ok, message = xpcall(method, debug.traceback, ...)
    if not ok then
        self.log:error(("%s %s failed: %s"):format(name, action, tostring(message)))
    end
    return ok
end

function Context:add(name, feature)
    self.features[name] = feature
    if self:guard(name, "install", feature.install, feature) then
        self.log:info(name .. " loaded")
    else
        self.failed[name] = true
    end
    return feature
end

function Context:usable(name)
    return self.features[name] ~= nil and not (self.failed and self.failed[name])
end

function Context:reset(reason)
    for name, feature in pairs(self.features) do
        if feature.reset ~= nil then
            self:guard(name, "reset", feature.reset, feature, reason)
        end
    end
end

function Context:install_session_hooks()
    self.game:hook("app.SaveDataManager", "newGameInit()", function() self:reset("new_game") end)
    self.game:hook("app.SaveDataManager", "loadLevelUsingLoadData()", function() self:reset("load") end)
end

function Context:reload_config()
    self.config:reload()
    self.log.verbose = self.config:get("verbose-reframework-plugin-logging", self.log.verbose)
    for name, feature in pairs(self.features) do
        if feature.on_config_changed ~= nil and self:usable(name) then
            self:guard(name, "config reload", feature.on_config_changed, feature)
        end
    end
end

return Context
