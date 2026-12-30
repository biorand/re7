local Game = {}
Game.__index = Game

local function type_definition(name)
    local definition = sdk.find_type_definition(name)
    if definition == nil then error("Missing game type " .. name, 0) end
    return definition
end

function Game.new()
    return setmetatable({ methods = {}, fields = {}, runtime_types = {}, list_fields = {} }, Game)
end

function Game:method(type_name, signature)
    local key = type_name .. ":" .. signature
    local method = self.methods[key]
    if method == nil then
        method = type_definition(type_name):get_method(signature)
        if method == nil then error("Missing game method " .. type_name .. "." .. signature, 0) end
        self.methods[key] = method
    end
    return method
end

function Game:field(type_name, name)
    local key = type_name .. ":" .. name
    local field = self.fields[key]
    if field == nil then
        field = type_definition(type_name):get_field(name)
        if field == nil then error("Missing game field " .. type_name .. "." .. name, 0) end
        self.fields[key] = field
    end
    return field
end

function Game:static_field(type_name, name)
    return self:field(type_name, name):get_data(nil)
end

function Game:set_static_field(type_name, name, value)
    sdk.set_native_field(nil, type_definition(type_name), name, value)
end

function Game:singleton(type_name)
    return sdk.get_managed_singleton(type_name)
end

function Game:object(pointer)
    return sdk.to_managed_object(pointer)
end

function Game:hook(type_name, signature, before, after, options)
    sdk.hook(self:method(type_name, signature), before, after, options ~= nil and options.ignore_jmp == true)
end

function Game:player()
    local manager = self:singleton("app.ObjectManager")
    if manager == nil then return nil end
    local player = manager:get_field("PlayerObj")
    if player ~= nil and player:call("get_Valid") then return player end
    player = manager:call("findActivePlayer")
    if player ~= nil and player:call("get_Valid") then return player end
    player = self:method("app.GameManager", "getPlayer()"):call(nil)
    if player ~= nil and player:call("get_Valid") then return player end
    return nil
end

function Game:difficulty()
    local manager = self:singleton("app.GameManager")
    if manager ~= nil then return manager:get_field("GameDifficulty") end
    return nil
end

function Game:chapter()
    local manager = self:singleton("app.GameFlowFsmManager")
    if manager ~= nil then return manager:call("get_CurrentMainGameFlow") end
    return nil
end

function Game:component(game_object, type_name)
    if game_object == nil then return nil end
    local runtime_type = self.runtime_types[type_name]
    if runtime_type == nil then
        runtime_type = sdk.typeof(type_name)
        self.runtime_types[type_name] = runtime_type
    end
    self.component_method = self.component_method or self:method("via.GameObject", "getComponent(System.Type)")
    return self.component_method:call(game_object, runtime_type)
end

function Game:valid(game_object)
    if game_object == nil then return false end
    self.valid_method = self.valid_method or self:method("via.GameObject", "get_Valid")
    return self.valid_method:call(game_object)
end

function Game:list_storage(collection)
    if collection == nil then return nil, 0 end
    local definition = collection:get_type_definition()
    local fields = self.list_fields[definition]
    if fields == nil then
        fields = { items = definition:get_field("mItems"), count = definition:get_field("mSize") }
        self.list_fields[definition] = fields
    end
    return fields.items:get_data(collection), fields.count:get_data(collection)
end

function Game:list(collection)
    local index = 0
    local items, count = self:list_storage(collection)
    return function()
        while index < count do
            local value = items:get_element(index)
            index = index + 1
            if value ~= nil then return value end
        end
    end
end

function Game:address(object)
    return object:get_address()
end

function Game:guid_string(value)
    if value == nil then return nil end
    return ("%08x-%04x-%04x-%02x%02x-%02x%02x%02x%02x%02x%02x"):format(
        value:get_field("mData1"), value:get_field("mData2"), value:get_field("mData3"),
        value:get_field("mData4_0"), value:get_field("mData4_1"), value:get_field("mData4_2"),
        value:get_field("mData4_3"), value:get_field("mData4_4"), value:get_field("mData4_5"),
        value:get_field("mData4_6"), value:get_field("mData4_7"))
end

function Game:enemy_identity(game_object)
    if game_object == nil then return nil end
    local controller = self:component(game_object, "app.EnemyActionController")
    local save = self:component(game_object, "app.EnemySave")
    for _, source in ipairs({
        { controller, "ActualUsingGuid" }, { controller, "SpawnerGuid" }, { save, "SaveGUID" },
    }) do
        if source[1] ~= nil then
            local value = source[1]:get_field(source[2])
            local guid = self:guid_string(value)
            if guid ~= nil and guid ~= "00000000-0000-0000-0000-000000000000" then
                return "enemy:" .. guid:lower()
            end
        end
    end
    local folder = game_object:call("get_Folder")
    return "object:" .. (folder and folder:call("get_Path") or "") .. ":" .. game_object:call("get_Name")
end

return Game
