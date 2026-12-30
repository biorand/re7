local Inventory = {}
Inventory.__index = Inventory

local KEY_ITEM = 4
local USABLE_KEY_ITEM = 9
local DISCARDABLE_KEY_ITEM = 10
local MAX_COMBINE_ROWS = 5
local COMBINE_UI = "app.InventoryMenu.DictionaryCombineUIController"
local STORY_WEAPONS = {
    handaxe = true, knife = true, chainsaw = true,
    candle = true, candle_lighted = true, handgun_albert = true,
}
local OPTIONAL_VIDEOTAPES = {
    foundfootage000 = true, foundfootage030 = true, foundfootage040 = true,
}

function Inventory.new(context)
    return setmetatable({ context = context }, Inventory)
end

function Inventory:is_birthday_skill(item)
    if item == nil then
        return false
    end

    local data_id = item:get_field("ItemDataID")
    if data_id == nil then
        return false
    end

    local normalized = data_id:lower()
    return normalized:sub(1, 3) == "skl" and normalized:sub(-2) ~= "no"
end

function Inventory:can_discard(item)
    if item == nil then return false end
    local item_data = item:call("get_ItemData")
    if item_data == nil then return false end
    local data_id = item:get_field("ItemDataID") or item_data:get_field("ItemDataID")
    local normalized = data_id and data_id:lower()
    if normalized and STORY_WEAPONS[normalized] then return false end
    local category = item_data:get_field("Category")
    if category ~= KEY_ITEM and category ~= USABLE_KEY_ITEM and category ~= DISCARDABLE_KEY_ITEM then
        return true
    end
    return normalized ~= nil and OPTIONAL_VIDEOTAPES[normalized] == true
end

function Inventory:install_discard_hook()
    local game = self.context.game
    game:hook("app.Item", "isCanDiscard()", function(args)
        local storage = thread.get_hook_storage()
        storage.biorand_discard_item = nil
        if self.context.config:get("inventory-unrestricted-management", true) then
            storage.biorand_discard_item = args[2]
        end
    end, function(retval)
        local storage = thread.get_hook_storage()
        local pointer = storage.biorand_discard_item
        storage.biorand_discard_item = nil
        if pointer == nil or sdk.to_int64(retval) % 256 ~= 0 then return retval end
        if self:can_discard(game:object(pointer)) then return sdk.to_ptr(1) end
        return retval
    end)
end

function Inventory:install_birthday_skill_hook()
    local game = self.context.game
    game:hook("app.PassiveSkillItem", "onInsertInventory(app.Inventory)", function(args)
        if self.context.config:get("base-game-only", true) then return end
        local skill_item = game:object(args[2])
        if skill_item == nil then return end
        local item = skill_item:get_field("Item")
        if not self:is_birthday_skill(item) then
            return
        end

        local manager = game:singleton("app.ObjectManager")
        local player = manager and manager:get_field("PlayerObj")
        local player_order = game:component(player, "app.PlayerOrder")
        local passive_skill = skill_item:get_field("PassiveSkill")
        if passive_skill == nil or player_order == nil then
            self.context.log:warn("Unable to register Birthday passive skill " .. item:get_field("ItemDataID"))
            return sdk.PreHookResult.SKIP_ORIGINAL
        end
        skill_item:set_field("PlayerOrder", player_order)
        player_order:call("registerPassiveSkill(app.PlayerPassiveSkill)", passive_skill)
        return sdk.PreHookResult.SKIP_ORIGINAL
    end)
end

function Inventory:install_combine_hooks()
    local game = self.context.game
    local function configure_rows()
        if not self.context.config:get("recipes-add-new", false)
            and not self.context.config:get("debug-recipes-enabled", false) then return end
        if game:static_field(COMBINE_UI, "RowNum") ~= MAX_COMBINE_ROWS then
            game:set_static_field(COMBINE_UI, "RowNum", MAX_COMBINE_ROWS)
        end
    end
    game:hook(COMBINE_UI, "setup()", configure_rows)
    game:hook(COMBINE_UI, "deactivate()", configure_rows)
end

function Inventory:install()
    self:install_discard_hook()
    self:install_birthday_skill_hook()
    self:install_combine_hooks()
end

return Inventory
