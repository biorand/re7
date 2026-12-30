local Player = {}
Player.__index = Player

local SPIRIT_BLADE = 63
local HAND_AXE = 1
local AXE_BANK = 10
local BANK_TYPES = {
    [50] = { bank = 121, item = "Shotgun_Albert" },
    [58] = { bank = 260, item = "Grenadebomb" },
    [59] = { bank = 270, item = "Thermatebomb" },
    [60] = { bank = 280, item = "Stangrenadebomb" },
    [61] = { bank = 6, item = "CH9_WP000" },
    [62] = { bank = 7, item = "CH9_WP001" },
    [63] = { bank = 10, item = "CH9_WP002", fallback = 30 },
    [64] = { bank = 300, item = "CH9_WP003" },
    [65] = { bank = 310, item = "CH9_WP004" },
    [66] = { bank = 230, item = "CH9_WP005" },
    [67] = { bank = 8, item = "CH9_WP006" },
}
Player.bank_types = BANK_TYPES
local FIND_BANK = "findMotionBank(System.UInt32, System.UInt32)"
local CAMPAIGN_PLAYERS = { Pl0000 = true, Pl0000_Chapter1 = true, Pl2000 = true, Pl2100 = true, Pl3000 = true }

function Player.new(game, enabled, resource_root)
    return setmetatable({ game = game, enabled = enabled, resource_root = resource_root, bank_owners = {} }, Player)
end

function Player:yield_to(adapter)
    self.bank_owners[#self.bank_owners + 1] = adapter
end

function Player:enabled_for(owner, item)
    if not self.enabled() or not owner or owner ~= self.game:player() then return false end
    local name = owner:call("get_Name")
    if not CAMPAIGN_PLAYERS[name] then return false end
    local manager = self.game:singleton("app.ItemManager")
    local data = manager and manager:call("findItemData", item)
    local prefab = data and data:get_field("ItemPrefab")
    local path = prefab and prefab:call("get_Path")
    return path ~= nil and path:lower() == (self.resource_root .. "/" .. item .. "/Item.pfb"):lower()
end

function Player:bank_for(controller, weapon_id)
    local entry = BANK_TYPES[weapon_id]
    if not entry or not self:enabled_for(controller:call("get_GameObject"), entry.item) then return nil end
    for _, adapter in ipairs(self.bank_owners) do
        if adapter:bank_for(controller, weapon_id) then return nil end
    end
    local motion = controller:get_field("Motion")
    if not motion then return nil end
    for _, bank in ipairs({ entry.bank, entry.fallback }) do
        local found = motion:call(FIND_BANK, 0, bank)
        if found and found:call("get_BankID") == 0 and found:call("get_BankType") == bank then return bank end
    end
end

function Player:swings_like_axe(melee)
    if not self.enabled() or not melee or melee:get_field("_CurrentWeaponID") ~= SPIRIT_BLADE then return false end
    local player = melee:call("get_GameObject")
    if not self:enabled_for(player, BANK_TYPES[SPIRIT_BLADE].item) then return false end
    local controller = self.game:component(player, "app.PlayerMotionController")
    local motion = controller and controller:get_field("Motion")
    return motion ~= nil and motion:call("get_TargetBankType") == AXE_BANK
end

function Player:reset()
    self.window, self.pending_recovery = nil, nil
end

function Player:update()
    if not self.enabled() then self:reset(); return end
    local game = self.game
    local player = game:player()
    local equip = game:component(player, "app.EquipManager")
    local weapon = equip and equip:call("get_equipWeaponRight")
    if not weapon or weapon:get_field("WeaponID") ~= SPIRIT_BLADE
        or not self:enabled_for(player, BANK_TYPES[SPIRIT_BLADE].item) then
        self:reset(); return
    end
    local object = weapon:call("get_GameObject")
    local player_id, weapon_id = game:address(player), game:address(object)
    local window = self.window
    if not window or window.player ~= player_id or window.weapon ~= weapon_id then
        self:reset()
        window = { player = player_id, weapon = weapon_id, healed = false }
        self.window = window
    end

    local recovery = self.pending_recovery
    self.pending_recovery = nil
    if recovery and recovery.window == window then
        local damage = game:component(player, "app.PlayerDamageController")
        if damage and damage:call("get_health") > 0 then damage:call("recoveryHealth", recovery.amount) end
    end
    local collider = game:component(object, "via.physics.RequestSetCollider")
    if not weapon:get_field("IsAttacking") and collider and collider:call("get_NumRegisteredRequestSetIds") == 0 then
        window.healed = false
    end
end

function Player:begin_damage(controller, hit)
    local window = self.window
    if not self.enabled() or not window or window.healed or not hit then return nil end
    local attacker = hit:call("get_AttackGameObject")
    if not attacker or self.game:address(attacker) ~= window.weapon then return nil end
    local target = controller:call("get_GameObject")
    if self.game:component(target, "app.EnemyDamageController") ~= controller then return nil end
    local player = self.game:player()
    if not player or self.game:address(player) ~= window.player then return nil end
    local melee = self.game:component(player, "app.PlayerMelee")
    local health = controller:call("get_health")
    if not melee or health <= 0 then return nil end
    return { window = window, controller = controller, health = health,
        amount = melee:call("get_isAimAttack") and 150.0 or 100.0 }
end

function Player:finish_damage(pending, record)
    if not pending or not record or not self.enabled() or self.window ~= pending.window
        or pending.window.healed then return end
    if record:get_field("AddedDamage") <= 0 or pending.controller:call("get_health") >= pending.health then return end
    pending.window.healed = true
    self.pending_recovery = { window = pending.window, amount = pending.amount }
end

function Player:install()
    if self.installed then return end
    self.installed = true
    local bank_key, recovery_key, attack_key = {}, {}, {}
    self.game:hook("app.PlayerMotionController", "getBankType(app.WeaponID)", function(args)
        local storage = thread.get_hook_storage()
        storage[bank_key] = nil
        local id = sdk.to_int64(args[3])
        if BANK_TYPES[id] and self.enabled() then
            storage[bank_key] = self:bank_for(self.game:object(args[2]), id)
        end
    end, function(retval)
        local storage = thread.get_hook_storage()
        local bank = storage[bank_key]
        storage[bank_key] = nil
        return bank and sdk.to_ptr(bank) or retval
    end)
    self.game:hook("app.DamageController", "addDamageCore(app.Collision.HitController.DamageInfo, app.DamageController.DamageRecord.DamageType)", function(args)
        local storage = thread.get_hook_storage()
        storage[recovery_key] = nil
        if self.enabled() and self.window and not self.window.healed then
            storage[recovery_key] = self:begin_damage(self.game:object(args[2]), self.game:object(args[3]))
        end
    end, function(retval)
        local storage = thread.get_hook_storage()
        local pending = storage[recovery_key]
        storage[recovery_key] = nil
        if pending then self:finish_damage(pending, self.game:object(retval)) end
        return retval
    end)
    self.game:hook("app.PlayerMelee", "tryAttack(System.Boolean)", function(args)
        local storage = thread.get_hook_storage()
        storage[attack_key] = nil
        if not self.window then return end
        local melee = self.game:object(args[2])
        if not self:swings_like_axe(melee) then return end
        melee:set_field("_CurrentWeaponID", HAND_AXE)
        storage[attack_key] = melee
    end, function(retval)
        local storage = thread.get_hook_storage()
        local melee = storage[attack_key]
        storage[attack_key] = nil
        if melee then melee:set_field("_CurrentWeaponID", SPIRIT_BLADE) end
        return retval
    end)
end

return Player
