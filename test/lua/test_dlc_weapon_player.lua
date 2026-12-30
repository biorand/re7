return function()
    local Player = require("BioRand7/dlc_weapon_player")
    local ROOT = "BioRand/DlcWeaponLab"
    local EXPECTED = {
        [50] = { bank = 121, item = "Shotgun_Albert" },
        [58] = { bank = 260, item = "Grenadebomb" },
        [59] = { bank = 270, item = "Thermatebomb" },
        [60] = { bank = 280, item = "Stangrenadebomb" },
        [61] = { bank = 6, item = "CH9_WP000" },
        [62] = { bank = 7, item = "CH9_WP001" },
        [63] = { bank = 10, item = "CH9_WP002" },
        [64] = { bank = 300, item = "CH9_WP003" },
        [65] = { bank = 310, item = "CH9_WP004" },
        [66] = { bank = 230, item = "CH9_WP005" },
        [67] = { bank = 8, item = "CH9_WP006" },
    }
    local IDS = { 50, 58, 59, 60, 61, 62, 63, 64, 65, 66, 67 }
    local ETHAN_BANKS = { 0, 1, 10, 20, 30, 50, 100, 101, 102, 103, 104, 110, 120, 130, 140, 150, 160, 200, 230, 240 }
    local DONATED_BANKS = { 5, 6, 7, 8, 121, 260, 270, 280, 300, 310 }
    local enabled, name = true, "Pl0000"
    local hooks, storage, conversions, lookups = {}, {}, 0, {}
    local paths, banks = {}, {}
    local function reset_paths()
        paths = {}
        for _, entry in pairs(EXPECTED) do paths[entry.item] = ROOT .. "/" .. entry.item .. "/Item.pfb" end
    end
    local function use_banks(...)
        banks = {}
        for _, list in ipairs({ ... }) do
            for _, bank in ipairs(list) do banks[bank] = true end
        end
    end
    reset_paths()
    use_banks(ETHAN_BANKS, DONATED_BANKS)
    local player = { call = function(_, method) assert(method == "get_Name"); return name end }
    local owner = player
    local target = 10
    local motion = { call = function(_, method, id, bank)
        if method == "get_TargetBankType" then return target end
        assert(method == "findMotionBank(System.UInt32, System.UInt32)" and id == 0)
        local actual = banks[bank] and bank or 0
        return { call = function(_, member)
            if member == "get_BankID" then return 0 end
            assert(member == "get_BankType")
            return actual
        end }
    end }
    local controller = {
        call = function(_, method) assert(method == "get_GameObject"); return owner end,
        get_field = function(_, field) assert(field == "Motion"); return motion end,
    }
    local manager = { call = function(_, method, id)
        assert(method == "findItemData")
        lookups[#lookups + 1] = id
        local path = paths[id]
        local prefab = { call = function(_, member) assert(member == "get_Path"); return path end }
        return { get_field = function(_, field) assert(field == "ItemPrefab"); return prefab end }
    end }
    local game = {
        player = function() return player end,
        singleton = function(_, type_name) assert(type_name == "app.ItemManager"); return manager end,
        object = function(_, value) conversions = conversions + 1; return value end,
        component = function(_, object, kind)
            assert(object == player and kind == "app.PlayerMotionController")
            return controller
        end,
        hook = function(_, type_name, signature, before, after)
            assert(type_name == "app.PlayerMotionController" or type_name == "app.DamageController" or type_name == "app.PlayerMelee")
            hooks[#hooks + 1] = { signature = signature, before = before, after = after }
        end,
    }
    sdk = { to_int64 = function(value) return value end, to_ptr = function(value) return { pointer = value } end }
    thread = { get_hook_storage = function() return storage end }
    local adapter = Player.new(game, function() return enabled end, ROOT)
    adapter:install(); adapter:install()
    assert(#hooks == 3 and hooks[1].signature == "getBankType(app.WeaponID)")
    local original = {}
    local function bank(id)
        local args = { nil, controller, id }
        hooks[1].before(args)
        assert(args[3] == id, "Native weapon identity must never be rewritten")
        local result = hooks[1].after(original)
        assert(next(storage) == nil, "Do not leak a previous call's bank override")
        return result
    end
    local function assert_table()
        for _, id in ipairs(IDS) do
            assert(bank(id).pointer == EXPECTED[id].bank, "Weapon " .. id .. " must use bank " .. EXPECTED[id].bank)
        end
    end

    for id, entry in pairs(EXPECTED) do
        assert(Player.bank_types[id].bank == entry.bank and Player.bank_types[id].item == entry.item)
    end
    for id in pairs(Player.bank_types) do assert(EXPECTED[id], "Unexpected weapon " .. id) end

    assert_table()
    for _, id in ipairs(IDS) do
        lookups = {}
        bank(id)
        assert(#lookups == 1 and lookups[1] == EXPECTED[id].item, "Each weapon is scoped by its own imported prefab")
    end

    conversions, lookups = 0, {}
    for _, id in ipairs({ 0, 1, 3, 9, 11, 13, 46, 48, 49, 57, 68 }) do
        assert(bank(id) == original)
    end
    assert(conversions == 0 and #lookups == 0, "Unrelated weapons must take the cheap pass-through path")

    enabled = false
    for _, id in ipairs(IDS) do assert(bank(id) == original) end
    assert(conversions == 0)
    enabled = true

    use_banks(ETHAN_BANKS)
    for _, id in ipairs({ 50, 58, 59, 60, 61, 62, 64, 65, 67 }) do
        assert(bank(id) == original, "Never select a slot the motion bank does not have")
    end
    assert(bank(63).pointer == 10 and bank(66).pointer == 230, "Ethan's own slots need no donated list")
    banks[10] = nil
    assert(bank(63).pointer == 30, "Use an available melee bank in reduced player setups")
    banks[30] = nil
    assert(bank(63) == original, "Never select an absent animation bank")
    banks[230] = nil
    assert(bank(66) == original, "Only Spirit Blade has a fallback bank")
    use_banks(ETHAN_BANKS, DONATED_BANKS)

    for _, campaign_player in ipairs({ "Pl0000_Chapter1", "Pl2000", "Pl2100", "Pl3000" }) do
        name = campaign_player
        assert_table()
    end
    for _, other_name in ipairs({ "Pl8000", "Pl9000", "Pl1000", "Pl3100_Chapter7_1", "Pl3100_Chapter7_2", "Pl3100_Chapter7_3", "Pl3400" }) do
        name = other_name
        for _, id in ipairs(IDS) do assert(bank(id) == original) end
    end
    name, owner = "Pl0000", nil
    for _, id in ipairs(IDS) do assert(bank(id) == original) end
    owner = {}
    assert(bank(63) == original, "An inactive or duplicated Ethan is not the current player")
    owner = player

    for _, id in ipairs(IDS) do
        local item = EXPECTED[id].item
        for _, foreign_path in ipairs({ "CH9/Weapon/Original.pfb", "OtherMod/" .. item .. "/Item.pfb", "BioRand/DlcWeapons/" .. item .. "/Item.pfb" }) do
            paths[item] = foreign_path
            assert(bank(id) == original, "A foreign prefab keeps its native bank")
        end
        paths[item] = (ROOT .. "/" .. item .. "/Item.pfb"):upper()
        assert(bank(id).pointer == EXPECTED[id].bank)
        paths[item] = nil
        assert(bank(id) == original)
        reset_paths()
    end

    local claimed, asked = {}, {}
    local function owner_of(ids)
        return { bank_for = function(_, owner_controller, id)
            assert(owner_controller == controller)
            asked[#asked + 1] = id
            for _, candidate in ipairs(ids) do
                if candidate == id and claimed[id] then return 9900 + id end
            end
        end }
    end
    adapter:yield_to(owner_of({ 61, 62, 67 }))
    adapter:yield_to(owner_of({ 58, 59, 60 }))
    assert_table()
    assert(#asked == 2 * #IDS, "Every bank owner is asked while none claims the weapon")
    for _, id in ipairs({ 58, 61, 67 }) do
        claimed[id] = true
        assert(bank(id) == original, "An adapter that owns the weapon's bank keeps the answer")
        claimed[id] = nil
        assert(bank(id).pointer == EXPECTED[id].bank)
    end
    claimed[61] = true
    assert(bank(62).pointer == 7 and bank(63).pointer == 10, "A claim covers one weapon only")
    claimed = {}

    local saved = manager
    manager = nil
    for _, id in ipairs(IDS) do assert(bank(id) == original) end
    manager = saved
    assert_table()

    assert(hooks[3].signature == "tryAttack(System.Boolean)")
    local weapon_id, writes = 63, 0
    local melee = {
        get_field = function(_, field) assert(field == "_CurrentWeaponID"); return weapon_id end,
        set_field = function(_, field, value) assert(field == "_CurrentWeaponID"); weapon_id = value; writes = writes + 1 end,
        call = function(_, method) assert(method == "get_GameObject"); return owner end,
    }
    local function attack()
        local before = weapon_id
        writes = 0
        hooks[3].before({ nil, melee, true })
        local during = weapon_id
        assert(hooks[3].after(original) == original and next(storage) == nil)
        assert(weapon_id == before, "The native weapon identity is restored after the attack request")
        return during
    end
    assert(attack() == 63 and writes == 0, "No Spirit Blade is equipped")
    adapter.window = {}
    assert(attack() == 1 and writes == 2, "Spirit Blade on the axe bank requests the axe's aim attacks")
    target = 30
    assert(attack() == 63 and writes == 0, "The knife fallback bank keeps the knife's aim attack")
    target = 10
    enabled = false; assert(attack() == 63 and writes == 0); enabled = true
    owner = {}; assert(attack() == 63 and writes == 0); owner = player
    paths.CH9_WP002 = "CH9/Weapon/Original.pfb"; assert(attack() == 63 and writes == 0); reset_paths()
    weapon_id = 1; assert(attack() == 1 and writes == 0, "The campaign axe is left alone"); weapon_id = 63
    assert(attack() == 1 and writes == 2)
end
