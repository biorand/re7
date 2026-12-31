-- BioRand Trainer v1.0 by namsku, for REFramework.
-- Supports RE9, RE8, RE7, RE3 and Onimusha (WIP).

local GAME    = reframework:get_game_name()
local IS_RE7  = (GAME == "re7")
local IS_RE8  = (GAME == "re8")
local IS_RE9  = (GAME == "re9")
local IS_RE3  = (GAME == "re3")
local IS_ONIMUSHA = (GAME == "onimusha_wots")
if not (IS_RE7 or IS_RE8 or IS_RE3 or IS_ONIMUSHA) then IS_RE9 = true end

local TITLE   = "BioRand Trainer v1.0 by namsku"
local CFG     = "biorand_trainer_v1.json"

-- == Per-game backend ==

local BACKEND_RE9 = {}
local BACKEND_RE8 = {}
local BACKEND_RE7 = {}
local BACKEND_RE3 = {}
local BACKEND_ONIMUSHA = {}
local BACKEND = IS_RE7 and BACKEND_RE7
    or (IS_RE8 and BACKEND_RE8
    or (IS_RE3 and BACKEND_RE3
    or (IS_ONIMUSHA and BACKEND_ONIMUSHA
    or BACKEND_RE9)))

local function is_supported(name)
    return type(BACKEND[name]) == "function"
end

local RE8 = {
    player = {
        go = nil, transform = nil, cc = nil, status = nil,
        damage_controller = nil, hit_controller = nil, locked = false,
    },
    god_active = false,
    enemy_core_cache = {},
    enemy_core_seen = {},
    enemy_core_stamp = {},
    enemy_core_generation = 0,
    enemy_core_dc_field = nil,
    enemy_core_status_field = nil,
    actor_cache = {},
    throwable_ids = {},
}

local function re8_enemy_damage_controller(go)
    if not go then return nil end
    local ok, addr = pcall(go.get_address, go)
    if not ok then return nil end
    local core = RE8.enemy_core_cache[addr]
    if not core or not sdk.is_managed_object(core) then return nil end
    return RE8.enemy_core_dc_field and RE8.enemy_core_dc_field:get_data(core)
end

function RE8.actor(go)
    local ok, addr = pcall(go.get_address, go)
    if not ok then return nil end
    local actor = RE8.actor_cache[addr]
    if actor then return actor end
    local ok_shop, shop = pcall(go.call, go, "getComponent(System.Type)", sdk.typeof("app.ShopController"))
    local ok_event, event = pcall(go.call, go, "getComponent(System.Type)", sdk.typeof("app.GameEventActionController"))
    actor = { merchant = ok_shop and shop ~= nil, event = ok_event and event or nil }
    RE8.actor_cache[addr] = actor
    return actor
end

function RE8.is_merchant(go)
    local actor = RE8.actor(go)
    return actor ~= nil and actor.merchant
end

function RE8.in_scripted_event(go)
    local actor = RE8.actor(go)
    local event = actor and actor.event
    if not event then return false end
    local ok, active = pcall(event.call, event, "isEventActive")
    return ok and active == true
end

function RE8.forget_enemy_cores()
    RE8.enemy_core_cache = {}
    RE8.enemy_core_seen = {}
    RE8.enemy_core_stamp = {}
    RE8.actor_cache = {}
end

function RE8.expire_enemy_cores()
    local generation = RE8.enemy_core_generation
    local any_refreshed = false
    for _, stamp in pairs(RE8.enemy_core_stamp) do
        if stamp == generation then any_refreshed = true; break end
    end
    if any_refreshed then
        for addr, stamp in pairs(RE8.enemy_core_stamp) do
            if stamp ~= generation then
                RE8.enemy_core_stamp[addr] = nil
                RE8.enemy_core_cache[addr] = nil
            end
        end
    end
    RE8.enemy_core_generation = generation + 1
    RE8.enemy_core_seen = {}
    RE8.actor_cache = {}
end

-- == Config / Persistence ==

local C = {
    god_mode       = false,
    hp_lock        = false,
    hp_lock_val    = 1000,
    player_speed_on = false,
    player_speed   = 1.3,
    walk_speed     = 1.3,
    run_speed      = 1.3,
    ohk            = false,
    no_recoil      = false,
    inf_grenades   = false,
    inf_ammo       = false,
    inf_melee      = false,
    highlight      = false,
    noclip         = false,
    enemy_panel    = false,
    esp_range      = 30.0,
    motion_freeze  = false,
    game_speed_on  = false,
    skip_cutscenes = false,
    game_speed     = 1.0,
    panel_x        = 30,
    panel_y        = 180,
    panel_rows     = 6,
    panel_font     = 18,
    panel_w        = 480,
    panel_bar_w    = 150,
    panel_bar_h    = 8,
    show_rank      = true,
    show_da        = true,
    show_pct       = false,
    show_bars      = false,
    dist_color     = false,
    hide_dead      = true,
    filter_full_hp = false,
    overlay_font   = "Consolas",
    esp_bg_plates  = false,
    ui_dpi_scale   = true,
    difficulty_overwrite = false,
    freeze_x       = false,
    freeze_y       = false,
    freeze_z       = false,
    hk_god         = 0x70,
    hk_speed       = 0x71,
    hk_overlay     = 0x72,
    hk_freeze      = 0x73,
    hk_gamespeed   = 0x74,
    hk_skip        = 0,
    hk_save        = 0x76,
    hk_load        = 0x77,
    hk_stealth     = 0x78,
    hk_perspective = 0x7A,
    hk_bookmark    = 0x42,
    hk_warp        = 0x4E,
    show_area      = false,
    show_hud       = true,
    stealth        = false,
    fov_enabled    = false,
    fov_fps_def    = 0.0,
    fov_fps_ads    = 0.0,
    fov_tps_def    = 0.0,
    fov_tps_ads    = 0.0,
    free_craft     = false,
    inf_injector       = false,
    map_reveal         = false,
    disable_film_grain = false,
    highlight_items    = false,
    unlock_recipes     = false,
    unlimited_saves    = false,
    remote_storage     = false,
    hk_remote_storage  = 0,
    enemy_speed_on     = false,
    enemy_speed        = 1.0,
    show_dev_overlay   = false,
    show_spawns        = false,
    spawn_range        = 100,
    spawn_style        = 1,
    noclip             = false,
    noclip_speed       = 7.5,
    noclip_vert_speed  = 7.5,
    noclip_boost       = 3.0,
    noclip_slow        = 0.35,
    noclip_yaw_offset  = 180.0,
    noclip_anti_death  = true,
    noclip_no_fall     = true,
    noclip_sync_rotation = true,
    hk_noclip          = 0x75,
    quick_save_slot    = 0,
    quick_load_slot    = 0,
    slot_bindings      = {},
    show_items         = false,
    show_item_core     = true,
    show_item_spawner  = true,
    show_key_items     = true,
    show_box_items     = true,
    show_raccoon       = true,
    item_distance      = 50.0,
    item_scan_interval = 1.0,
    color_item_key     = 0xFF0000FF,
    color_item_box     = 0xFF808080,
    color_item_raccoon = 0xFFE99237,
    color_item_core    = 0xFF00DDFF,
    color_item_spawner = 0xFFFF44FF,
    item_font_size     = 20,
    show_item_guids    = IS_RE8,
    show_guid_titles   = false,
    show_damage        = false,
    dmg_mode           = 0,
    dmg_font_name      = "Impact",
    dmg_font_size      = 22,
    dmg_outline        = true,
    dmg_shadow         = 2,
    dmg_duration       = 1.2,
    dmg_rise           = 90.0,
    dmg_drift          = 22.0,
    dmg_pop            = true,
    dmg_scale_dmg      = true,
    dmg_combine        = true,
    dmg_combine_window = 0.15,
    dmg_color_on       = true,
    dmg_thresh_big     = 200,
    dmg_thresh_huge    = 500,
    dmg_max            = 80,
    no_sway            = false,
    inf_durability     = false,
    cp_value           = 9999999,
    playtime_freeze    = false,
    playtime_hours     = 0,
    playtime_minutes   = 0,
    playtime_seconds   = 0,
    camera_pan_enabled = false,
    camera_pan_x       = 0.0,
    camera_pan_y       = 0.0,
    camera_offset_z    = 0.0,
    ui_tab             = 1,
}

local VK_NAMES = {
    [0x08]="Bksp", [0x09]="Tab", [0x0D]="Enter", [0x10]="Shift", [0x11]="Ctrl", [0x12]="Alt",
    [0x1B]="Esc", [0x20]="Space", [0x21]="PgUp", [0x22]="PgDn", [0x23]="End", [0x24]="Home",
    [0x25]="Left", [0x26]="Up", [0x27]="Right", [0x28]="Down",
    [0x2D]="Ins", [0x2E]="Del",
    [0x60]="Num0",[0x61]="Num1",[0x62]="Num2",[0x63]="Num3",[0x64]="Num4",
    [0x65]="Num5",[0x66]="Num6",[0x67]="Num7",[0x68]="Num8",[0x69]="Num9",
    [0x6A]="Num*",[0x6B]="Num+",[0x6D]="Num-",[0x6E]="Num.",[0x6F]="Num/",
    [0x70]="F1",[0x71]="F2",[0x72]="F3",[0x73]="F4",[0x74]="F5",[0x75]="F6",
    [0x76]="F7",[0x77]="F8",[0x78]="F9",[0x79]="F10",[0x7A]="F11",[0x7B]="F12",
    [0xBA]=";",[0xBB]="=",[0xBC]=",",[0xBD]="-",[0xBE]=".",[0xBF]="/",[0xC0]="`",
    [0xDB]="[",[0xDC]="\\",[0xDD]="]",[0xDE]="'",
}
for i = 0x30, 0x39 do VK_NAMES[i] = string.char(i) end
for i = 0x41, 0x5A do VK_NAMES[i] = string.char(i) end

local function vk_name(vk)
    if not vk or vk == 0 then return "None" end
    return VK_NAMES[vk] or ("0x%02X"):format(vk)
end

local PERSIST_KEYS = {}
do
    local session_only = { motion_freeze = true, noclip = true }
    for k, _ in pairs(C) do
        if not session_only[k] then PERSIST_KEYS[#PERSIST_KEYS + 1] = k end
    end
end

local cfg_dirty = false
local STICKY_CFG = "biorand_trainer_sticky.cfg"

local function cfg_save_sticky()
    local ok, file = pcall(io.open, STICKY_CFG, "w")
    if not ok or not file then return end
    for _, k in ipairs(PERSIST_KEYS) do
        local v = C[k]
        local t = type(v)
        if t == "boolean" then
            pcall(function() file:write(k .. "=" .. (v and "1" or "0") .. "\n") end)
        elseif t == "number" then
            pcall(function() file:write(k .. "=" .. tostring(v) .. "\n") end)
        elseif t == "table" and json then
            pcall(function()
                local encoded = json.dump_string(v)
                if encoded then file:write(k .. "=T:" .. encoded .. "\n") end
            end)
        end
    end
    pcall(function() file:close() end)
end

local function cfg_load_sticky()
    local ok, file = pcall(io.open, STICKY_CFG, "r")
    if not ok or not file then return false end
    local loaded = false
    for line in file:lines() do
        local key, raw = line:match("^([%w_]+)=(.+)$")
        if key and raw and C[key] ~= nil then
            local t = type(C[key])
            if t == "boolean" then
                C[key] = (raw == "1" or raw == "true")
                loaded = true
            elseif t == "number" then
                local n = tonumber(raw)
                if n then C[key] = n; loaded = true end
            elseif t == "table" and json and raw:sub(1, 2) == "T:" then
                pcall(function()
                    local decoded = json.load_string(raw:sub(3))
                    if type(decoded) == "table" then C[key] = decoded; loaded = true end
                end)
            end
        end
    end
    pcall(function() file:close() end)
    return loaded
end

local T
local cfg_last_save_err = nil

local function cfg_save()
    if json then
        local persisted = {}
        for _, k in ipairs(PERSIST_KEYS) do persisted[k] = C[k] end
        local ok, err = pcall(json.dump_file, CFG, persisted)
        if not ok then
            cfg_last_save_err = tostring(err)
            if log then log.warn("[Trainer] cfg_save JSON failed: " .. cfg_last_save_err) end
        else
            cfg_last_save_err = nil
        end
    end
    pcall(cfg_save_sticky)
    cfg_dirty = false
    if T then T.cfg_last_save_err = cfg_last_save_err end
end

local function cfg_flush()
    if not cfg_dirty then return end
    cfg_save()
end

local function cfg_load()
    local loaded_json = false
    if json then
        local ok, d = pcall(json.load_file, CFG)
        if ok and type(d) == "table" then
            for _, k in ipairs(PERSIST_KEYS) do
                if d[k] ~= nil and type(d[k]) == type(C[k]) then C[k] = d[k] end
            end
            loaded_json = true
        end
    end
    if not loaded_json then
        local sticky_ok = cfg_load_sticky()
        if sticky_ok and log then log.info("[Trainer] Settings loaded from sticky backup") end
    end
end
pcall(cfg_load)
C.motion_freeze = false
C.noclip = false

-- == Runtime State (NOT persisted) ==

local R = {
    tick         = 0,
    hooks_ok     = false,
    session_start = os.clock(),
    hp_ref       = nil,
    bookmark     = nil,
    frozen_pos   = nil,
    enemies      = {},
    total_enemies = 0,
    orig_speed   = nil,
    speed_factor = 1.0,
    speed_reset_frames = 0,
    save_slots   = {},
    save_time    = nil,
    items        = {},
    rank_data    = nil,
    area_name    = "",
    load_method  = nil,
    dev_scene    = "",
    dev_rotation = nil,
    item_indicators = {},
    item_last_scan  = 0,
    item_detail_cache = {},
    in_game        = false,
}

-- == Toast Notification System ==

local toast_list = {}

local function toast(msg, col)
    toast_list[#toast_list + 1] = {
        text = msg, color = col or 0xFFFFFFFF,
        time = os.clock(), duration = 2.5,
    }
    while #toast_list > 5 do table.remove(toast_list, 1) end
end

-- == Singleton Cache ==

local _s = {}

local function mgr(name)
    local o = _s[name]
    if o then if pcall(o.get_type_definition, o) then return o end; _s[name] = nil end
    local ok, inst = pcall(sdk.get_managed_singleton, name)
    if ok and inst then _s[name] = inst; return inst end
    return nil
end

-- == Player Accessors ==

local function pctx()
    local m = mgr("app.CharacterManager")
    if not m then return nil end
    local ok, c = pcall(m.call, m, "getPlayerContextRef")
    return ok and c or nil
end

local function php()
    local c = pctx()
    if not c then return nil end
    local ok, h = pcall(c.call, c, "get_HitPoint")
    return ok and h or nil
end

BACKEND_RE9.get_player_transform = function()
    local c = pctx()
    if not c then return nil end
    local ok, go = pcall(c.call, c, "get_GameObject")
    if not ok or not go then return nil end
    local ok2, xf = pcall(go.call, go, "get_Transform")
    return ok2 and xf or nil
end

BACKEND_RE8.get_player_transform = function()
    return RE8.player.transform
end

local function pxf()
    if is_supported("get_player_transform") then return BACKEND.get_player_transform() end
    return nil
end

local _sm_singleton = sdk.get_native_singleton("via.SceneManager")
local _sm_td = sdk.find_type_definition("via.SceneManager")

local function ppos()
    local xf = pxf()
    if not xf then return nil end
    local ok, p = pcall(xf.call, xf, "get_Position")
    if ok and p then
        local pp = R._pp
        if not pp then pp = {x=0,y=0,z=0}; R._pp = pp end
        pp.x, pp.y, pp.z = p.x, p.y, p.z
        return pp
    end
    return nil
end

local function get_scene()
    local scene = nil
    pcall(function()
        scene = sdk.call_native_func(_sm_singleton, _sm_td, "get_CurrentScene")
    end)
    return scene
end

BACKEND_RE9.get_player_hp = function()
    local h = php()
    if not h then return nil, nil end
    local c, m
    pcall(function() c = h:call("get_CurrentHitPoint") end)
    pcall(function() m = h:call("get_CurrentMaximumHitPoint") end)
    return c, m
end

BACKEND_RE8.get_player_hp = function()
    local dc = RE8.player.damage_controller
    if not dc then return nil, nil end
    local c, m
    pcall(function() c = dc:call("get_health") end)
    pcall(function() m = dc:call("get_maxHealth") end)
    return c, m
end

BACKEND_RE8.set_player_hp = function(value)
    local dc = RE8.player.damage_controller
    if not dc then return false end
    local max_hp = dc:call("get_maxHealth") or value
    return (pcall(dc.call, dc, "setHealth", value + 0.0, max_hp + 0.0))
end

local function hp_vals()
    if is_supported("get_player_hp") then return BACKEND.get_player_hp() end
    return nil, nil
end

local function get_enemy_list()
    local m = mgr("app.CharacterManager")
    if not m then return nil, 0 end
    local ok, el = pcall(m.call, m, "get_EnemyContextList")
    if not ok or not el then return nil, 0 end
    local ok2, n = pcall(el.call, el, "get_Count")
    if not ok2 or not n or n <= 0 then return el, 0 end
    return el, n
end

local function dist3(a, b)
    local dx, dy, dz = a.x - b.x, a.y - b.y, a.z - b.z
    return math.sqrt(dx*dx + dy*dy + dz*dz)
end

-- == Enemy Type Resolution (KindID) ==

local function get_kind_name(ctx)
    if not ctx then return nil end
    local ok, kind_obj = pcall(ctx.call, ctx, "get_KindID")
    if not ok or not kind_obj then return nil end
    local name = nil
    pcall(function()
        local s = kind_obj:ToString()
        if s and s ~= "" then name = tostring(s) end
    end)
    if name then return name end
    local val = nil
    pcall(function() val = tonumber(kind_obj:asValue()) end)
    if not val then pcall(function() val = tonumber(kind_obj) end) end
    if val then return string.format("Enemy_%d", val) end
    return nil
end

-- == Localized Character Names ==

local _msg_guid_method = nil
local _msg_get_method = nil
local _localized_cache = {}

pcall(function()
    local td = sdk.find_type_definition("via.gui.message")
    if td then
        _msg_guid_method = td:get_method("getGuidByName(System.String)")
        _msg_get_method  = td:get_method("get(System.Guid)")
    end
end)

local function get_localized_name(kind_obj)
    if not kind_obj then return nil end
    if not _msg_guid_method or not _msg_get_method then return nil end
    local val = nil
    pcall(function() val = tonumber(kind_obj:asValue()) end)
    if not val then return nil end
    if _localized_cache[val] ~= nil then
        return _localized_cache[val] or nil
    end
    local result = nil
    pcall(function()
        local cm = mgr("app.CharacterManager")
        if not cm then return end
        local config = cm:call("getCharacterConfiguration", kind_obj)
        if not config then return end
        local msg_config = config:call("get_CharacterMessageConfiguration")
        if not msg_config then return end
        local speaker_id = msg_config:call("get_SpeakerID")
        if not speaker_id then return end
        local speaker_str = tostring(speaker_id)
        if speaker_str == "" then return end
        local msg_name = speaker_str
        if not msg_name:find("CharaName_", 1, true) then
            msg_name = "CharaName_" .. msg_name
        end
        local guid = _msg_guid_method:call(nil, msg_name)
        if not guid then return end
        local text = _msg_get_method:call(nil, guid)
        if text then result = tostring(text) end
    end)
    _localized_cache[val] = result or false
    return result
end

-- == Rank / Dynamic Adjustment Data ==

local function fetch_rank_data()
    local data = {rank = nil, points = nil, e_dmg = nil, e_wince = nil, e_move = nil, p_dmg = nil,
                  ch_e_dmg = nil, ch_e_wince = nil, ch_e_move = nil, ch_p_dmg = nil, ch_r_point = nil}
    if IS_RE7 then
        pcall(function()
            local gm = sdk.get_managed_singleton("app.GameManager")
            if not gm then return end
            pcall(function() data.rank = gm:call("getGameRank") end)
            pcall(function() data.points = gm:get_field("RankPoint") end)
            pcall(function() data.difficulty = gm:get_field("GameDifficulty") end)
        end)
        return data
    end
    pcall(function()
        local rm = mgr("app.RankManager")
        if not rm then return end
        pcall(function() data.rank    = rm:call("getCurrentRank") end)
        pcall(function() data.e_dmg   = rm:call("getEnemyDamageFactor") end)
        pcall(function() data.e_wince = rm:call("getEnemyWinceFactor") end)
        pcall(function() data.e_move  = rm:call("getEnemyMoveFactor") end)
        pcall(function() data.p_dmg   = rm:call("getPlayerDamageFactor") end)
        pcall(function()
            local profile = rm:get_field("<ActiveRankProfile>k__BackingField")
            if profile then data.points = profile:call("get_RankPoints") end
        end)
        pcall(function()
            local cs = rm:get_field("<RankChapterSettings>k__BackingField")
            if cs and data.rank then
                pcall(function() data.ch_e_dmg   = cs:call("getEnemyDamageFactor", data.rank) end)
                pcall(function() data.ch_e_wince = cs:call("getEnemyWinceFactor", data.rank) end)
                pcall(function() data.ch_e_move  = cs:call("getEnemyMoveFactor", data.rank) end)
                pcall(function() data.ch_p_dmg   = cs:call("getPlayerDamageFactor", data.rank) end)
                pcall(function() data.ch_r_point = cs:call("getRankPointFactor", data.rank) end)
            end
        end)
    end)
    return data
end

-- == Player name via character context ==

local function player_name()
    if IS_RE8 or IS_RE7 then return "Ethan" end
    if IS_RE3 then
        local go = nil
        pcall(function()
            local pm = sdk.get_managed_singleton("offline.PlayerManager")
            if not pm then return end
            local pc = pm:call("get_CurrentPlayer")
            if pc then go = pc:call("get_GameObject") end
        end)
        if go then
            local n = ""
            pcall(function() n = tostring(go:call("get_Name") or "") end)
            if n:find("pl0000") or n:find("Jill") then return "Jill" end
            if n:find("pl2000") or n:find("Carlos") then return "Carlos" end
        end
        return "Player"
    end
    local c = pctx()
    if not c then return "Player" end
    local loc_name = nil
    pcall(function()
        local ok, kind_obj = pcall(c.call, c, "get_KindID")
        if ok and kind_obj then loc_name = get_localized_name(kind_obj) end
    end)
    if loc_name then return loc_name end
    local kn = get_kind_name(c)
    if kn then return kn end
    return "Player"
end

local function player_hp_level()
    local h = php()
    if not h then return nil, nil end
    local lv, mlv = nil, nil
    pcall(function() lv  = h:call("get_CurrentHitPointLevel") end)
    pcall(function() mlv = h:call("get_MaxHitPointLevel") end)
    return lv, mlv
end

-- == Friendly Enemy Names ==

local ENEMY_NAMES = {
    cp_B000 = "Zombie",
    cp_B001 = "Nurse",
    cp_B002 = "Chief",
    cp_B003 = "Singers",
    cp_B007 = "Lighter",
    cp_B050 = "Ghoul",
    cp_B051 = "Chainsaw Man",
    cp_B052 = "Blister",
    cp_B053 = "Harpon",
    cp_B060 = "Zombie",
    cp_B070 = "Zombie",
    cp_B004 = "Cleaner",
    cp_B006 = "Silent",
    cp_B600 = "Licker",
    cp_B700 = "Titan Spinner",
    cp_C100 = "Chunk",
    cp_C600 = "Elite Guards",
    cp_6010 = "The Commander",
    cp_C700 = "Spider",
    cp_B800 = "The Girl",
    cp_B801 = "The Girl",
    cp_B802 = "The Girl",
    cp_B803 = "The Girl",
    cp_B804 = "The Girl",
    cp_B805 = "The Girl",
}

local function friendly_name(raw)
    if not raw then return "Enemy" end
    return ENEMY_NAMES[raw] or raw
end

-- == Enemy Scanner ==

local function extract_go_guid(go)
    if not go then return nil end
    local guid = nil
    pcall(function()
        local s = go:call("ToString()")
        if s then
            guid = tostring(s):match("@([%x%-]+)%]$")
        end
    end)
    return guid
end

local function extract_go_addr(go)
    if not go then return nil end
    local path_id = nil
    pcall(function()
        local folder = go:call("get_Folder")
        if folder then
            local ts = folder:call("ToString()")
            if ts then
                local p = tostring(ts):match("%[(.+)%]$")
                if p then path_id = p; return end
            end
            local fpath = folder:call("get_Path")
            local name = go:call("get_Name")
            if fpath and fpath ~= "" and name then
                path_id = fpath .. "/" .. name
            elseif name then
                path_id = name
            end
        else
            local name = go:call("get_Name")
            if name then path_id = tostring(name) end
        end
    end)
    return path_id
end

local function extract_field_guid(obj, field_name)
    if not obj then return nil end
    local result = nil
    pcall(function()
        local raw = obj:get_field(field_name)
        if not raw then return end
        local ok, s = pcall(raw.call, raw, "ToString()")
        if ok and s then result = tostring(s) end
    end)
    return result
end

BACKEND_RE9.scan_enemies = function()
    local out = {}
    local el, n = get_enemy_list()
    if not el or n <= 0 then R.total_enemies = 0; return out end

    R.total_enemies = n
    local pp = ppos()
    for i = 0, n - 1 do
        pcall(function()
            local ctx = el:call("get_Item", i)
            if not ctx then return end
            local hp_obj = ctx:call("get_HitPoint")
            if not hp_obj then return end
            local is_dead = false
            pcall(function() is_dead = hp_obj:call("get_IsDead") end)
            local cur = hp_obj:call("get_CurrentHitPoint") or 0
            local mx  = hp_obj:call("get_CurrentMaximumHitPoint") or 0
            local lv, mlv = nil, nil
            pcall(function() lv  = hp_obj:call("get_CurrentHitPointLevel") end)
            pcall(function() mlv = hp_obj:call("get_MaxHitPointLevel") end)
            local kind = friendly_name(get_kind_name(ctx))
            local pos = nil
            pcall(function()
                local wp = ctx:call("get_Position")
                if wp then pos = {x = wp.x, y = wp.y, z = wp.z} end
            end)
            if not pos then
                pcall(function()
                    local go = ctx:call("get_GameObject")
                    if go then
                        local xf = go:call("get_Transform")
                        if xf then
                            local p = xf:call("get_Position")
                            if p then pos = {x = p.x, y = p.y, z = p.z} end
                        end
                    end
                end)
            end
            local dist = 0
            if pp and pos then dist = dist3(pos, pp) end
            if not pos then return end
            if cur <= 0 and mx <= 0 then return end

            local go_guid = nil
            local go_addr = nil
            local go_name = nil
            local enemy_type = nil
            local spawn_id = nil
            pcall(function()
                local go = ctx:call("get_GameObject")
                if not go then return end
                go_guid = extract_go_guid(go)
                go_addr = extract_go_addr(go)
                pcall(function() go_name = go:call("get_Name") end)
                pcall(function()
                    local ctx_td = ctx:get_type_definition()
                    if ctx_td then enemy_type = ctx_td:get_full_name() end
                end)
                pcall(function()
                    local num_comps = go:call("get_ComponentCount")
                    if not num_comps then return end
                    for ci = 0, num_comps - 1 do
                        pcall(function()
                            local comp = go:call("getComponent(System.Int32)", ci)
                            if not comp then return end
                            local comp_td = comp:get_type_definition()
                            if not comp_td then return end
                            local comp_name = comp_td:get_name()
                            if comp_name and comp_name:find("Spawn") then
                                local sid = extract_field_guid(comp, "_SpawnID")
                                if sid then spawn_id = sid end
                            end
                        end)
                    end
                end)
                if not spawn_id then
                    pcall(function()
                        spawn_id = extract_field_guid(ctx, "_SpawnID")
                    end)
                end
            end)
            if not enemy_type then
                pcall(function()
                    local kind_obj = ctx:call("get_KindID")
                    if kind_obj then
                        local tok, ts = pcall(kind_obj.call, kind_obj, "ToString()")
                        if tok and ts then
                            enemy_type = tostring(ts)
                        end
                    end
                end)
            end
            out[#out + 1] = {
                ctx = ctx, name = kind, hp = cur, mhp = mx, pos = pos, dist = dist,
                hp_obj = hp_obj, lv = lv, mlv = mlv, dead = is_dead,
                guid = go_guid, go_addr = go_addr, go_name = go_name, kind_type = enemy_type, spawn_id = spawn_id,
            }
        end)
    end
    table.sort(out, function(a, b) return a.dist < b.dist end)
    return out
end

BACKEND_RE8.scan_enemies = function()
    local out = {}
    local em = mgr("app.EnemyManager")
    if not em then R.total_enemies = 0; return out end
    local ok, list = pcall(em.call, em, "getActiveEnemy")
    if not ok or not list then R.total_enemies = 0; return out end
    local count = list:call("get_Count") or 0
    R.total_enemies = count
    local pp = ppos()
    for i = 0, count - 1 do
        pcall(function()
            local cfg = list:call("get_Item", i)
            local go = cfg and cfg:call("get_GameObject")
            if not go or RE8.is_merchant(go) then return end
            local dc = re8_enemy_damage_controller(go)
            if not dc then return end
            local cur = dc:call("get_health") or 0
            local mx = dc:call("get_maxHealth") or 0
            local is_dead = false
            pcall(function() is_dead = dc:call("get_isDead") end)
            local name = "?"
            pcall(function() name = go:call("get_Name") or "?" end)
            local pos = nil
            pcall(function()
                local xf = go:call("get_Transform")
                local p = xf and xf:call("get_Position")
                if p then pos = {x = p.x, y = p.y, z = p.z} end
            end)
            if not pos then return end
            local dist = pp and dist3(pos, pp) or 0
            out[#out + 1] = { go = go, name = name, hp = cur, mhp = mx, pos = pos, dist = dist, hp_obj = dc, dead = is_dead }
        end)
    end
    table.sort(out, function(a, b) return a.dist < b.dist end)
    return out
end

local function scan_enemies()
    if is_supported("scan_enemies") then return BACKEND.scan_enemies() end
    R.total_enemies = 0
    return {}
end

local function update_enemy_positions()
    local pp = ppos()
    for _, e in ipairs(R.enemies) do
        pcall(function()
            if IS_RE3 then
                if not e.go then return end
                if e.hp_obj then
                    local cur = nil
                    pcall(function() cur = e.hp_obj:get_field("CurrentHitPoint") end)
                    if cur == nil then pcall(function() cur = e.hp_obj:call("get_CurrentHitPoint") end) end
                    cur = tonumber(cur)
                    if cur ~= nil then e.hp = cur; e.dead = cur <= 0 end
                end
                local wp = nil
                pcall(function()
                    local xf = e.go:call("get_Transform")
                    if xf then wp = xf:call("get_Position") end
                end)
                if wp then
                    if not e.pos then e.pos = {x=0,y=0,z=0} end
                    e.pos.x, e.pos.y, e.pos.z = wp.x, wp.y, wp.z
                end
                if pp and e.pos then e.dist = dist3(e.pos, pp) end
                return
            end
            if IS_RE8 or IS_RE7 then
                if not e.go then return end
                if e.hp_obj then
                    pcall(function() e.dead = e.hp_obj:call("get_isDead") end)
                    pcall(function() e.hp  = e.hp_obj:call("get_health") or e.hp end)
                    pcall(function() e.mhp = e.hp_obj:call("get_maxHealth") or e.mhp end)
                end
                local wp = nil
                pcall(function()
                    local xf = e.go:call("get_Transform")
                    if xf then wp = xf:call("get_Position") end
                end)
                if wp then
                    if not e.pos then e.pos = {x=0,y=0,z=0} end
                    e.pos.x, e.pos.y, e.pos.z = wp.x, wp.y, wp.z
                end
                if pp and e.pos then e.dist = dist3(e.pos, pp) end
                return
            end
            if not e.ctx then return end
            if e.hp_obj then
                pcall(function() e.dead = e.hp_obj:call("get_IsDead") end)
                pcall(function() e.hp  = e.hp_obj:call("get_CurrentHitPoint") or e.hp end)
                pcall(function() e.mhp = e.hp_obj:call("get_CurrentMaximumHitPoint") or e.mhp end)
            end
            local wp = nil
            pcall(function() wp = e.ctx:call("get_Position") end)
            if not wp then
                pcall(function()
                    local go = e.ctx:call("get_GameObject")
                    if go then
                        local xf = go:call("get_Transform")
                        if xf then wp = xf:call("get_Position") end
                    end
                end)
            end
            if wp then
                if not e.pos then e.pos = {x=0,y=0,z=0} end
                e.pos.x, e.pos.y, e.pos.z = wp.x, wp.y, wp.z
            end
            if pp and e.pos then e.dist = dist3(e.pos, pp) end
        end)
    end
end

-- == Shared context table (T) ==

T = {
    C = C,
    R = R,
    CFG = CFG,
    TITLE = TITLE,
    PERSIST_KEYS = PERSIST_KEYS,
    cfg_dirty = false,
    cfg_last_save_err = nil,
    toast_list = toast_list,

    mgr = mgr,
    toast = toast,
    vk_name = vk_name,
    cfg_save = cfg_save,
    cfg_flush = cfg_flush,

    php = php,
    pctx = pctx,
    ppos = ppos,
    pxf = pxf,
    get_scene = get_scene,
    hp_vals = hp_vals,
    player_name = player_name,
    player_hp_level = player_hp_level,

    scan_enemies = scan_enemies,
    get_kind_name = get_kind_name,
    get_enemy_list = get_enemy_list,
    fetch_rank_data = fetch_rank_data,
    extract_go_guid = extract_go_guid,
    extract_go_addr = extract_go_addr,
    extract_field_guid = extract_field_guid,
    dist3 = dist3,

    hk_listening = nil,
}


function T.cfg_touch()
    cfg_dirty = true
end

do
    local function has_type(name)
        return sdk.find_type_definition(name) ~= nil
    end

    local function has_method(type_name, method_name)
        local td = sdk.find_type_definition(type_name)
        return td ~= nil and td:get_method(method_name) ~= nil
    end

    local function has_field(type_name, field_name)
        local td = sdk.find_type_definition(type_name)
        return td ~= nil and td:get_field(field_name) ~= nil
    end

    local requirements = {
        god_mode = function() return is_supported("god_on") end,
        hp_lock = function() return IS_RE9 or is_supported("set_player_hp") end,
        stealth = function()
            if IS_RE8 then return has_method("app.EnemyThinkBase", "sensorOff") end
            if IS_RE7 then return has_type("app.AI.AIVisionSensor") or has_method("app.EnemyThinkBase", "updateTarget") end
            return has_type("app.TargetSensor") or has_type("app.FindStateController")
        end,
        player_speed = function() return IS_RE7 or is_supported("get_player_layer") end,
        warp = function() return is_supported("set_player_position") end,
        noclip = function() return is_supported("nc_resolve") end,
        perspective = function() return IS_RE9 end,
        enemy_scan = function() return is_supported("scan_enemies") end,
        enemy_rank = function() return IS_RE9 or IS_RE7 end,
        one_hit_kill = function() return IS_RE7 or is_supported("scan_enemies") end,
        no_recoil = function()
            if IS_RE7 then return has_method("app.WeaponGun", "get_recoilXAngle") end
            return has_type("app.CameraRecoilController") or has_type("app.CameraAimShakeController")
        end,
        no_sway = function()
            if IS_RE7 then return has_method("app.PlayerCamera", "updateCameraShakeValue") end
            return has_type("app.CameraSystem")
        end,
        damage_numbers = function() return IS_RE7 end,
        infinite_ammo = function() return IS_RE7 or is_supported("arsenal_tick") end,
        melee_durability = function() return IS_RE9 end,
        consumables = function() return IS_RE9 end,
        unlock_recipes = function()
            return has_type("app.GuiCraftRecipe") or has_method("app.ItemManager", "isSealCraftRecipe")
        end,
        remote_storage = function() return IS_RE9 or is_supported("toggle_remote_storage") end,
        freeze_enemies = function() return is_supported("each_freezable_enemy") end,
        enemy_speed = function()
            if IS_RE7 then return has_method("app.EnemyActionController", "get_latestAnimationSpeedRateForRank") end
            return has_method("app.CharacterManager", "get_EnemyContextList")
        end,
        map_reveal = function()
            if IS_RE7 then return has_method("app.MapManager", "set_MapFullOpen") end
            return has_method("app.structure.MapIconStatus", "get_IsDiscovered")
        end,
        highlight_items = function()
            if IS_RE7 then return has_method("app.GameManager", "megusuriStart") end
            return has_type("app.InteractUtil") or has_type("app.InteractTriggerKeyInput")
                or has_type("app.InteractTriggerInScreen")
        end,
        film_grain = function()
            if IS_RE7 then return has_type("app.FilmGrainController") end
            return has_type("app.RenderingManager")
        end,
        difficulty = function() return IS_RE9 or is_supported("difficulty_rows") end,
        game_speed = function() return has_method("via.Application", "set_GlobalSpeed") end,
        skip_cutscenes = function() return is_supported("cutscene_tick") end,
        clear_points = function()
            return IS_RE9 or has_field("app.AchievementManager", "_TotalClearPoint")
                or has_type("app.RecordManager") or has_type("app.BonusManager") or has_type("app.GameDataManager")
        end,
        playtime = function() return has_type("app.GameClock") or is_supported("game_timers") end,
        camera_pan = function() return has_type("app.TPSCameraPositionCalc") end,
        bonus_unlocks = function() return has_type("app.EXShopManager") or has_type("app.BonusManager") end,
        re8_unlock_all = function() return IS_RE8 and has_type("app.CPManager") end,
        challenges = function()
            return IS_RE9 or has_field("app.AchievementManager", "_ContextViewList")
                or has_field("app.AchievementManager", "_SynergyList")
        end,
        unlimited_saves = function()
            if IS_RE7 then return has_method("app.SaveDataManager", "isHardModeSubTape") end
            return has_type("app.SaveServiceManagerBehaviorApp")
        end,
        save_slots = function() return is_supported("refresh_saves") end,
        save_to_slot = function() return is_supported("do_save") end,
        area_name = function() return has_type("app.GuiSaveLoadModel") or is_supported("scan_area_name") end,
        object_editor = function() return reframework.get_object_explorer ~= nil end,
    }

    local resolved = {}

    function T.feature(name)
        local known = resolved[name]
        if known == nil then
            local ok, available = pcall(requirements[name])
            known = ok and available == true
            resolved[name] = known
        end
        return known
    end
end

local QUICK_SAVE_CAT = 3
local reports_async
local refresh_saves

local RE7

-- == Features ==
do
local C, R = T.C, T.R
local mgr, toast, php, pctx, ppos, pxf, hp_vals = T.mgr, T.toast, T.php, T.pctx, T.ppos, T.pxf, T.hp_vals
local get_scene = T.get_scene
local scan_enemies, get_kind_name = T.scan_enemies, T.get_kind_name
local cfg_save, cfg_flush = T.cfg_save, T.cfg_flush
local dist3 = T.dist3

-- == God Mode ==

local GOD_MODE_REQ_KEY = "BioRandTrainer_God"
local _bool_holder_td = sdk.find_type_definition("app.ReferenceCountBoolRequestHolder")
local _bool_holder_ctor = _bool_holder_td and _bool_holder_td:get_method(".ctor(System.Int32)")

local function get_or_create_bool_holder(h, field_name, setter_name)
    local holder = nil
    pcall(function() holder = h:get_field(field_name) end)
    if holder then return holder end
    if not _bool_holder_td or not _bool_holder_ctor then return nil end
    local ok = pcall(function()
        local fresh = sdk.create_instance("app.ReferenceCountBoolRequestHolder", false)
        if not fresh then return end
        _bool_holder_ctor:call(fresh, 4)
        h:call(setter_name, fresh)
        holder = fresh
    end)
    if not ok then return nil end
    return holder
end

local function set_ref_count_bool(h, field_name, setter_name, enable)
    pcall(function()
        local holder = get_or_create_bool_holder(h, field_name, setter_name)
        if not holder then return end
        if enable then
            holder:call("request", GOD_MODE_REQ_KEY, true)
        else
            holder:call("clear", GOD_MODE_REQ_KEY)
        end
    end)
end

local _hit_controller_type = sdk.typeof("app.HitController")

local function get_player_hit_controller()
    local c = pctx()
    if not c then return nil end
    local ok, go = pcall(c.call, c, "get_GameObject")
    if not ok or not go then return nil end
    local ok2, hc = pcall(go.call, go, "getComponent(System.Type)", _hit_controller_type)
    return ok2 and hc or nil
end

BACKEND_RE9.god_on = function()
    local h = php()
    if not h then return end
    R.hp_ref = h
    pcall(h.call, h, "set_Invincible", true)
    set_ref_count_bool(h, "<NoDamage>k__BackingField", "set_NoDamage", true)
    set_ref_count_bool(h, "<NoDeath>k__BackingField", "set_NoDeath", true)
    pcall(h.call, h, "setNoDieCharacter", true)
    pcall(function()
        local hc = get_player_hit_controller()
        if hc then hc:call("set_IsInvincible", true) end
    end)
    pcall(function()
        local c = h:call("get_CurrentHitPoint")
        local m = h:call("get_CurrentMaximumHitPoint")
        if c and m and m > 0 and c < m then
            local ok = pcall(h.call, h, "resetHitPoint", m)
            if not ok then
                local delta = m - c
                if delta > 0 then
                    pcall(h.call, h, "recovery", delta, 0)
                end
            end
        end
    end)
end

BACKEND_RE9.god_off = function()
    local h = R.hp_ref or php()
    if not h then return end
    pcall(h.call, h, "set_Invincible", false)
    set_ref_count_bool(h, "<NoDamage>k__BackingField", "set_NoDamage", false)
    set_ref_count_bool(h, "<NoDeath>k__BackingField", "set_NoDeath", false)
    pcall(h.call, h, "setNoDieCharacter", false)
    pcall(function()
        local hc = get_player_hit_controller()
        if hc then hc:call("set_IsInvincible", false) end
    end)
end

BACKEND_RE8.god_on = function()
    RE8.god_active = true
    pcall(function()
        local dc = RE8.player.damage_controller
        if not dc then return end
        local max_hp = dc:call("get_maxHealth")
        if max_hp and max_hp > 0 then dc:call("setHealth", max_hp, max_hp) end
    end)
end

BACKEND_RE8.god_off = function()
    RE8.god_active = false
end

local function god_on()
    if is_supported("god_on") then BACKEND.god_on() end
end

local function god_off()
    if is_supported("god_off") then BACKEND.god_off() end
end

-- == One-Hit Kill (HP suppression) ==

T.OHK_HP = 2

local function enemy_hp_get(h)
    if is_supported("enemy_hp_get") then return BACKEND.enemy_hp_get(h) end
    return h:call("get_CurrentHitPoint")
end

local function enemy_hp_set(h, v)
    if is_supported("enemy_hp_set") then return BACKEND.enemy_hp_set(h, v) end
    h:call("set_CurrentHitPoint", v)
end

BACKEND_RE8.enemy_hp_get = function(dc)
    return dc:call("get_health")
end

BACKEND_RE8.enemy_hp_set = function(dc, v)
    dc:call("setHealth", v + 0.0, (dc:call("get_maxHealth") or v) + 0.0)
end

local function ohk_tick()
    if not C.ohk then return end
    R.ohk_orig_hp = R.ohk_orig_hp or {}
    for _, e in ipairs(R.enemies) do
        if not e.dead and e.hp_obj then
            pcall(function()
                local addr = e.hp_obj:get_address()
                local cur = enemy_hp_get(e.hp_obj)
                if not cur or cur <= T.OHK_HP then return end
                if addr and R.ohk_orig_hp[addr] == nil then
                    R.ohk_orig_hp[addr] = cur
                end
                enemy_hp_set(e.hp_obj, T.OHK_HP)
                e.hp = T.OHK_HP
            end)
        end
    end
end

local function ohk_off()
    local store = R.ohk_orig_hp
    R.ohk_orig_hp = nil
    if not store then return end
    for _, e in ipairs(R.enemies) do
        if not e.dead and e.hp_obj then
            pcall(function()
                local addr = e.hp_obj:get_address()
                local orig = addr and store[addr]
                if not orig then return end
                local cur = enemy_hp_get(e.hp_obj)
                if cur and cur <= T.OHK_HP then
                    enemy_hp_set(e.hp_obj, orig)
                    e.hp = orig
                end
            end)
        end
    end
end

-- == Player Speed (motion layer + MovementDriver hook) ==

local _motion_type = sdk.typeof("via.motion.Motion")

BACKEND_RE9.get_player_layer = function()
    local ctx = pctx()
    if not ctx then return nil end
    local go = ctx:call("get_GameObject")
    if not go then return nil end
    local mot = _motion_type and go:call("getComponent(System.Type)", _motion_type)
    if not mot then return nil end
    return mot:call("getLayer", 0)
end

BACKEND_RE8.get_player_layer = function()
    local go = RE8.player.go
    if not go then return nil end
    local mot = _motion_type and go:call("getComponent(System.Type)", _motion_type)
    if not mot then return nil end
    return mot:call("getLayer", 0)
end

local function get_player_layer()
    if is_supported("get_player_layer") then return BACKEND.get_player_layer() end
    return nil
end

local function get_motion_type()
    local layer = get_player_layer()
    if not layer then return nil end
    local node = layer:call("get_HighestWeightMotionNode")
    if not node then return nil end
    local name = node:call("get_MotionName")
    if not name then return nil end
    local lower = name:lower()
    if lower:find("attack") or lower:find("finish") or lower:find("execution") then return nil end
    if lower:find("walk") then return "walk" end
    if lower:find("run")  then return "run"  end
    return nil
end

-- == Onimusha backend (WIP) ==
local oni = {}
function oni.info()
    local pm = mgr("app.PlayerManager")
    if not pm then return nil end
    local ok, info = pcall(pm.call, pm, "getControllingPlayerInfo")
    return ok and info or nil
end
function oni.go()
    local info = oni.info()
    if not info then return nil end
    local ok, go = pcall(info.call, info, "get_Object")
    return ok and go or nil
end
function oni.hm()
    local info = oni.info()
    if not info then return nil end
    local ok, ctx = pcall(info.call, info, "get_Context")
    if not ok or not ctx then return nil end
    local okc, chara = pcall(ctx.call, ctx, "get_Chara")
    if not okc or not chara then return nil end
    local okh, hm = pcall(chara.call, chara, "get_HealthManager")
    return okh and hm or nil
end

BACKEND_ONIMUSHA.get_player_transform = function()
    local go = oni.go()
    if not go then return nil end
    local ok, xf = pcall(go.call, go, "get_Transform")
    return ok and xf or nil
end

BACKEND_ONIMUSHA.get_player_hp = function()
    local hm = oni.hm()
    if not hm then return nil, nil end
    local c, m
    pcall(function() c = hm:call("get_Health") end)
    pcall(function() m = hm:call("get_MaxHealth") end)
    return c, m
end

BACKEND_ONIMUSHA.set_player_hp = function(value)
    local hm = oni.hm()
    if not hm then return false end
    return (pcall(hm.call, hm, "setHealth", value))
end

BACKEND_ONIMUSHA.get_player_layer = function()
    local go = oni.go()
    if not go then return nil end
    local mot = _motion_type and go:call("getComponent(System.Type)", _motion_type)
    if not mot then return nil end
    return mot:call("getLayer", 0)
end

BACKEND_ONIMUSHA.set_player_position = function(xf, pos)
    if not xf or not pos then return end
    pcall(xf.call, xf, "set_Position", pos)
end

BACKEND_ONIMUSHA.nc_resolve = function()
    local go = oni.go()
    if not go then return nil, nil end
    local xf, cc
    pcall(function() xf = go:call("get_Transform") end)
    pcall(function()
        cc = go:call("getComponent(System.Type)", sdk.typeof("via.physics.CharacterController"))
    end)
    return xf, cc, go
end

BACKEND_ONIMUSHA.scan_enemies = function()
    local out = {}
    local sm = mgr("app.SetManager")
    if not sm then R.total_enemies = 0; return out end
    local okl, list = pcall(sm.call, sm, "getContextHolders(app.cContextIDInfo.OBJECT_TYPE)", 1)
    if not okl or not list then R.total_enemies = 0; return out end
    local okn, n = pcall(list.call, list, "get_Count")
    if not okn or not n or n <= 0 then R.total_enemies = 0; return out end
    local pp = ppos()
    local shown = 0
    for i = 0, n - 1 do
        pcall(function()
            local h = list:call("get_Item", i)
            if not h then return end
            local body = h:call("get_Body")
            if not body then return end
            local chara = h:call("get_Chara")
            local hm = chara and chara:call("get_HealthManager")
            if not hm then return end
            local cur = hm:call("get_Health") or 0
            local mx  = hm:call("get_MaxHealth") or 0
            if cur <= 0 and mx <= 0 then return end
            local dead = false
            pcall(function() dead = chara:call("isDead") end)
            local xf = body:call("get_Transform")
            local p = xf and xf:call("get_Position")
            if not p then return end
            local pos = { x = p.x, y = p.y, z = p.z }
            local nm = body:call("get_Name") or "Enemy"
            out[#out + 1] = {
                ctx = h, name = nm, hp = cur, mhp = mx, pos = pos,
                dist = pp and dist3(pos, pp) or 0,
                hp_obj = hm, dead = dead, go_name = nm,
            }
            shown = shown + 1
        end)
    end
    R.total_enemies = shown
    table.sort(out, function(a, b) return a.dist < b.dist end)
    return out
end

-- == RE3 backend ==
if IS_RE3 then

local RE3_KIND_NAMES = {
    [4]  = "Zombie",
    [5]  = "Zombie Dog",
    [6]  = "Licker",
    [7]  = "Hunter",
    [18] = "Nemesis",
}

local function re3_to_int(v)
    if v == nil then return nil end
    if type(v) == "number" then return math.tointeger(v) or v end
    local n = tonumber(v)
    if n then return math.tointeger(n) or n end
    local ok, s = pcall(tostring, v)
    if ok then n = tonumber(s); if n then return math.tointeger(n) or n end end
    return nil
end

local re3 = {}

function re3.player_go()
    local go = nil
    pcall(function()
        local pm = sdk.get_managed_singleton("offline.PlayerManager")
        if not pm then return end
        local pc = pm:call("get_CurrentPlayer")
        if pc then go = pc:call("get_GameObject") end
    end)
    if not go then
        pcall(function()
            local cm = sdk.get_managed_singleton("app.CharacterManager")
            if not cm then return end
            local ctx = cm:call("getPlayerContextRef")
            if not ctx then ctx = cm:call("get_PlayerContextFast") end
            if ctx then go = ctx:call("get_GameObject") end
        end)
    end
    return go
end

local function re3_hitpoint_read(hpc)
    if not hpc then return nil end
    local hp = nil
    pcall(function() hp = hpc:get_field("CurrentHitPoint") end)
    if hp == nil then pcall(function() hp = hpc:call("get_CurrentHitPoint") end) end
    return re3_to_int(hp)
end

local function re3_hitpoint_max(hpc)
    if not hpc then return nil end
    local m = nil
    pcall(function() m = hpc:get_field("MaximumHitPoint") end)
    if m == nil then pcall(function() m = hpc:get_field("MaxHitPoint") end) end
    if m == nil then pcall(function() m = hpc:call("get_MaximumHitPoint") end) end
    if m == nil then pcall(function() m = hpc:call("get_MaxHitPoint") end) end
    return re3_to_int(m)
end

local function re3_hp_controller(go)
    if not go then return nil end
    local rt = sdk.typeof("offline.HitPointController")
    if not rt then return nil end
    local hpc = nil
    pcall(function() hpc = go:call("getComponent(System.Type)", rt) end)
    return hpc
end

local re3_ctx_escape_pfx = "offline.escape.enemy."
local re3_ctx_enemy_pfx  = "offline.enemy."
local function re3_enemy_context_type(go)
    if not go then return nil end
    local result = nil
    pcall(function()
        local comps = go:call("get_Components")
        if not comps then return end
        local n = comps:call("get_Count") or 0
        for i = 0, n - 1 do
            if result then break end
            pcall(function()
                local c = comps:call("get_Item", i)
                local td = c and c:get_type_definition()
                if not td then return end
                local fname = td:get_full_name() or ""
                local s, matched = fname, false
                if fname:sub(1, #re3_ctx_escape_pfx) == re3_ctx_escape_pfx then
                    s = fname:sub(#re3_ctx_escape_pfx + 1); matched = true
                elseif fname:sub(1, #re3_ctx_enemy_pfx) == re3_ctx_enemy_pfx then
                    s = fname:sub(#re3_ctx_enemy_pfx + 1); matched = true
                end
                if matched and s:sub(-7) == "Context" then result = s:sub(1, -8) end
            end)
        end
    end)
    return result
end

BACKEND_RE3.get_player_transform = function()
    local go = re3.player_go()
    if not go then return nil end
    local ok, xf = pcall(go.call, go, "get_Transform")
    return ok and xf or nil
end

BACKEND_RE3.get_player_hp = function()
    local hpc = re3_hp_controller(re3.player_go())
    local cur = re3_hitpoint_read(hpc)
    if cur == nil then return nil, nil end
    local mx = re3_hitpoint_max(hpc)
    return cur, (mx or cur)
end

BACKEND_RE3.set_player_position = function(xf, pos)
    if not xf or not pos then return end
    pcall(xf.call, xf, "set_Position", pos)
end

BACKEND_RE3.scan_enemies = function()
    local out = {}
    local scene = get_scene()
    local rt = sdk.typeof("offline.EnemyController")
    if not scene or not rt then R.total_enemies = 0; return out end
    local comps = nil
    pcall(function() comps = scene:call("findComponents(System.Type)", rt) end)
    if not comps then R.total_enemies = 0; return out end
    local n = comps:call("get_Count") or 0
    R.total_enemies = n
    local pp = ppos()
    local seen = {}
    for i = 0, math.min(n - 1, 150) do
        pcall(function()
            local comp = comps:call("get_Item", i)
            if not comp then return end
            local addr = comp:get_address()
            if seen[addr] then return end
            seen[addr] = true
            local go = comp:call("get_GameObject")
            if not go then return end
            local xf = go:call("get_Transform")
            local p = xf and xf:call("get_Position")
            if not p then return end
            local pos = { x = p.x, y = p.y, z = p.z }
            local hpc = re3_hp_controller(go)
            local cur = re3_hitpoint_read(hpc)
            local mx = re3_hitpoint_max(hpc)
            local kind_id = nil
            pcall(function() kind_id = re3_to_int(comp:call("get_KindID")) end)
            local kind = (kind_id ~= nil) and (RE3_KIND_NAMES[kind_id] or ("Kind:" .. tostring(kind_id))) or "Enemy"
            local spawn_id = nil
            pcall(function() spawn_id = extract_field_guid(comp, "ContextGUID") end)
            local go_guid = extract_go_guid(go)
            local go_addr = extract_go_addr(go)
            local go_name = nil
            pcall(function() go_name = tostring(go:call("get_Name") or "?") end)
            out[#out + 1] = {
                go = go, name = kind, hp = cur or 0, mhp = mx or 0, pos = pos,
                dist = pp and dist3(pos, pp) or 0, hp_obj = hpc,
                dead = (cur ~= nil and cur <= 0),
                guid = go_guid, go_addr = go_addr, go_name = go_name,
                kind_type = re3_enemy_context_type(go) or kind, spawn_id = spawn_id,
            }
        end)
    end
    table.sort(out, function(a, b) return a.dist < b.dist end)
    return out
end

BACKEND_RE3.scan_chapter = function()
    local scene_name = "(unknown)"
    pcall(function()
        local scene = get_scene()
        if not scene then return end
        local nm = nil
        pcall(function() nm = tostring(scene:call("get_Name") or "") end)
        if not nm or nm == "" or nm == "nil" then
            local s = tostring(scene)
            nm = s:match("%[(.-)@") or ""
        end
        if nm and nm ~= "" and nm ~= "nil" then scene_name = nm end
    end)

    local map_id = nil
    pcall(function()
        local em = sdk.get_managed_singleton("offline.EnemyManager")
        if not em then return end
        for _, field in ipairs({
            "<LastPlayerStaySceneID>k__BackingField", "LastPlayerStaySceneID",
            "<LastPlayerStayMapID>k__BackingField", "LastPlayerStayMapID",
        }) do
            local v = nil
            pcall(function() v = em:get_field(field) end)
            local n = re3_to_int(v)
            if n ~= nil then map_id = n; break end
        end
    end)

    local flow_parts = {}
    pcall(function()
        local ssm = sdk.get_managed_singleton("offline.gamemastering.ScenarioSequenceManager")
        if not ssm then return end
        local list = nil
        pcall(function() list = ssm:get_field("_ScenarioControllerList") end)
        if not list then return end
        local n = list:call("get_Count") or 0
        local brt = sdk.typeof("via.behaviortree.BehaviorTree")
        for i = 0, math.min(n - 1, 64) do
            pcall(function()
                local ctrl = list:call("get_Item", i)
                local go = ctrl and ctrl:call("get_GameObject")
                if not go then return end
                local nm = tostring(go:call("get_Name") or "?")
                local bt = nil
                if brt then
                    local btcomp = go:call("getComponent(System.Type)", brt)
                    if btcomp then pcall(function() bt = btcomp:call("getCurrentNodeName", 0) end) end
                end
                flow_parts[#flow_parts + 1] = bt and (nm .. ": " .. tostring(bt)) or nm
            end)
        end
    end)

    R.chapter_info = {
        scene = scene_name,
        chapter_name = map_id and ("MapID " .. tostring(map_id)) or nil,
        progress = map_id,
        scenario_time = nil,
        is_main_game = true,
        level_progress = (#flow_parts > 0) and table.concat(flow_parts, ", ") or nil,
        level_progress_name = nil,
    }
    return R.chapter_info
end

end


local function set_layer_speed(spd)
    local layer = get_player_layer()
    if layer then pcall(layer.call, layer, "set_Speed", spd) end
end

local function reset_speed()
    R.speed_factor = 1.0
    R.speed_reset_frames = 10
    set_layer_speed(1.0)
end

pcall(function()
    local td = sdk.find_type_definition("app.MovementDriver")
    local m = td and td:get_method("getMoveSpeed")
    if m then
        sdk.hook(m, function(args) return sdk.PreHookResult.CALL_ORIGINAL end, function(ret)
            if not C.player_speed_on or R.speed_factor == 1.0 then return ret end
            local v = sdk.to_float(ret)
            return v and sdk.float_to_ptr(v * R.speed_factor) or ret
        end)
    else
        log.warn("[Trainer] Could not find app.MovementDriver:getMoveSpeed")
    end
end)

re.on_pre_application_entry("LateUpdateBehavior", function()
    if not C.player_speed_on then
        if R.speed_factor ~= 1.0 then reset_speed() end
        if R.speed_reset_frames > 0 then
            set_layer_speed(1.0)
            R.speed_reset_frames = R.speed_reset_frames - 1
        end
        return
    end
    if IS_RE7 then
        R.speed_factor = C.player_speed
        return
    end
    if IS_RE8 or IS_ONIMUSHA then
        R.speed_factor = C.player_speed
        set_layer_speed(C.player_speed)
        return
    end
    local ok, move_type = pcall(get_motion_type)
    if not ok then return end
    if move_type then
        local spd = (move_type == "walk") and C.walk_speed or C.run_speed
        R.speed_factor = spd
        set_layer_speed(spd)
    else
        reset_speed()
    end
end)

-- == Arsenal (Infinite Ammo / Melee) ==

BACKEND_RE9.arsenal_tick = function()
    local im = mgr("app.ItemManager")
    if not im then return end
    if C.inf_ammo then
        pcall(function() im:set_field("_InfinityGun", true) end)
        pcall(function() im:set_field("_InfinityRocketLauncher", true) end)
    end
    if C.inf_melee or C.inf_durability then
        pcall(function() im:set_field("_InfinityAxe", true) end)
        pcall(function() im:set_field("_InfinityAxeHandle", true) end)
    end
end

BACKEND_RE9.arsenal_off = function()
    local im = mgr("app.ItemManager")
    if not im then return end
    pcall(function() im:set_field("_InfinityGun", false) end)
    pcall(function() im:set_field("_InfinityRocketLauncher", false) end)
    pcall(function() im:set_field("_InfinityAxe", false) end)
    pcall(function() im:set_field("_InfinityAxeHandle", false) end)
end

BACKEND_RE8.arsenal_tick = function()
    if not C.inf_ammo then return end
    RE8.throwable_scan_tick = (RE8.throwable_scan_tick or 0) + 1
    if RE8.throwable_scan_tick % 15 ~= 1 then return end
    local im = mgr("app.InventoryManager")
    local inv = im and im:call("get_activeInventory")
    local items = inv and inv:get_field("<items>k__BackingField")
    if not items then return end
    local thr = sdk.find_type_definition("app.WeaponThrowableCore")
    for i = 0, (items:call("get_Count") or 0) - 1 do
        pcall(function()
            local it = items:call("get_Item", i)
            if not (it and it:get_type_definition():is_a(thr)) then return end
            local work = it:get_field("<work>k__BackingField")
            local id = work and work:get_field("ItemID")
            if id then RE8.throwable_ids[id] = true end
        end)
    end
end

local function arsenal_tick()
    if is_supported("arsenal_tick") then BACKEND.arsenal_tick() end
end

local function arsenal_off()
    if is_supported("arsenal_off") then BACKEND.arsenal_off() end
end

-- == Enemy Control ==

BACKEND_RE9.kill_all = function()
    local targets = #R.enemies > 0 and R.enemies or scan_enemies()
    local n = 0
    for _, e in ipairs(targets) do
        pcall(function()
            local h = e.ctx:call("get_HitPoint")
            if h and h:call("get_IsEnable") then h:call("set_CurrentHitPoint", 0); n = n + 1 end
        end)
    end
    log.info(("[Trainer] Killed %d"):format(n))
end

function RE8.each_active_enemy(visit)
    local em = mgr("app.EnemyManager")
    if not em then return end
    local ok, list = pcall(em.call, em, "getActiveEnemy")
    if not ok or not list then return end
    for i = 0, (list:call("get_Count") or 0) - 1 do
        pcall(function()
            local cfg = list:call("get_Item", i)
            local go = cfg and cfg:call("get_GameObject")
            if go then visit(go) end
        end)
    end
end

BACKEND_RE8.kill_all = function()
    local n = 0
    RE8.each_active_enemy(function(go)
        if RE8.is_merchant(go) then return end
        local dc = re8_enemy_damage_controller(go)
        if not dc then return end
        dc:call("setHealth", 0, dc:call("get_maxHealth") or 0)
        n = n + 1
    end)
    log.info(("[Trainer] Killed %d"):format(n))
end

local function kill_all()
    if is_supported("kill_all") then BACKEND.kill_all() end
end

local held_enemies = {}

local function release_enemy(addr)
    local held = held_enemies[addr]
    if not held then return end
    held_enemies[addr] = nil
    if held.layer and sdk.is_managed_object(held.layer) then
        pcall(held.layer.call, held.layer, "set_Speed", held.speed)
    end
end

local function release_all_enemies()
    for addr in pairs(held_enemies) do release_enemy(addr) end
end

local function hold_enemy(go, exempt)
    local ok, addr = pcall(go.get_address, go)
    if not ok then return end
    if exempt then release_enemy(addr); return end
    local motion = go:call("getComponent(System.Type)", _motion_type)
    local layer = motion and motion:call("getLayer", 0)
    if not layer then return end
    local held = held_enemies[addr]
    if not held then
        local speed = layer:call("get_Speed")
        held = { speed = (speed and speed > 0) and speed or 1.0 }
        held_enemies[addr] = held
    end
    held.layer = layer
    layer:call("set_Speed", 0.0)
end

BACKEND_RE9.each_freezable_enemy = function(visit)
    for _, e in ipairs(R.enemies) do
        pcall(function()
            local go = e.ctx:call("get_GameObject")
            if go then visit(go, false) end
        end)
    end
end

BACKEND_RE9.freeze_blocked = function()
    local mediator = mgr("app.TimelineEventMediator")
    return mediator ~= nil and mediator:call("get_IsPlayingCutScene") == true
end

BACKEND_RE8.each_freezable_enemy = function(visit)
    RE8.each_active_enemy(function(go)
        visit(go, RE8.is_merchant(go) or RE8.in_scripted_event(go))
    end)
end

BACKEND_RE8.freeze_blocked = function()
    local player = RE8.player.go
    if player and RE8.in_scripted_event(player) then return true end
    local status = RE8.player.status
    if not status or not sdk.is_managed_object(status) then return false end
    local ok, in_event = pcall(status.call, status, "get_isEventActionActive")
    if ok and in_event == true then return true end
    local ok_input, input_taken = pcall(status.call, status, "get_isIgnoreInputByEvent")
    return ok_input and input_taken == true
end

local function freeze_blocked()
    if not is_supported("freeze_blocked") then return false end
    local ok, blocked = pcall(BACKEND.freeze_blocked)
    return ok and blocked == true
end

local function freeze_enemies()
    if not is_supported("each_freezable_enemy") then return end
    local blocked = C.motion_freeze and freeze_blocked()
    R.freeze_paused = blocked
    R.freeze_active = C.motion_freeze and not blocked
    if R.freeze_active then
        BACKEND.each_freezable_enemy(hold_enemy)
    else
        release_all_enemies()
    end
end

T.forget_frozen_enemies = function()
    held_enemies = {}
    R.freeze_active = false
end

local function re8_stealth_apply(enable)
    local em = mgr("app.EnemyManager")
    if not em then return end
    local ok, list = pcall(em.call, em, "getActiveEnemy")
    if not ok or not list then return end
    local base = sdk.typeof("app.EnemyThinkBase")
    for i = 0, (list:call("get_Count") or 0) - 1 do
        pcall(function()
            local go = list:call("get_Item", i):call("get_GameObject")
            if RE8.is_merchant(go) then return end
            local think = go:call("getComponent(System.Type)", base)
            if not think then return end
            think:call(enable and "sensorOff" or "sensorOn")
            local hear = think:get_field("<hearingSensor>k__BackingField")
            if hear then hear:call("set_isEnable", not enable) end
        end)
    end
end

local function stealth_tick()
    if not IS_RE8 then return end
    if C.stealth then
        re8_stealth_apply(true)
        R.stealth_applied = true
    elseif R.stealth_applied then
        re8_stealth_apply(false)
        R.stealth_applied = false
    end
end
T.stealth_tick = stealth_tick

-- == Position / Bookmark ==

BACKEND_RE9.set_player_position = function(xf, pos)
    xf:call("set_Position", pos)
end

BACKEND_RE8.set_player_position = function(xf, pos)
    local cc = RE8.player.cc
    if cc then pcall(cc.call, cc, "warp") end
    xf:call("set_Position", pos)
    if cc then pcall(cc.call, cc, "warp") end
end

local function pos_freeze()
    if not C.freeze_x and not C.freeze_y and not C.freeze_z then return end
    local xf = pxf()
    if not xf then return end
    local cur = ppos()
    if not cur then return end
    if not R.frozen_pos then R.frozen_pos = { x = cur.x, y = cur.y, z = cur.z }; return end
    local nx = C.freeze_x and R.frozen_pos.x or cur.x
    local ny = C.freeze_y and R.frozen_pos.y or cur.y
    local nz = C.freeze_z and R.frozen_pos.z or cur.z
    if not C.freeze_x then R.frozen_pos.x = cur.x end
    if not C.freeze_y then R.frozen_pos.y = cur.y end
    if not C.freeze_z then R.frozen_pos.z = cur.z end
    if is_supported("set_player_position") then
        pcall(BACKEND.set_player_position, xf, Vector3f.new(nx, ny, nz))
    end
end

-- == Game Speed ==

local _gs_set = nil
pcall(function()
    local td = sdk.find_type_definition("via.Application")
    if td then _gs_set = td:get_method("set_GlobalSpeed") end
end)

local function another_script_skips_a_cutscene()
    if R.cutscene_fast_forward or not is_supported("cutscene_speed_deferred") then return false end
    local ok, deferred = pcall(BACKEND.cutscene_speed_deferred)
    return ok and deferred == true
end

local function game_speed_revert()
    if not _gs_set or not R.game_speed_applied then return end
    if another_script_skips_a_cutscene() then return end
    R.game_speed_applied = false
    if R.cutscene_fast_forward then R.cutscene_speed_before = 1.0; return end
    pcall(_gs_set.call, _gs_set, nil, 1.0)
end

local function game_speed_tick()
    if not _gs_set then return end
    if C.game_speed_on then
        if another_script_skips_a_cutscene() then return end
        R.game_speed_applied = true
        if R.cutscene_fast_forward then R.cutscene_speed_before = C.game_speed; return end
        pcall(_gs_set.call, _gs_set, nil, C.game_speed)
    else
        game_speed_revert()
    end
end

local function cutscene_release()
    if is_supported("cutscene_release") then pcall(BACKEND.cutscene_release) end
end
T.cutscene_release = cutscene_release

local ENEMY_SPEED_EXEMPT_MOTIONS = { "attack", "finish", "execution", "dead", "death", "damage", "grapple", "stun", "down" }

local function enemy_speed_for_motion(motion_name)
    local lower = motion_name:lower()
    for _, keyword in ipairs(ENEMY_SPEED_EXEMPT_MOTIONS) do
        if lower:find(keyword, 1, true) then return nil end
    end
    if lower:find("walk", 1, true) or lower:find("run", 1, true) then return C.enemy_speed end
    return 1.0
end

local function enemy_speed_tick()
    if not _motion_type then return end
    local list, count = get_enemy_list()
    if not list or count <= 0 then return end
    for i = 0, count - 1 do
        pcall(function()
            local ctx = list:call("get_Item", i)
            if not ctx then return end
            local hp_obj = ctx:call("get_HitPoint")
            if hp_obj and (hp_obj:call("get_CurrentHitPoint") or 0) <= 0 then return end
            local go = ctx:call("get_GameObject")
            local motion = go and go:call("getComponent(System.Type)", _motion_type)
            local layer = motion and motion:call("getLayer", 0)
            local node = layer and layer:call("get_HighestWeightMotionNode")
            local motion_name = node and node:call("get_MotionName")
            if not motion_name then return end
            local speed = enemy_speed_for_motion(motion_name)
            if speed then layer:call("set_Speed", speed) end
        end)
    end
end
T.enemy_speed_tick = enemy_speed_tick

-- == Save Slots ==

local SaveTypes = {}

BACKEND_RE9.init_save = function()
    if SaveTypes.ready then return true end
    pcall(function()
        SaveTypes.idx_td = sdk.find_type_definition("app.SaveSlotIndex")
        SaveTypes.null_td = sdk.find_type_definition("System.Nullable`1<app.SavedataSaveRequestArgs>")
        SaveTypes.load_null_td = sdk.find_type_definition("System.Nullable`1<app.SavedataLoadRequestArgs>")
        local svc_td = sdk.find_type_definition("app.SaveServiceManager")
        if svc_td then
            SaveTypes.req_save = svc_td:get_method("requestSave(app.SaveSlotIndex, System.Nullable`1<app.SavedataSaveRequestArgs>)")
            local methods = svc_td:get_methods()
            if methods then
                for _, m in ipairs(methods) do
                    local mname = m:get_name()
                    if mname and mname:lower():find("load") then end
                end
            end
            local load_candidates = {
                "requestLoad(app.SaveSlotIndex, System.Nullable`1<app.SavedataLoadRequestArgs>)",
                "requestLoad(app.SaveSlotIndex)",
                "loadSavedata(System.Int32, System.Int32)",
                "loadSavedata(app.SaveSlotCategory, System.Int32)",
            }
            for _, sig in ipairs(load_candidates) do
                local m = svc_td:get_method(sig)
                if m then
                    local np = m:get_num_params()
                    SaveTypes.req_load = m
                    SaveTypes.load_src = "SSM." .. sig
                    SaveTypes.load_param_count = np
                    break
                end
            end
            if not SaveTypes.req_load then
                local m = svc_td:get_method("requestLoad")
                if m then
                    local np = m:get_num_params()
                    SaveTypes.req_load = m
                    SaveTypes.load_src = "SSM.requestLoad"
                    SaveTypes.load_param_count = np
                end
            end
        end
        if not SaveTypes.req_load then
            local flow_td = sdk.find_type_definition("app.SaveLoadFlowManager")
            if flow_td then
                local fc = {
                    "requestLoad(app.SaveSlotIndex)",
                    "load(app.SaveSlotIndex)",
                    "loadSavedata(System.Int32, System.Int32)",
                }
                for _, sig in ipairs(fc) do
                    local m = flow_td:get_method(sig)
                    if m then
                        local np = m:get_num_params()
                        SaveTypes.req_load = m
                        SaveTypes.load_src = "SLFM." .. sig
                        SaveTypes.load_param_count = np
                        break
                    end
                end
                if not SaveTypes.req_load then
                    for _, name in ipairs({"requestLoad", "load", "loadSavedata"}) do
                        local m = flow_td:get_method(name)
                        if m then
                            local np = m:get_num_params()
                            SaveTypes.req_load = m
                            SaveTypes.load_src = "SLFM." .. name
                            SaveTypes.load_param_count = np
                            break
                        end
                    end
                end
            end
        end
        if SaveTypes.load_src then
            local np = SaveTypes.load_param_count or "?"
            R.load_method = SaveTypes.load_src .. " [params=" .. tostring(np) .. "]"
        end
    end)
    SaveTypes.ready = SaveTypes.idx_td ~= nil
    return SaveTypes.ready
end

BACKEND_RE9.refresh_saves = function()
    if not BACKEND.init_save() then R.save_slots = {}; return end
    local svc = mgr("app.SaveServiceManager")
    if not svc then R.save_slots = {}; return end
    local slots = {}
    local make_method = nil
    pcall(function()
        local model_td = sdk.find_type_definition("app.GuiSaveLoadModel")
        if model_td then
            make_method = model_td:get_method("makeSaveData(app.SaveSlotCategory, System.Int32)")
                or model_td:get_method("makeSaveData")
        end
    end)
    pcall(function()
        local dets = svc:enumerateSaveSlotDetails()
        if not dets then return end
        local cnt = dets:call("get_Count")
        if not cnt or cnt <= 0 then return end
        for i = 0, cnt - 1 do
            pcall(function()
                local d = dets:call("get_Item", i)
                if not d then return end
                local cat = tonumber(d:get_SlotCategory())
                local off = tonumber(d:get_SlotOffset())
                local save_date = ""
                pcall(function()
                    local md = sdk.to_valuetype(d:get_Metadata(), "app.SaveSlotMetadata")
                    if md then save_date = tostring(md._Detail or "") end
                end)
                local difficulty, objective, datetime, ng_plus, auto_sv = "?", "", save_date, nil, nil
                if make_method then
                    pcall(function()
                        local sd = make_method:call(nil, cat, off)
                        if not sd then return end
                        pcall(function()
                            local dm = sd:get_DifficultyMessage()
                            if dm then difficulty = tostring(dm:get_Message() or "?") end
                        end)
                        pcall(function()
                            local om = sd:get_ObjectiveMessage()
                            if om then objective = tostring(om:get_Message() or "") end
                        end)
                        pcall(function()
                            local dt = sd:get_DataTime()
                            if dt then datetime = tostring(dt:ToString() or save_date) end
                        end)
                        pcall(function() ng_plus = sd:get_IsNewGamePlus() end)
                        pcall(function() auto_sv = sd:get_IsAutoSave() end)
                    end)
                end
                slots[#slots + 1] = {
                    cat = cat, off = off,
                    difficulty = difficulty, objective = objective,
                    datetime = datetime, ng_plus = ng_plus, auto_save = auto_sv,
                }
            end)
        end
    end)
    R.save_slots = slots
    R.save_time = os.date("%H:%M:%S")
end

BACKEND_RE9.do_save = function(cat, off)
    if not SaveTypes.req_save or not SaveTypes.idx_td then return false end
    local svc = mgr("app.SaveServiceManager")
    if not svc then return false end
    local ok, busy = pcall(svc.get_IsBusy, svc)
    if ok and busy then return false end
    local idx = ValueType.new(SaveTypes.idx_td)
    idx._Category = cat
    idx._SlotOffset = off
    local null = ValueType.new(SaveTypes.null_td)
    pcall(SaveTypes.req_save.call, SaveTypes.req_save, svc, idx, null)
    return true
end

BACKEND_RE9.do_load = function(cat, off)
    if not SaveTypes.req_load then return false end
    if not SaveTypes.idx_td then return false end
    local target = nil
    local src = SaveTypes.load_src or ""
    if src:find("^SSM") then
        target = mgr("app.SaveServiceManager")
    elseif src:find("^SLFM") then
        target = mgr("app.SaveLoadFlowManager")
    else
        target = mgr("app.SaveServiceManager") or mgr("app.SaveLoadFlowManager")
    end
    if not target then return false end
    pcall(function()
        local busy = target:call("get_IsBusy")
        if busy then log.info("[Trainer] Save service busy, waiting...") end
    end)
    local idx = ValueType.new(SaveTypes.idx_td)
    idx._Category = cat
    idx._SlotOffset = off
    local np = SaveTypes.load_param_count or 1
    local ok, err
    if np >= 2 and SaveTypes.load_null_td then
        local null_arg = ValueType.new(SaveTypes.load_null_td)
        ok, err = pcall(SaveTypes.req_load.call, SaveTypes.req_load, target, idx, null_arg)
    else
        ok, err = pcall(SaveTypes.req_load.call, SaveTypes.req_load, target, idx)
    end
    if ok then
        log.info("[Trainer] Load triggered via " .. tostring(src) .. " (cat=" .. cat .. ", off=" .. off .. ")")
        R._load_pending = { cat = cat, frame = (R.tick or 0) + 30 }
        return true
    else
        log.warn("[Trainer] Load call failed: " .. tostring(err))
        return false
    end
end

BACKEND_RE8.refresh_saves = function()
    local td = sdk.find_type_definition("via.storage.saveService.SaveService")
    if not td then R.save_slots = {}; return end
    local count_m = td:get_method("getSaveFileDetailTblCount")
    local get_m = td:get_method("getSaveFileDetailTbl")
    if not count_m or not get_m then R.save_slots = {}; return end
    local ok, count = pcall(count_m.call, count_m, nil)
    if not ok then count = 0 end
    local slots = {}
    for i = 0, (count or 0) - 1 do
        pcall(function()
            local detail = get_m:call(nil, i)
            if not detail then return end
            local slot = detail:call("get_Slot")
            local title = detail:call("get_Title")
            local subtitle = detail:call("get_SubTitle")
            local datetime = ""
            pcall(function()
                local ts = detail:call("get_LastUpdateTimeStamp")
                if ts then datetime = os.date("%Y-%m-%d %H:%M:%S", ts / 1e7 - 62135596800) end
            end)
            slots[#slots + 1] = {
                cat = 0, off = slot,
                difficulty = "?", objective = tostring(subtitle or ""),
                datetime = datetime, ng_plus = nil, auto_save = (slot == 0),
                title = tostring(title or ""),
            }
        end)
    end
    R.save_slots = slots
    R.save_time = os.date("%H:%M:%S")
end

BACKEND_RE8.do_quicksave = function()
    local slfm = mgr("app.SaveLoadFlowManager")
    if not slfm then return false end
    return (pcall(slfm.call, slfm, "requestAutoSave"))
end

BACKEND_RE8.do_load = function(cat, off)
    local slfm = mgr("app.SaveLoadFlowManager")
    if not slfm then return false end
    if not (pcall(slfm.call, slfm, "set_AutoLoadUseSlotNoFromSlotLoad", off)) then return false end
    return (pcall(slfm.call, slfm, "requestContinue"))
end

function reports_async()
    return BACKEND.reports_async == true
end

local function init_save()
    if is_supported("init_save") then return BACKEND.init_save() end
    return true
end

function refresh_saves()
    if is_supported("refresh_saves") then BACKEND.refresh_saves() else R.save_slots = {} end
end

local function do_save(cat, off)
    if is_supported("do_save") then return BACKEND.do_save(cat, off) end
    return false
end

local function do_load(cat, off)
    if is_supported("do_load") then return BACKEND.do_load(cat, off) end
    return false
end

local function do_quicksave()
    if is_supported("do_quicksave") then return BACKEND.do_quicksave() end
    return false
end

local function quick_save()
    local save_ok = false
    if IS_RE8 and is_supported("do_quicksave") then
        pcall(function() save_ok = do_quicksave() end)
        if save_ok then toast("\xF0\x9F\x92\xBE Quick Saved (autosave)", 0xFF44BB44)
        else toast("Quick Save failed", 0xFFFF6666) end
        return
    end
    local off = C.quick_save_slot or 0
    pcall(function() if init_save() then save_ok = do_save(QUICK_SAVE_CAT, off) end end)
    if not reports_async() then
        if save_ok then toast("\xF0\x9F\x92\xBE Quick Saved (slot " .. off .. ")", 0xFF44BB44)
        else toast("Save failed - try from pause menu", 0xFFFF6666) end
    end
end

local function quick_load()
    local off = IS_RE8 and 0 or (C.quick_load_slot or 0)
    local load_ok = false
    pcall(function() if init_save() then load_ok = do_load(QUICK_SAVE_CAT, off) end end)
    if not reports_async() then
        local what = IS_RE8 and "autosave" or ("slot " .. off)
        if load_ok then toast("\xF0\x9F\x94\x84 Loading " .. what .. "...", 0xFF4488DD)
        else toast("Load failed", 0xFFFF6666) end
    end
end

local function save_op_tick()
    if is_supported("save_op_tick") then return BACKEND.save_op_tick() end
end

local function load_scene_jump_tick()
    if not R._load_pending then return end
    if (R.tick or 0) < R._load_pending.frame then return end
    local cat = R._load_pending.cat
    R._load_pending = nil
    pcall(function()
        local stm = mgr("app.SceneTransitionManager")
        if not stm then
            log.warn("[Trainer] SceneTransitionManager not found for scene jump")
            return
        end
        local stm_td = sdk.find_type_definition("app.SceneTransitionManager")
        if not stm_td then return end
        local jump_m = stm_td:get_method("requestMainGameJump(app.SaveSlotCategory)")
            or stm_td:get_method("requestMainGameJump(System.Boolean)")
            or stm_td:get_method("requestMainGameJump")
        if jump_m then
            log.info("[Trainer] Triggering scene jump via " .. tostring(jump_m:get_name()))
            pcall(jump_m.call, jump_m, stm, cat)
        else
            log.warn("[Trainer] No requestMainGameJump method found")
        end
    end)
end

-- == Speedrunner / Overlay helpers ==

local function scan_area_name()
    if is_supported("scan_area_name") then return BACKEND.scan_area_name() end
    pcall(function()
        local make_td = sdk.find_type_definition("app.GuiSaveLoadModel")
        if not make_td then return end
        local make_m = make_td:get_method("makeSaveData(app.SaveSlotCategory, System.Int32)")
        if not make_m then return end
        local sd = make_m:call(nil, 0, 0)
        if not sd then return end
        pcall(function()
            local am = sd:get_AreaMessageID()
            if am then
                local msg_td = sdk.find_type_definition("app.MessageManager")
                if msg_td then
                    local get_msg = msg_td:get_method("getMessage(System.Guid)")
                    if get_msg then
                        local msg_mgr = mgr("app.MessageManager")
                        if msg_mgr then
                            local text = get_msg:call(msg_mgr, am)
                            if text and text ~= "" then R.area_name = text; return end
                        end
                    end
                end
            end
        end)
        pcall(function()
            local om = sd:get_ObjectiveMessage()
            if om then
                local msg = om:get_Message()
                if msg and msg ~= "" then R.area_name = msg end
            end
        end)
    end)
end

-- == Remote Storage ==

local function toggle_remote_storage()
    if is_supported("toggle_remote_storage") then return BACKEND.toggle_remote_storage() end
    pcall(function()
        local gm = mgr("app.GuiManager")
        if not gm then toast("GuiManager not found", 0xFFFF6666); return end
        local item_box = gm:call("get_ItemBox")
        if not item_box then toast("Item Box not ready", 0xFFFF6666); return end
        if item_box:get_Active() then
            item_box:close()
        else
            local setting_td = sdk.find_type_definition("app.GuiItemBoxOpenSetting")
            if not setting_td then return end
            local setting = setting_td:create_instance()
            if setting then item_box:call("open(app.GuiItemBoxOpenSetting)", setting) end
        end
    end)
end

-- == Hotkeys ==

local key_was_down = {}

local function key_pressed(vk)
    if not vk or vk == 0 then return false end
    local ok, down = pcall(reframework.is_key_down, reframework, vk)
    down = ok and down == true
    local was_down = key_was_down[vk]
    key_was_down[vk] = down
    return down and not was_down
end

local function toggle_by_hotkey(hotkey, option, off_fn, display_name)
    if not key_pressed(C[hotkey]) then return end
    C[option] = not C[option]
    if not C[option] and off_fn then pcall(off_fn) end
    pcall(cfg_save)
    toast(display_name .. (C[option] and " ON" or " OFF"), C[option] and 0xFF44FF88 or 0xFFFF6666)
end

local function warp_player(x, y, z)
    local xf = pxf()
    if not xf or not is_supported("set_player_position") then return false end
    return (pcall(BACKEND.set_player_position, xf, Vector3f.new(x, y, z)))
end
T.warp_player = warp_player

local function set_bookmark()
    local p = ppos()
    if not p then return false end
    R.bookmark = { x = p.x, y = p.y, z = p.z }
    return true
end
T.set_bookmark = set_bookmark

local function warp_to_bookmark()
    local mark = R.bookmark
    return mark ~= nil and warp_player(mark.x, mark.y, mark.z)
end
T.warp_to_bookmark = warp_to_bookmark

local function slot_hotkeys()
    local handled = {}
    for key, bind in pairs(C.slot_bindings) do
        pcall(function()
            local cat, off = key:match("(%d+)_(%d+)")
            cat = tonumber(cat); off = tonumber(off)
            if not cat or not off then return end
            if bind.save and bind.save > 0 and key_pressed(bind.save) then
                handled[bind.save] = true
                local ok = false
                pcall(function() if init_save() then ok = do_save(cat, off) end end)
                if not reports_async() then
                    if ok then toast("Saved slot " .. off, 0xFF44BB44)
                    else toast("Save slot " .. off .. " failed", 0xFFFF6666) end
                end
            end
            if bind.load and bind.load > 0 and key_pressed(bind.load) then
                handled[bind.load] = true
                local ok = false
                pcall(function() if init_save() then ok = do_load(cat, off) end end)
                if not reports_async() then
                    if ok then toast("Loading slot " .. off .. "...", 0xFF4488DD)
                    else toast("Load slot " .. off .. " failed", 0xFFFF6666) end
                end
            end
        end)
    end
    return handled
end

local NO_SLOT_HOTKEYS = {}

local function hotkeys()
    if T.hk_listening then return end
    local feature = T.feature
    if feature("warp") then
        if key_pressed(C.hk_bookmark) and set_bookmark() then toast("Bookmark Set", 0xFF44FF88) end
        if key_pressed(C.hk_warp) and warp_to_bookmark() then toast("Warped to Bookmark", 0xFF88DDFF) end
    end
    if feature("god_mode") then toggle_by_hotkey("hk_god", "god_mode", god_off, "God Mode") end
    if feature("perspective") and key_pressed(C.hk_perspective) and T.toggle_perspective then
        pcall(T.toggle_perspective)
    end
    if feature("stealth") then toggle_by_hotkey("hk_stealth", "stealth", nil, "Stealth") end
    if feature("player_speed") then toggle_by_hotkey("hk_speed", "player_speed_on", reset_speed, "Player Speed") end
    if feature("enemy_scan") then toggle_by_hotkey("hk_overlay", "enemy_panel", nil, "Enemy Overlay") end
    if feature("freeze_enemies") then toggle_by_hotkey("hk_freeze", "motion_freeze", freeze_enemies, "Enemy Freeze") end
    if feature("game_speed") then toggle_by_hotkey("hk_gamespeed", "game_speed_on", game_speed_revert, "Game Speed") end
    if feature("skip_cutscenes") then toggle_by_hotkey("hk_skip", "skip_cutscenes", cutscene_release, "Auto-Skip Cutscenes") end
    if feature("noclip") and key_pressed(C.hk_noclip) then
        if C.noclip then pcall(T.noclip_off) else pcall(T.noclip_on) end
    end
    if feature("remote_storage") and C.remote_storage and key_pressed(C.hk_remote_storage) then
        pcall(toggle_remote_storage)
    end
    local handled = NO_SLOT_HOTKEYS
    if C.slot_bindings and next(C.slot_bindings) then handled = slot_hotkeys() end
    if not handled[C.hk_save] and key_pressed(C.hk_save) then quick_save() end
    if not handled[C.hk_load] and key_pressed(C.hk_load) then quick_load() end
end

-- == Playtime Modifier ==

local TICKS_PER_SECOND = 10000000

local function seconds_to_ticks(s) return math.floor(s * TICKS_PER_SECOND) end
local function ticks_to_seconds(t) return (t or 0) / TICKS_PER_SECOND end

local function format_time(total_secs)
    total_secs = math.max(0, math.floor(total_secs))
    local h = math.floor(total_secs / 3600)
    local m = math.floor((total_secs % 3600) / 60)
    local s = total_secs % 60
    return string.format("%02d:%02d:%02d", h, m, s)
end

local function get_game_timers()
    if is_supported("game_timers") then return BACKEND.game_timers() end
    local results = {}
    pcall(function()
        local gc = mgr("app.GameClock")
        if not gc then return end
        local timer_list = gc:get_field("_TimerList")
        if not timer_list then return end
        local count = timer_list:call("get_Count")
        if not count or count <= 0 then return end
        for i = 0, count - 1 do
            pcall(function()
                local timer = timer_list:call("get_Item", i)
                if timer then
                    local et = timer:get_field("_ElapsedTime") or 0
                    results[#results + 1] = {
                        index = i,
                        timer = timer,
                        elapsed_ticks = et,
                        elapsed_secs  = ticks_to_seconds(et),
                        name = (i == 0 and "Main" or i == 1 and "Play" or i == 2 and "Total"
                                or "Timer" .. i),
                    }
                end
            end)
        end
    end)
    return results
end

local function apply_playtime()
    local total_secs = C.playtime_hours * 3600 + C.playtime_minutes * 60 + C.playtime_seconds
    if is_supported("set_playtime") then
        BACKEND.set_playtime(total_secs)
        toast(string.format("Playtime set to %s", format_time(total_secs)), 0xFF44DDFF)
        return
    end
    local ticks = seconds_to_ticks(total_secs)
    local timers = get_game_timers()
    for _, t in ipairs(timers) do
        if t.index <= 2 then
            pcall(function() t.timer:set_field("_ElapsedTime", ticks) end)
        else
            pcall(function() t.timer:set_field("_ElapsedTime", 0) end)
        end
    end
    pcall(function()
        local sgm = mgr("app.SubGame1Manager")
        if sgm then
            pcall(function() sgm:set_field("_ClearMinutes", C.playtime_hours * 60 + C.playtime_minutes) end)
            pcall(function() sgm:set_field("_ClearSeconds", C.playtime_seconds) end)
            for _, fn in ipairs({"_BestTotalTime", "<BestTotalTime>k__BackingField"}) do
                pcall(function() sgm:set_field(fn, ticks) end)
            end
        end
    end)
    toast(string.format("Playtime set to %s", format_time(total_secs)), 0xFF44DDFF)
end

local function freeze_playtime_tick()
    if not C.playtime_freeze then return end
    local total_secs = C.playtime_hours * 3600 + C.playtime_minutes * 60 + C.playtime_seconds
    if is_supported("set_playtime") then return BACKEND.set_playtime(total_secs) end
    local ticks = seconds_to_ticks(total_secs)
    pcall(function()
        local gc = mgr("app.GameClock")
        if not gc then return end
        local timer_list = gc:get_field("_TimerList")
        if not timer_list then return end
        local count = timer_list:call("get_Count")
        if not count or count <= 0 then return end
        for i = 0, math.min(count - 1, 2) do
            pcall(function()
                local timer = timer_list:call("get_Item", i)
                if timer then timer:set_field("_ElapsedTime", ticks) end
            end)
        end
    end)
end

-- == Credit / CP Modifier ==

local function apply_cp()
    local done = false
    pcall(function()
        local am = mgr("app.AchievementManager")
        if am then
            local ok = pcall(function() am:set_field("_TotalClearPoint", C.cp_value) end)
            if ok then done = true; log.info("[Trainer] CP set via AchievementManager") end
        end
    end)
    if not done then
        for _, mn in ipairs({"app.RecordManager", "app.BonusManager", "app.GameDataManager"}) do
            pcall(function()
                local m = mgr(mn)
                if m then
                    for _, fn in ipairs({"_TotalClearPoint", "_ClearPoint", "_ReceivedClearPoint"}) do
                        local ok = pcall(function() m:set_field(fn, C.cp_value) end)
                        if ok then done = true; return end
                    end
                end
            end)
            if done then break end
        end
    end
    if done then toast(string.format("CP set to %d", C.cp_value), 0xFF88FF44)
    else toast("CP update failed", 0xFFFF6666) end
end

-- == Challenges Unlocker (via AchievementManager synergy list) ==

local function get_synergy_list()
    local list, count = nil, 0
    pcall(function()
        local am = mgr("app.AchievementManager")
        if not am then return end
        local sl = am:get_field("_ContextViewList")
        if not sl then
            sl = am:get_field("_SynergyList")
        end
        if not sl then return end
        local c = 0
        pcall(function() c = sl:get_size() end)
        if c <= 0 then pcall(function() c = sl:call("get_Count") end) end
        if c > 0 then list = sl; count = c end
    end)
    return list, count
end

local function get_challenge_element(list, i)
    local e = nil
    pcall(function() e = list:get_element(i) end)
    if not e then pcall(function() e = list:call("get_Item", i) end) end
    return e
end

local function get_challenges_info()
    local info = {total = 0, done = 0, active = 0, entries = {}}
    local sl, sc = get_synergy_list()
    if not sl or sc <= 0 then return info end
    info.total = sc
    for i = 0, sc - 1 do
        pcall(function()
            local e = get_challenge_element(sl, i)
            if not e then return end
            local completed = false
            pcall(function() completed = e:get_field("_Completed") or false end)
            local progress = 0
            pcall(function() progress = e:get_field("_ProgressCount") or 0 end)
            local name = "Challenge " .. i
            pcall(function()
                local data = e:get_field("_Data")
                if data then
                    local bonus_id = data:get_field("_BonusID")
                    local s = bonus_id and bonus_id:call("ToString") or nil
                    if s and s ~= "" then name = tostring(s) end
                end
            end)
            if name == "Challenge " .. i then
                pcall(function()
                    local id = e:get_field("_SynergyID")
                    if id then
                        local s = id:call("ToString()")
                        if s and s ~= "" then name = tostring(s) end
                    end
                end)
            end
            if completed then info.done = info.done + 1
            elseif progress > 0 then info.active = info.active + 1 end
            info.entries[#info.entries + 1] = {
                index = i, name = name, completed = completed, progress = progress, element = e,
            }
        end)
    end
    return info
end

local function challenge_system_save()
    pcall(function()
        local am = mgr("app.AchievementManager")
        if not am then return end
        local ok = pcall(function() am:call("requestSystemSave") end)
        if not ok then
            pcall(function() am:call("executeAchievementSystemSave") end)
        end
    end)
end

local function unlock_challenges(mode, target_index)
    local sl, sc = get_synergy_list()
    if not sl or sc <= 0 then toast("No challenges found", 0xFFFF6666); return end
    local count = 0
    for i = 0, sc - 1 do
        pcall(function()
            local e = get_challenge_element(sl, i)
            if not e then return end
            if mode == 3 and i ~= target_index then return end
            if mode == 1 then
                pcall(function() e:set_field("_ProgressCount", 1) end)
                pcall(function() e:set_field("_Completed", true) end)
                count = count + 1
            elseif mode == 2 then
                pcall(function() e:set_field("_ProgressCount", 0) end)
                pcall(function() e:set_field("_Completed", false) end)
                count = count + 1
            elseif mode == 3 then
                local is_done = e:get_field("_Completed")
                pcall(function() e:set_field("_ProgressCount", is_done and 0 or 1) end)
                pcall(function() e:set_field("_Completed", not is_done) end)
                count = count + 1
            end
        end)
    end
    challenge_system_save()
    if mode == 1 then toast(string.format("Completed %d challenges", count), 0xFF44FF88)
    elseif mode == 2 then toast(string.format("Reset %d challenges", count), 0xFFFF8844)
    else toast("Challenge toggled", 0xFF44DDFF) end
end

-- == Camera Pan / Offset ==

local _cam_state = {
    native_offset = nil,
    active_param  = nil,
    hooks_installed = false,
}

local function cam_register_param(param)
    if not param then return end
    local ok = pcall(function() return param:get_type_definition() end)
    if not ok then return end
    local offset = param:get_field("_Offset")
    if not offset then return end
    if not _cam_state.native_offset or _cam_state.active_param ~= param then
        _cam_state.native_offset = {x = offset.x, y = offset.y, z = offset.z}
    end
    _cam_state.active_param = param
end

local function cam_apply()
    if not _cam_state.active_param or not _cam_state.native_offset then return end
    pcall(function()
        local ok = pcall(function() return _cam_state.active_param:get_type_definition() end)
        if not ok then _cam_state.active_param = nil; return end
        local offset = _cam_state.active_param:get_field("_Offset")
        if not offset then return end
        local nat = _cam_state.native_offset
        if C.camera_pan_enabled then
            offset.x = nat.x + C.camera_pan_x
            offset.y = nat.y + C.camera_pan_y
            offset.z = nat.z + C.camera_offset_z
        else
            offset.x = nat.x
            offset.y = nat.y
            offset.z = nat.z
        end
        _cam_state.active_param:set_field("_Offset", offset)
    end)
end

local function cam_reset()
    C.camera_pan_x = 0.0
    C.camera_pan_y = 0.0
    C.camera_offset_z = 0.0
    cam_apply()
end

local function install_camera_hooks()
    if _cam_state.hooks_installed then return end
    local calc_type = sdk.find_type_definition("app.TPSCameraPositionCalc")
    if not calc_type then return end
    local hooked = {}
    for _, method in ipairs(calc_type:get_methods()) do
        local name = method:get_name()
        local low = name and name:lower() or ""
        if not hooked[name] and (low == "setup" or low == "update" or low == "lateupdate"
            or low:find("calc", 1, true) or low:find("execute", 1, true)) then
            pcall(function()
                sdk.hook(method, function(args)
                    pcall(function()
                        local this = sdk.to_managed_object(args[2])
                        if this then
                            local param = this:get_field("_Param")
                            if param then cam_register_param(param) end
                        end
                    end)
                end, function(retval)
                    cam_apply()
                    return retval
                end)
                hooked[name] = true
            end)
        end
    end
    _cam_state.hooks_installed = true
end

pcall(install_camera_hooks)

-- == Item Spawner ==

local _itemdb = {
    items = {},
    categories = {"All"},
    cat_map = {},
    built = false,
    search = "",
    sel_cat = "All",
    last_check = 0,
}

local RE8_KEY_CATEGORY = "e0d16e84-c33a-430c-942d-33c05df51ef7"
local RE8_MONEY_ITEM = "ri5101"
local RE8_MONEY_CAP = 99999
local _re8_msg_get = nil
pcall(function() _re8_msg_get = sdk.find_type_definition("via.gui.message"):get_method("get") end)

local function re8_text(guid)
    local raw = guid and _re8_msg_get and _re8_msg_get:call(nil, guid)
    if not raw then return "" end
    local s = tostring(raw):gsub("<[^>]+>", ""):gsub("{%d+}%s*", ""):gsub("[\r\n]+", " ")
    return s
end

local function re8_unit_info(unit)
    local basic = unit and unit:get_field("Basic")
    if not basic then return nil end
    local name = re8_text(basic:get_field("NameMessageID"))
    if name == "" or name:sub(1, 1) == "#" then return nil end
    local cat_id = basic:get_field("CategoryMessageID")
    local max = basic:get_field("MaxStackSize") or 1
    local category = re8_text(cat_id)
    if category == "" then category = max >= 999 and "Material" or nil end
    if not category then return nil end
    return {
        name = name,
        category = category,
        is_key = tostring(cat_id:call("ToString()")) == RE8_KEY_CATEGORY,
        max = max,
    }
end

local _re8_item_info_cache = {}
local function re8_item_info(id)
    local hit = _re8_item_info_cache[id]
    if hit ~= nil then return hit or nil end
    local isp = sdk.get_managed_singleton("app.ItemSpecification")
    if not isp then return nil end
    local info = nil
    pcall(function() info = re8_unit_info(isp:call("findItemSpec", id)) end)
    _re8_item_info_cache[id] = info or false
    return info
end
T.re8_item_info = re8_item_info

local function _itemdb_build_re8()
    local isp = sdk.get_managed_singleton("app.ItemSpecification")
    if not isp or not _re8_msg_get then error("not ready") end
    local lists = isp:call("get_itemSpecsList")
    local items, cats, seen = {}, {}, {}
    for i = 0, lists:call("get_Count") - 1 do
        local data = lists:call("get_Item", i)
        local units = not tostring(data:call("ToString")):find("Mercenaries") and data:get_field("SpecUnits")
        for j = 0, (units and units:call("get_Count") or 0) - 1 do
            pcall(function()
                local unit = units:call("get_Item", j)
                local id = unit:get_field("ItemID")
                if seen[id] then return end
                local prefab = isp:call("findPrefab", id)
                if not prefab then return end
                local info = re8_unit_info(unit)
                if not info then return end
                seen[id] = true
                local id_text = tostring(prefab:call("get_Path")):match("(ri%d+)_Inventory") or tostring(id)
                local basic = unit:get_field("Basic")
                local caption = re8_text(basic:get_field("SimpleInfoMessageID"))
                if caption == "" then caption = re8_text(basic:get_field("InfoMessageID")) end
                if caption:sub(1, 1) == "#" then caption = "" end
                local item = {
                    id = id, name = info.name, caption = caption, category = info.category,
                    base_cap = info.max, id_text = id_text, can_add = true, is_key = info.is_key,
                }
                if id_text == RE8_MONEY_ITEM then
                    item.money, item.category, item.base_cap = true, "Money", RE8_MONEY_CAP
                end
                pcall(function()
                    local inc = unit:call("get_weapon"):get_field("IncludableItems"):call("get_Item", 0)
                    item.include_id = inc:get_field("ItemID")
                    item.include_count = inc:get_field("MaxIncludeStackSize")
                end)
                items[#items + 1] = item
                cats[item.category] = true
            end)
        end
    end
    if #items == 0 then error("no items found") end
    local names = {}
    for c in pairs(cats) do names[#names + 1] = c end
    table.sort(names)
    table.insert(names, 1, "All")
    _itemdb.items, _itemdb.categories, _itemdb.built = items, names, true
    log.info(("[Trainer] Item catalog: %d items loaded"):format(#items))
end

local function _itemdb_try_build()
    if _itemdb.built then return true end
    local now = os.clock()
    if now - _itemdb.last_check < 2 then return false end
    _itemdb.last_check = now
    if IS_RE8 then return (pcall(_itemdb_build_re8)) end
    if is_supported("itemdb_build") then return (pcall(BACKEND.itemdb_build, _itemdb)) end
    local ok = pcall(function()
        local ItemID_td = sdk.find_type_definition("app.ItemID")
        local ItemCat_td = sdk.find_type_definition("app.ItemCategory")
        local msg_td = sdk.find_type_definition("via.gui.message")
        local msg_get = msg_td and msg_td:get_method("get")
        local im = mgr("app.ItemManager")
        if not ItemID_td or not im then error("not ready") end
        local cat = im:get_field("_ItemCatalog")
        if not cat then error("no catalog") end

        if #_itemdb.categories <= 1 and ItemCat_td then
            for _, f in ipairs(ItemCat_td:get_fields()) do
                if f:is_static() and f:get_type() == ItemCat_td then
                    local v = f:get_data(nil)
                    _itemdb.cat_map[v] = f:get_name()
                    _itemdb.categories[#_itemdb.categories + 1] = f:get_name()
                end
            end
        end

        for _, f in ipairs(ItemID_td:get_fields()) do
            if f:is_static() and f:get_type() == ItemID_td then
                pcall(function()
                    local id = f:get_data(nil)
                    local det = cat:call("getValue", id, nil)
                    if not det then return end
                    local nm = ""
                    if msg_get then
                        local raw = msg_get:call(nil, det._NameMessageId)
                        if raw then nm = tostring(raw):gsub("<[^>]+>", "") end
                    end
                    if nm == "" then nm = f:get_name() end
                    if nm:sub(1, 1) == "#" then return end
                    local cap = ""
                    pcall(function()
                        if msg_get then
                            local raw = msg_get:call(nil, det._CaptionMessageId)
                            if raw then cap = tostring(raw):gsub("<[^>]+>", "") end
                        end
                    end)
                    local base_cap = 1
                    pcall(function() base_cap = det._SlotCapacityData._BaseCapacity end)
                    _itemdb.items[#_itemdb.items + 1] = {
                        id = id,
                        name = nm,
                        caption = cap,
                        category = _itemdb.cat_map[det._ItemCategory] or "Other",
                        base_cap = base_cap or 1,
                        id_text = f:get_name(),
                        can_add = true,
                    }
                end)
            end
        end
        if #_itemdb.items > 0 then
            _itemdb.built = true
            log.info(("[Trainer] Item catalog: %d items loaded"):format(#_itemdb.items))
        else
            error("no items found")
        end
    end)
    return ok
end

_itemdb_try_build()

local _ie_getInv = nil
local _ie_AcqOpt = nil
local _ie_StockEvt = nil
pcall(function()
    _ie_getInv = sdk.find_type_definition("app.GuiUtil"):get_method("getInventory")
    _ie_AcqOpt = sdk.find_type_definition("app.Inventory.AcquireItemOptions"):get_field("Default"):get_data(nil)
    _ie_StockEvt = sdk.find_type_definition("app.ItemStockChangedEventType"):get_field("Default"):get_data(nil)
end)

local function re8_inventory_amount(inv, id)
    local items = inv:get_field("<items>k__BackingField")
    local total = 0
    for i = 0, items:call("get_Count") - 1 do
        local work = items:call("get_Item", i):get_field("<work>k__BackingField")
        if work and work:get_field("ItemID") == id then
            local n = work:get_field("StackSize") or 0
            total = total + (n > 0 and n or 1)
        end
    end
    return total
end

local function item_spawn_add_re8(item, count)
    local im = mgr("app.InventoryManager")
    local inv = im and im:call("get_activeInventory")
    if not inv then toast("Inventory not found", 0xFFFF6666); return end
    count = count or item.base_cap
    if item.money then
        inv:call("addMoney", count)
        toast(("Added: %d %s"):format(count, item.name), 0xFF44FF88)
        return
    end
    local before = re8_inventory_amount(inv, item.id)
    im:call("createAndAddItem", item.id, count, item.include_id or 0, item.include_count or 0)
    if re8_inventory_amount(inv, item.id) > before then
        toast("Added: " .. item.name, 0xFF44FF88)
    else
        toast("No room for " .. item.name, 0xFFFF6666)
    end
end

local function item_spawn_add(item, count)
    if IS_RE8 then return pcall(item_spawn_add_re8, item, count) end
    if is_supported("item_add") then return pcall(BACKEND.item_add, item, count) end
    pcall(function()
        local inv = _ie_getInv:call(nil)
        if not inv then toast("Inventory not found", 0xFFFF6666); return end
        local d = nil
        if item.base_cap > 1 then
            d = sdk.create_instance("app.ItemStockData"):add_ref()
            d:call(".ctor(app.ItemID, System.Int32)", item.id, count or item.base_cap)
        else
            local lt_td = sdk.find_type_definition("app.ItemLoadingType")
            local lt_a = lt_td and lt_td:get_field("TypeA"):get_data(nil)
            d = sdk.create_instance("app.LoadableItemData"):add_ref()
            d:call(".ctor(app.ItemID, System.Int32, app.ItemLoadingType)", item.id, 1000, lt_a)
        end
        if d then
            inv:call("mergeOrAdd(app.ItemAmountData, System.Boolean, app.Inventory.AcquireItemOptions, app.ItemStockChangedEventType)",
                d, true, _ie_AcqOpt, _ie_StockEvt)
            toast("Added: " .. item.name, 0xFF44FF88)
        end
    end)
end

-- == Perspective Switcher (1P ↔ 3P) ==

local function get_current_view_mode()
    local mode = nil
    pcall(function()
        local cm = mgr("app.CharacterManager")
        if not cm then return end
        local checker = cm:get_field("<SwitchPlayerViewChecker>k__BackingField")
        if not checker then return end
        mode = checker:get_field("_cp_A000PersonType")
        if mode == nil then
            mode = checker:get_field("_cp_A100PersonType")
        end
    end)
    return mode
end

local function toggle_perspective()
    local toggled = false
    pcall(function()
        local cm = mgr("app.CharacterManager")
        if not cm then return end
        local checker = cm:get_field("<SwitchPlayerViewChecker>k__BackingField")
        if not checker then return end
        local leon_mode = checker:get_field("_cp_A000PersonType")
        if leon_mode ~= nil then
            checker:set_field("_cp_A000PersonType", leon_mode == 1 and 0 or 1)
            toggled = true
        end
        local grace_mode = checker:get_field("_cp_A100PersonType")
        if grace_mode ~= nil then
            checker:set_field("_cp_A100PersonType", grace_mode == 1 and 0 or 1)
        end
    end)
    if toggled then
        toast("Perspective toggled", 0xFF44DDFF)
    else
        toast("Could not toggle perspective", 0xFFFF6666)
    end
end

T.god_on = god_on
T.ohk_tick = ohk_tick
T.ohk_off = ohk_off
T.god_off = god_off
T.reset_speed = reset_speed
T.arsenal_tick = arsenal_tick
T.arsenal_off = arsenal_off
T.kill_all = kill_all
T.freeze_enemies = freeze_enemies
T.pos_freeze = pos_freeze
T.game_speed_tick = game_speed_tick
T.game_speed_revert = game_speed_revert
T.init_save = init_save
T.refresh_saves = refresh_saves
T.do_save = do_save
T.quick_save = quick_save
T.quick_load = quick_load
T.do_load = do_load
T.load_scene_jump_tick = load_scene_jump_tick
T.save_op_tick = save_op_tick
T.scan_area_name = scan_area_name
T.toggle_remote_storage = toggle_remote_storage
T.hotkeys = hotkeys
T.SaveTypes = SaveTypes
T.get_game_timers = get_game_timers
T.apply_playtime = apply_playtime
T.freeze_playtime_tick = freeze_playtime_tick
T.format_time = format_time
T.ticks_to_seconds = ticks_to_seconds
T.apply_cp = apply_cp
T.get_challenges_info = get_challenges_info
T.unlock_challenges = unlock_challenges
T.cam_apply = cam_apply
T.cam_reset = cam_reset
T._cam_state = _cam_state
T._itemdb = _itemdb
T.item_spawn_add = item_spawn_add
T.itemdb_try_build = _itemdb_try_build
T.toggle_perspective = toggle_perspective
T.get_current_view_mode = get_current_view_mode
end

do
local mgr, toast, get_scene = T.mgr, T.toast, T.get_scene

local MERC_SSS_SCORE = 3000000

local MERC_STAGES = {
    { hash = 2795128765, floors = 3 }, { hash = 3841871310, floors = 4 }, { hash = 4137088851, floors = 2 },
    { hash = 2603586502, floors = 5 }, { hash = 1366709057, floors = 3 }, { hash = 1011774909, floors = 4 },
    { hash = 1963986137, floors = 2 }, { hash = 2749924090, floors = 5 },
    { hash = 607658620, floors = 3 }, { hash = 3038060965, floors = 4 },
    { hash = 3767146325, floors = 3 }, { hash = 2123825732, floors = 4 },
}

local MERC_REWARDS = {
    1142369058, 3771854049, 275115196, 398025061, 57994675, 1573250370, 2539540332, 142699243,
    3107099736, 2474119302, 4104459591, 3785733722, 3210159813, 2511338737, 2907107438, 1500196471,
    1403425355, 413335372, 2877707590, 1869877810, 2600685674, 951800834, 2029133154, 2952242803,
    3095002518, 733293881, 41951533, 712544074, 414472476, 936869834, 3452387600, 4044606621,
    668018886, 1967711120, 1269307860, 3642996669, 3220787037, 3421871628, 1714415238,
}

local MERC_PLAYED = { "IsPlayedStagesPl1000", "IsPlayedStagesPl2000", "IsPlayedStagesPl4000", "IsPlayedStagesPl6000" }

local TARGETS = {
    ["app.CPManager.SystemSaveData.Unit"] = "cp_unit",
    ["app.MercenariesSaveDataContainer"] = "merc_box",
    ["app.GameRecordManager.SystemSaveData"] = "record",
    ["app.MercenariesSaveDataContainer.StageGeneralData"] = "merc_general",
    ["app.MercenariesSaveDataContainer.StageSeparatelyData"] = "merc_stages",
    ["app.MercenariesSaveDataContainer.GEGeneralData"] = "merc_ge",
}
local ROOT_SINGLETONS = { "app.CPManager", "app.GameRecordManager", "app.SaveLoadManager", "app.SaveLoadFlowManager" }
local ROOT_COMPONENTS = { "app.MercenariesSaveDataContainer" }
local MAX_DEPTH, MAX_VISITS = 6, 20000

local function type_name(obj)
    local ok, td = pcall(obj.get_type_definition, obj)
    if not ok or not td then return nil end
    return td:get_full_name(), td
end

local function seq_count(obj)
    local ok, n = pcall(obj.call, obj, "get_Count")
    if ok and type(n) == "number" then return n, true end
    ok, n = pcall(obj.get_size, obj)
    if ok and type(n) == "number" then return n, false end
    return nil
end

local function seq_get(obj, is_list, i)
    local ok, v
    if is_list then ok, v = pcall(obj.call, obj, "get_Item", i)
    else ok, v = pcall(obj.get_element, obj, i) end
    if ok then return v end
    return nil
end

local function seq_set(obj, is_list, i, v)
    if is_list then return (pcall(obj.call, obj, "set_Item", i, v)) end
    return (pcall(obj.call, obj, "Set", i, v)) or (pcall(obj.call, obj, "SetValue", v, i))
end

local function collect(mercs)
    local found, seen, visits = {}, {}, 0
    for _, kind in pairs(TARGETS) do found[kind] = {} end

    local walk
    local function visit(obj, depth)
        if obj == nil or type(obj) ~= "userdata" or depth > MAX_DEPTH or visits >= MAX_VISITS then return end
        local ok, addr = pcall(obj.get_address, obj)
        if not ok or not addr or seen[addr] then return end
        seen[addr] = true
        visits = visits + 1
        local name, td = type_name(obj)
        if not name then return end
        local kind = TARGETS[name]
        if kind then found[kind][#found[kind] + 1] = obj end
        walk(obj, name, td, depth)
    end

    walk = function(obj, name, td, depth)
        if name:find("System.Collections.Generic.Dictionary", 1, true) == 1 then
            local entries = obj:get_field("_entries")
            local n = entries and seq_count(entries) or 0
            for i = 0, n - 1 do
                local e = seq_get(entries, false, i)
                local ok, v = pcall(function() return e:get_field("value") end)
                if ok then visit(v, depth + 1) end
            end
            return
        end
        if name:sub(-2) == "[]" or name:find("System.Collections.Generic.List`1", 1, true) == 1 then
            local n, is_list = seq_count(obj)
            for i = 0, (n or 0) - 1 do visit(seq_get(obj, is_list, i), depth + 1) end
            return
        end
        local t = td
        while t do
            local tn = t:get_full_name()
            if tn:sub(1, 4) ~= "app." then break end
            for _, f in ipairs(t:get_fields()) do
                if not f:is_static() then
                    local ft = f:get_type()
                    local fname = ft and ft:get_full_name() or ""
                    if ft and not ft:is_value_type() and fname:find("app.", 1, true) then
                        local ok, v = pcall(f.get_data, f, obj)
                        if ok then visit(v, depth + 1) end
                    end
                end
            end
            t = t:get_parent_type()
        end
    end

    if not mercs then
        for _, n in ipairs(ROOT_SINGLETONS) do visit(mgr(n), 0) end
        return found, visits
    end
    local scene = get_scene()
    for _, n in ipairs(ROOT_COMPONENTS) do
        local rt = sdk.typeof(n)
        local ok, comps = false, nil
        if scene and rt then ok, comps = pcall(scene.call, scene, "findComponents(System.Type)", rt) end
        local c = ok and comps and seq_count(comps) or 0
        for i = 0, c - 1 do visit(seq_get(comps, true, i), 0) end
    end
    return found, visits
end

local function set_bool(obj, field, v)
    return (pcall(obj.set_field, obj, field, v))
end

local function unlock_cp(found, report)
    local dlc = mgr("app.DLCManager")
    local blocked = {}
    for _, u in ipairs(found.cp_unit) do
        local deps = u:get_field("DependDLCs")
        local n, is_list = 0, false
        if deps then n, is_list = seq_count(deps) end
        if (n or 0) > 0 and not u:get_field("IsNoDependDLC") then
            for i = 0, n - 1 do
                local h = seq_get(deps, is_list, i)
                local ok, active = false, false
                if dlc and type(h) == "number" then ok, active = pcall(dlc.call, dlc, "isActive", h) end
                if not (ok and active == true) then blocked[u:get_field("Hash")] = true end
            end
        end
    end
    local owned, total = 0, 0
    for _, w in ipairs(found.cp_unit) do
        total = total + 1
        set_bool(w, "IsUnlocked", true)
        set_bool(w, "IsOpened", true)
        if not blocked[w:get_field("Hash")] and set_bool(w, "Has", true) then owned = owned + 1 end
    end
    report.cp = string.format("shop %d/%d owned", owned, total)
    return total > 0
end

local function unlock_vos(found, report)
    local done = 0
    for _, r in ipairs(found.record) do
        local n = r:get_field("CountOfGameClears") or 0
        if n >= 1 or pcall(r.set_field, r, "CountOfGameClears", 1) then done = done + 1 end
    end
    report.vos = done > 0 and "story clear set" or "record not found"
    return done > 0
end

local STAGE_BY_HASH = {}
for _, st in ipairs(MERC_STAGES) do STAGE_BY_HASH[st.hash] = st end

local function max_stage(d, floors)
    local s = d:get_field("HighScore") or 0
    if s < MERC_SSS_SCORE then d:set_field("HighScore", MERC_SSS_SCORE) end
    local f = d:get_field("HighFloorNum") or 0
    if f < floors then d:set_field("HighFloorNum", floors) end
end

local function fill_stage_list(list)
    local n, is_list = seq_count(list)
    local count = 0
    for i = 0, (n or 0) - 1 do
        local d = seq_get(list, is_list, i)
        local st = d and STAGE_BY_HASH[d:get_field("StageHash")]
        if st then max_stage(d, st.floors); count = count + 1 end
    end
    return count
end

local function set_all(arr)
    local n, is_list = 0, false
    if arr then n, is_list = seq_count(arr) end
    for i = 0, (n or 0) - 1 do seq_set(arr, is_list, i, true) end
end

local function unlock_mercs(found, report)
    local stages, chars, opened, rewards = 0, 0, 0, 0
    for _, s in ipairs(found.merc_stages) do
        local count = 0
        local datas = s:get_field("Datas")
        if datas then count = count + fill_stage_list(datas) end
        local ge = s:get_field("GEStageData")
        if ge then count = count + fill_stage_list(ge) end
        stages = math.max(stages, count)
        if count > 0 then chars = chars + 1 end
    end
    for _, g in ipairs(found.merc_general) do
        local avail = g:get_field("IsAvailableStages")
        local n, is_list = 0, false
        if avail then n, is_list = seq_count(avail) end
        for i = 0, (n or 0) - 1 do
            if seq_get(avail, is_list, i) == true or seq_set(avail, is_list, i, true) then opened = opened + 1 end
        end
        local got = g:get_field("RewardHashes")
        local rn, r_list = 0, false
        if got then rn, r_list = seq_count(got) end
        local have = {}
        for i = 0, (rn or 0) - 1 do
            local h = seq_get(got, r_list, i)
            if h then have[h] = true end
        end
        for _, h in ipairs(MERC_REWARDS) do
            if have[h] or (r_list and pcall(got.call, got, "Add", h)) then rewards = rewards + 1; have[h] = true end
        end
    end
    for _, g in ipairs(found.merc_ge) do
        set_all(g:get_field("AvailableCharacter"))
        for _, f in ipairs(MERC_PLAYED) do set_all(g:get_field(f)) end
    end
    local saved = 0
    for _, b in ipairs(found.merc_box) do
        if pcall(b.call, b, "requestSave") then saved = saved + 1 end
    end
    report.merc = string.format("%d stages SSS x %d characters, %d open, %d/%d rewards%s", stages, chars, opened,
        rewards, #MERC_REWARDS, saved > 0 and ", saved" or ", not saved")
    return stages > 0 or opened > 0
end

local function save_busy()
    local slm = mgr("app.SaveLoadManager")
    local ok, busy = false, false
    if slm then ok, busy = pcall(slm.call, slm, "IsNowSaveLoad") end
    return ok and busy == true
end

local function save_system()
    local flow = mgr("app.SaveLoadFlowManager")
    if not flow or save_busy() then return false end
    return (pcall(flow.call, flow, "requestSaveSystemData", false))
end

local merc_pending, merc_seen = false, 0

local function re8_unlock_all()
    local found, visits = collect(false)
    local report = {}
    local ok_cp, ok_vos = false, false
    local ok, err = pcall(function()
        ok_cp = unlock_cp(found, report)
        ok_vos = unlock_vos(found, report)
    end)
    merc_pending, merc_seen = true, 0
    local saved = ok and save_system()
    local summary = string.format("VoS: %s | CP %s | Mercs: applied while The Mercenaries is open | System save: %s",
        report.vos or "?", report.cp or "?", saved and "written" or "not written")
    log.info(string.format("[Trainer] Unlock everything (%d objects scanned): %s", visits, summary))
    if not ok then
        toast("Unlock failed: " .. tostring(err), 0xFFFF6666)
    elseif ok_cp and ok_vos and saved then
        toast("Unlocked: " .. summary, 0xFF44FF88)
    else
        toast("Partly unlocked: " .. summary, 0xFFFFAA44)
    end
end

local function re8_unlock_tick()
    if not merc_pending then return end
    local scene, rt = get_scene(), sdk.typeof("app.MercenariesSaveDataContainer")
    local ok, comps = false, nil
    if scene and rt then ok, comps = pcall(scene.call, scene, "findComponents(System.Type)", rt) end
    local n = ok and comps and seq_count(comps) or 0
    if n == 0 or save_busy() then merc_seen = 0; return end
    merc_seen = merc_seen + 1
    if merc_seen < 2 then return end
    merc_pending = false
    local found = collect(true)
    local report = {}
    local done, err = pcall(unlock_mercs, found, report)
    log.info("[Trainer] Unlock everything, Mercenaries: " .. tostring(done and report.merc or err))
    if done then
        toast("Mercenaries unlocked: " .. tostring(report.merc), 0xFF44FF88)
    else
        toast("Mercenaries unlock failed: " .. tostring(err), 0xFFFF6666)
    end
end

T.re8_unlock_all = re8_unlock_all
T.re8_unlock_tick = re8_unlock_tick
end

-- == NoClip ==
do
local C, R = T.C, T.R
local pctx, php, toast = T.pctx, T.php, T.toast
local nc = {
    pos = nil,
    rot = nil,
    transform = nil,
    cc = nil,
    go = nil,
    rigidbody_set = nil,
    colliders = nil,
    saved = nil,
    hooks_installed = false,
    hook_count = 0,
    input_hook_installed = false,
    ground_hooks_installed = false,
    active = false,
}

-- == Game-active detection ==
local function clear_game_refs()
    RE8.player.go = nil
    RE8.player.transform = nil
    RE8.player.cc = nil
    RE8.player.status = nil
    RE8.player.damage_controller = nil
    RE8.player.hit_controller = nil
    RE8.player.locked = false
    RE8.forget_enemy_cores()
    if T.forget_frozen_enemies then T.forget_frozen_enemies() end
    nc.transform = nil
    nc.cc = nil
    nc.go = nil
    nc.rigidbody_set = nil
    nc.colliders = nil
    nc.anim = nil
    nc.active = false
    R.enemies = {}
    R.total_enemies = 0
    R.hp_ref = nil
    R.frozen_pos = nil
end

-- == RE8 player discovery ==
local nc_last_walk = -10
local nc_walk_found = false

local function re8_find_player_in_scene()
    local scene = nil
    pcall(function() scene = T.get_scene() end)
    if not scene then return nil end
    local first = nil
    pcall(function() first = scene:call("get_FirstTransform") end)
    if not first then return nil end
    local stack = { first }
    local walked = 0
    while #stack > 0 and walked < 60000 do
        local xform = table.remove(stack)
        walked = walked + 1
        local fgo, fxf, fcc
        pcall(function()
            local go = xform:call("get_GameObject")
            if go then
                local name = tostring(go:call("get_Name") or "")
                if name:match("^pl%d+$") then
                    fxf = go:call("get_Transform")
                    pcall(function()
                        fcc = go:call("getComponent(System.Type)", sdk.typeof("via.physics.CharacterController"))
                    end)
                    fgo = go
                end
            end
            local child = xform:call("get_Child")
            while child do stack[#stack + 1] = child; child = child:call("get_Next") end
            local nxt = xform:call("get_Next")
            if nxt then stack[#stack + 1] = nxt end
        end)
        if fgo then return fgo, fxf, fcc end
    end
    return nil
end

local function re8_refresh_player(force)
    local go = RE8.player.go
    if go and sdk.is_managed_object(go) then
        local ok = pcall(go.call, go, "get_Transform")
        if ok then nc_walk_found = true; return true end
        RE8.player.go = nil
        RE8.player.transform = nil
        RE8.player.cc = nil
    end
    local now = os.clock()
    if not force then
        if nc_walk_found then
            if now - nc_last_walk < 2.0 then return false end
        else
            if now - nc_last_walk < 10.0 then return false end
        end
    end
    nc_last_walk = now
    local fgo, fxf, fcc = re8_find_player_in_scene()
    if fgo then
        RE8.player.go = fgo
        RE8.player.transform = fxf
        RE8.player.cc = fcc
        nc_walk_found = true
        return true
    end
    nc_walk_found = false
    return false
end

local function update_game_active()
    local active
    if IS_RE8 then
        active = re8_refresh_player()
    elseif IS_RE7 then
        active = is_supported("get_player_transform") and (BACKEND.get_player_transform() ~= nil) or false
    else
        active = pctx() ~= nil
    end
    if active then
        if not R.in_game then
            R.in_game = true
            RE8.player.locked = false
        end
    elseif R.in_game then
        R.in_game = false
        clear_game_refs()
    end
    return active
end

T.update_game_active = update_game_active
T.clear_game_refs = clear_game_refs

local xf_type    = sdk.find_type_definition("via.Transform")
local m_xf_get_pos = xf_type and xf_type:get_method("get_Position")
local m_xf_set_pos = xf_type and xf_type:get_method("set_Position")
local m_xf_get_rot = xf_type and xf_type:get_method("get_Rotation")
local m_xf_set_rot = xf_type and xf_type:get_method("set_Rotation")

local function nc_call_handle(handle, ...)
    if not handle then return nil, false end
    local ok, result = pcall(function(...) return handle:call(...) end, ...)
    return result, ok
end

local function nc_get_camera_rotation()
    local cam = nil
    pcall(function() cam = sdk.get_primary_camera() end)
    if not cam then return nil end

    local ok_m, matrix = pcall(function() return cam:call("get_WorldMatrix") end)
    if ok_m and matrix then
        local ok_q, quat = pcall(function() return matrix:to_quat() end)
        if ok_q and quat then return quat end
    end

    pcall(function()
        local go = cam:call("get_GameObject")
        if not go then return end
        local xf = go:call("get_Transform")
        if not xf then return end
        local rot, ok2 = nc_call_handle(m_xf_get_rot, xf)
        if ok2 and rot then return rot end
    end)
    return nil
end

local function nc_quat_yaw(q)
    if not q then return 0 end
    local siny = 2 * (q.w * q.y + q.x * q.z)
    local cosy = 1 - 2 * (q.y * q.y + q.x * q.x)
    return math.atan(siny, cosy)
end

local function nc_quat_from_yaw(yaw)
    local h = yaw * 0.5
    return Vector4f.new(0, math.sin(h), 0, math.cos(h))
end

local function nc_quat_rotate(q, v)
    if not q then return v end
    local ux, uy, uz, s = q.x, q.y, q.z, q.w
    local dot_uv = ux*v.x + uy*v.y + uz*v.z
    local dot_uu = ux*ux + uy*uy + uz*uz
    local cx = uy*v.z - uz*v.y
    local cy = uz*v.x - ux*v.z
    local cz = ux*v.y - uy*v.x
    return Vector3f.new(
        2*dot_uv*ux + (s*s - dot_uu)*v.x + 2*s*cx,
        2*dot_uv*uy + (s*s - dot_uu)*v.y + 2*s*cy,
        2*dot_uv*uz + (s*s - dot_uu)*v.z + 2*s*cz
    )
end

local function nc_vec_len(v) return math.sqrt(v.x*v.x + v.y*v.y + v.z*v.z) end
local function nc_vec_norm(v)
    local l = nc_vec_len(v)
    if l < 0.00001 then return Vector3f.new(0,0,0) end
    return Vector3f.new(v.x/l, v.y/l, v.z/l)
end

BACKEND_RE9.nc_resolve = function()
    local ctx = pctx()
    if not ctx then return nil, nil end
    local transform, cc, go, rigidbody_set, colliders = nil, nil, nil, nil, nil
    pcall(function()
        go = ctx:call("get_BodyGameObject")
        if go then transform = go:call("get_Transform") end
    end)
    if not transform then
        pcall(function() transform = ctx:call("get_Transform") end)
    end
    pcall(function()
        local updater = ctx:call("get_Updater")
        if updater then cc = updater:call("get_CharacterController") end
    end)
    if not cc then
        pcall(function() cc = ctx:call("get_CharacterController") end)
    end
    if go then
        pcall(function()
            rigidbody_set = go:call("getComponent(System.Type)", sdk.typeof("via.dynamics.RigidBodySet"))
        end)
        pcall(function()
            colliders = go:call("getComponent(System.Type)", sdk.typeof("via.physics.Colliders"))
        end)
    end
    return transform, cc, go, rigidbody_set, colliders
end

BACKEND_RE8.nc_resolve = function()
    if RE8.player.transform then
        return RE8.player.transform, RE8.player.cc
    end
    if re8_refresh_player(true) then
        return RE8.player.transform, RE8.player.cc
    end
    return nil, nil
end

local function nc_resolve()
    nc.transform = nil
    nc.cc = nil
    nc.go = nil
    nc.rigidbody_set = nil
    nc.colliders = nil
    if not is_supported("nc_resolve") then return false end
    nc.transform, nc.cc, nc.go, nc.rigidbody_set, nc.colliders = BACKEND.nc_resolve()
    if nc.transform and not nc.go then
        pcall(function() nc.go = nc.transform:call("get_GameObject") end)
    end
    if nc.go then
        if not nc.rigidbody_set then
            pcall(function() nc.rigidbody_set = nc.go:call("getComponent(System.Type)", sdk.typeof("via.dynamics.RigidBodySet")) end)
        end
        if not nc.colliders then
            pcall(function() nc.colliders = nc.go:call("getComponent(System.Type)", sdk.typeof("via.physics.Colliders")) end)
        end
        if not nc.anim then
            pcall(function() nc.anim = nc.go:call("getComponent(System.Type)", sdk.typeof("via.motion.Motion")) end)
        end
    end
    return nc.transform ~= nil
end

local function nc_get_pos()
    if not nc.transform then return nil end
    local pos, ok = nc_call_handle(m_xf_get_pos, nc.transform)
    if ok and pos then return pos end
    local ok2, p = pcall(function() return nc.transform:get_Position() end)
    if ok2 and p then return p end
    return nil
end

local function nc_set_pos(pos)
    if not nc.transform or not pos then return false end
    if nc.cc then pcall(function() nc.cc:call("warp") end) end
    local _, ok1 = nc_call_handle(m_xf_set_pos, nc.transform, pos)
    if not ok1 then
        pcall(function() nc.transform:set_position(pos, true) end)
    end
    if nc.cc then pcall(function() nc.cc:call("warp") end) end
    return true
end

local function nc_set_rot(rot)
    if not nc.transform or not rot then return false end
    local _, ok = nc_call_handle(m_xf_set_rot, nc.transform, rot)
    return ok
end

-- == Physics pass-through ==

local function nc_save_originals()
    nc.saved = nil
    if IS_RE7 then
        nc.saved = {}
        return
    end
    if not nc.go then return end
    local s = {}
    pcall(function()
        if nc.rigidbody_set then s.rb_enabled = nc.rigidbody_set:call("get_Enabled") end
    end)
    pcall(function()
        if nc.colliders then
            s.col_enabled = nc.colliders:call("get_Enabled")
            s.col_static = nc.colliders:call("get_Static")
        end
    end)
    pcall(function()
        if nc.cc then s.cc_enabled = nc.cc:call("get_Enabled") end
    end)
    pcall(function()
        if nc.anim then s.anim_enabled = nc.anim:call("get_Enabled") end
    end)
    pcall(function()
        local ctx = pctx()
        if not ctx then return end
        local updater = ctx:call("get_Updater")
        if updater then s.anim_fall_checker = updater:call("get_AnimFallGroundChecker") end
    end)
    nc.saved = s
end

local function nc_disable_collision()
    if IS_RE7 then
        if nc.cc then pcall(function() nc.cc:call("set_Enabled", false) end) end
        return
    end
    if nc.rigidbody_set then
        pcall(function() nc.rigidbody_set:call("set_Enabled", false) end)
    end
    if nc.colliders then
        pcall(function() nc.colliders:call("set_Static", false) end)
        pcall(function() nc.colliders:call("updatePose") end)
        pcall(function() nc.colliders:call("set_Enabled", false) end)
    end
    if nc.cc then
        pcall(function() nc.cc:call("set_Enabled", false) end)
    end
end

local function nc_restore_collision()
    if not nc.saved then return end
    if IS_RE7 then
        if nc.cc then pcall(function() nc.cc:call("set_Enabled", true) end) end
        if nc.transform then
            pcall(function()
                local p = nc.transform:call("get_Position")
                if p then nc.transform:call("set_Position", p) end
            end)
        end
        return
    end
    local s = nc.saved
    if nc.rigidbody_set and s.rb_enabled ~= nil then
        pcall(function() nc.rigidbody_set:call("set_Enabled", s.rb_enabled) end)
    end
    if nc.colliders then
        if s.col_static ~= nil then
            pcall(function() nc.colliders:call("set_Static", s.col_static) end)
        end
        pcall(function() nc.colliders:call("updatePose") end)
        if s.col_enabled ~= nil then
            pcall(function() nc.colliders:call("set_Enabled", s.col_enabled) end)
        end
    end
    if nc.cc then
        if s.cc_enabled ~= nil then
            pcall(function() nc.cc:call("set_Enabled", s.cc_enabled) end)
        end
        pcall(function() nc.cc:call("resetContactTypes") end)
        pcall(function() nc.cc:call("warp") end)
    end
end

-- == Freeze the player's animation while noclip is ON ==
local function nc_disable_animation()
    if IS_RE7 then return end
    if not C.noclip then return end
    if nc.anim then
        pcall(function() nc.anim:call("set_Enabled", false) end)
    end
end

local function nc_restore_animation()
    if IS_RE7 then return end
    if not nc.saved then return end
    if nc.anim and nc.saved.anim_enabled ~= nil then
        pcall(function() nc.anim:call("set_Enabled", nc.saved.anim_enabled) end)
    end
end

-- == Anti-Death Guard Hooks ==
local PREHOOK_CONTINUE = sdk.PreHookResult.CALL_ORIGINAL
local PREHOOK_SKIP     = sdk.PreHookResult.SKIP_ORIGINAL

local function nc_should_block_death()
    return C.noclip and C.noclip_anti_death
end

local function nc_install_hook(type_name, method_names, skip_fn, label)
    local td = sdk.find_type_definition(type_name)
    if not td then return false end
    local m = nil
    for _, name in ipairs(method_names) do
        pcall(function() m = td:get_method(name) end)
        if m then break end
    end
    if not m then
        pcall(function()
            local methods = td:get_methods()
            if not methods then return end
            for _, method in ipairs(methods) do
                local actual = tostring(method:get_name() or "")
                for _, candidate in ipairs(method_names) do
                    local c = candidate:gsub("%(.*", "")
                    if c ~= "" and actual:find(c, 1, true) == 1 then
                        m = method
                        return
                    end
                end
            end
        end)
    end
    if not m then return false end
    local ok = pcall(function()
        sdk.hook(m,
            function() return skip_fn() and PREHOOK_SKIP or PREHOOK_CONTINUE end,
            function(rv) return rv end)
    end)
    if ok then
        nc.hook_count = nc.hook_count + 1
    end
    return ok
end

local function nc_install_hooks()
    if nc.hooks_installed then return end
    nc.hooks_installed = true

    local death_hooks = {
        {"app.PlayerUpdaterBase",   {"updateDeadRequest", "onDead", "checkExecuteDeadActionOnDead", "selectDeadAction", "execSafeProcFallLimit"}},
        {"app.CharacterManager",    {"requestGameOver"}},
        {"app.GameOverManager",     {"requestGameOver", "transitPhase"}},
    }
    for _, h in ipairs(death_hooks) do
        for _, mn in ipairs(h[2]) do
            nc_install_hook(h[1], {mn .. "()", mn}, nc_should_block_death, h[1] .. "." .. mn)
        end
    end

    local setter_hooks = {
        {"app.CharacterManager",    {"set_RequestedGameOver", "set_RequestedGameOverIsFade", "set_IsGameOvered"}},
        {"app.PlayerContext",       {"set_IsDeadStatic"}},
        {"app.PlayerDeadBodyDriver", {"set_IsDeadRelease", "updateCheckDeadSpace", "updateDeadSpaceRayPermit"}},
    }
    for _, h in ipairs(setter_hooks) do
        for _, mn in ipairs(h[2]) do
            nc_install_hook(h[1], {mn .. "(System.Boolean)", mn .. "()", mn}, nc_should_block_death, h[1] .. "." .. mn)
        end
    end

end

-- == Q/E input freeze ==
local NC_QE_VKS = { [0x45] = true, [0x51] = true, [0x43] = true }

local function nc_install_input_hook()
    if nc.input_hook_installed then return end
    local hid = sdk.find_type_definition("app.HIDManager")
    if not hid then return end
    local methods = { "isKeyboardDown", "isKeyboardTrigger", "isKeyboardTriggerRaw", "isKeyboardRelease", "isKeyboardRepeat" }
    local installed = 0
    for _, nm in ipairs(methods) do
        local m = nil
        pcall(function() m = hid:get_method(nm) end)
        if m then
            local ok = pcall(function()
                sdk.hook(m,
                    function(args)
                        local hit = false
                        if args then
                            for _k, v in pairs(args) do
                                if type(v) == "number" and NC_QE_VKS[v] then hit = true; break end
                            end
                        end
                        nc._qe_query = (C.noclip and hit) or nil
                        return sdk.PreHookResult.CALL_ORIGINAL
                    end,
                    function(rv)
                        if nc._qe_query then
                            nc._qe_query = nil
                            return false
                        end
                        return rv
                    end)
            end)
            if ok then installed = installed + 1 end
        end
    end
    if installed > 0 then
        nc.input_hook_installed = true
    end
end

-- == Keep the player grounded while noclip is ON ==
local function nc_install_ground_hooks()
    if nc.ground_hooks_installed then return end
    nc.ground_hooks_installed = true
    local targets = {
        { "app.PlayerContext",     { "get_IsGround", "get_Ground", "get_IsGrounded" } },
        { "app.PlayerUpdaterBase", { "get_IsGround", "get_Ground", "get_IsGrounded" } },
        { "via.physics.CharacterController", { "get_IsGround", "getIsGround", "get_Ground", "isGround", "get_IsGrounded" } },
    }
    for _, t in ipairs(targets) do
        local td = sdk.find_type_definition(t[1])
        if td then
            local m = nil
            for _, nm in ipairs(t[2]) do
                pcall(function() m = td:get_method(nm) end)
                if m then break end
            end
            if m then
                pcall(function()
                    sdk.hook(m,
                        function(args) return sdk.PreHookResult.CALL_ORIGINAL end,
                        function(rv)
                            if C.noclip then
                                if type(rv) == "number" then return 1 end
                                return true
                            end
                            return rv
                        end)
                end)
            end
        end
    end
end

-- == Per-frame ground-field write ==
local function nc_keep_grounded()
    if not C.noclip then return end
    pcall(function()
        local ctx = pctx()
        if not ctx then return end
        pcall(function() ctx:call("set_IsGround", true) end)
        local updater = ctx:call("get_Updater")
        if updater then
            pcall(function() updater:call("set_IsGround", true) end)
            pcall(function() updater:call("set_Velocity", Vector3f.new(0, 0, 0)) end)
        end
    end)
    pcall(function()
        if nc.cc then
            nc.cc:call("set_IsGround", true)
            pcall(function() nc.cc:call("set_Velocity", Vector3f.new(0, 0, 0)) end)
        end
    end)
end

-- == Suppress residual fall damage ==
local function nc_suppress_fall()
    if not C.noclip_no_fall then return end
    pcall(function()
        local ctx = pctx()
        if not ctx then return end
        local updater = ctx:call("get_Updater")
        if not updater then return end
        local env = updater:get_field("<EnvironmentProcessDriver>k__BackingField")
        if env then
            pcall(function() env:call("set_FallDamage", 0) end)
        end
    end)
end

-- == Restore fall system after noclip ==
local function nc_restore_fall()
    local ctx = pctx()
    if not ctx then return end
    pcall(function()
        local updater = ctx:call("get_Updater")
        if not updater then return end
        if nc.saved and nc.saved.anim_fall_checker ~= nil then
            pcall(function() updater:call("set_AnimFallGroundChecker", nc.saved.anim_fall_checker) end)
        end
    end)
end

-- == Main noclip tick (called every frame) ==
local nc_last_tick = os.clock()

local function noclip_tick()
    nc_install_hooks()
    nc_install_input_hook()
    nc_install_ground_hooks()

    if not C.noclip then
        nc.active = false
        return
    end

    nc.active = true
    local now = os.clock()
    local dt = now - nc_last_tick
    nc_last_tick = now
    if dt < 0 or dt > 0.25 then dt = 1/60 end

    if not nc.transform then
        if not nc_resolve() then return end
    end

    if not nc.pos then
        nc.pos = nc_get_pos()
        if not nc.pos then return end
    end

    nc_disable_collision()

    nc_keep_grounded()

    nc_disable_animation()

    local cam_rot = nc_get_camera_rotation()
    if cam_rot then nc.rot = cam_rot end

    local function kd(vk) return reframework:is_key_down(vk) end
    local mx = (kd(0x41) and 1 or 0) - (kd(0x44) and 1 or 0)
    local mz = (kd(0x57) and 1 or 0) - (kd(0x53) and 1 or 0)
    local my = (kd(0x45) and 1 or 0) - ((kd(0x51) or kd(0x43)) and 1 or 0)

    local speed = C.noclip_speed
    local vert_speed = C.noclip_vert_speed
    if kd(0x10) then
        speed = speed * C.noclip_boost
        vert_speed = vert_speed * C.noclip_boost
    elseif kd(0x11) then
        speed = speed * C.noclip_slow
        vert_speed = vert_speed * C.noclip_slow
    end

    local move_yaw = nc_quat_yaw(nc.rot) + math.rad(C.noclip_yaw_offset)
    local move_rot = nc_quat_from_yaw(move_yaw)
    local local_move = Vector3f.new(mx, 0, mz)
    local horizontal = nc_quat_rotate(move_rot, local_move)
    horizontal = Vector3f.new(horizontal.x, 0, horizontal.z)
    if nc_vec_len(horizontal) > 0.00001 then
        horizontal = nc_vec_norm(horizontal)
    end

    local delta_h = Vector3f.new(horizontal.x * speed * dt, 0, horizontal.z * speed * dt)
    local delta_v = Vector3f.new(0, my * vert_speed * dt, 0)
    local delta = Vector3f.new(delta_h.x + delta_v.x, delta_h.y + delta_v.y, delta_h.z + delta_v.z)

    if nc_vec_len(delta) > 0.000001 then
        nc.pos = Vector3f.new(nc.pos.x + delta.x, nc.pos.y + delta.y, nc.pos.z + delta.z)
    end

    nc_set_pos(nc.pos)

    if C.noclip_sync_rotation and nc.rot then
        local yaw = nc_quat_yaw(nc.rot) + math.rad(C.noclip_yaw_offset)
        nc_set_rot(nc_quat_from_yaw(yaw))
    end

    nc_suppress_fall()

    if C.noclip_anti_death then
        pcall(function()
            local h = php()
            if h then
                h:call("set_Invincible", true)
            end
        end)
    end
end

local function noclip_on()
    if not nc_resolve() then
        toast("NoClip: no player context", 0xFFFF6666)
        return
    end
    nc_save_originals()
    nc_disable_collision()
    nc.pos = nc_get_pos()
    nc.rot = nc_get_camera_rotation() or nil
    nc_last_tick = os.clock()
    C.noclip = true
    toast("NoClip ON", 0xFF44FF88)
end

local function noclip_off()
    C.noclip = false
    nc.active = false
    pcall(nc_restore_fall)
    pcall(nc_restore_collision)
    pcall(nc_restore_animation)
    if not C.god_mode then
        if is_supported("god_off") then pcall(BACKEND.god_off) end
    end
    toast("NoClip OFF", 0xFFFF6666)
end

-- == Exports ==

T.noclip_tick = noclip_tick
T.noclip_on = noclip_on
T.noclip_off = noclip_off
T.nc_state = nc
end

-- == Chapters ==
do
local C, R = T.C, T.R
local mgr, toast, get_scene = T.mgr, T.toast, T.get_scene
local cfg_save = T.cfg_save
local CHAPTER_NAMES = {
    ["Chap1_01"]   = "Chapter 1-1",
    ["Chap1_10"]   = "Chapter 1-10",
    ["Chap3_01"]   = "Chapter 3-1",
    ["Chap3_02"]   = "Chapter 3-2",
    ["Chap3_03"]   = "Chapter 3-3",
    ["Chap3_04"]   = "Chapter 3-4 [MARIE'S DOLL]",
    ["Chap3_05"]   = "Chapter 3-5",
    ["Chap3_10"]   = "Chapter 3-10",
    ["Chap3_20"]   = "Chapter 3-20",
    ["Chap3_24"]   = "Chapter 3-24",
    ["Chap3_40"]   = "Chapter 3-40",
    ["Chap4_10"]   = "Chapter 4-10",
    ["Chap4_20"]   = "Chapter 4-20",
    ["Chap4_30"]   = "Chapter 4-30",
    ["Chap4_40"]   = "Chapter 4-40",
    ["Chap4_50"]   = "Chapter 4-50",
    ["Chap5_02"]   = "Chapter 5-2",
    ["Chap5_03"]   = "Chapter 5-3 [TRUE ENDING]",
    ["Chap5_04"]   = "Chapter 5-4 [NORMAL ENDING]",
    ["Chap5_05"]   = "Chapter 5-5",
    ["Chap5_10"]   = "Chapter 5-10",
}

local chapter_scene_names = {}
for scene, _ in pairs(CHAPTER_NAMES) do
    chapter_scene_names[#chapter_scene_names + 1] = scene
end
table.sort(chapter_scene_names)

local chapter_list = {}
for i, scene in ipairs(chapter_scene_names) do
    chapter_list[i] = CHAPTER_NAMES[scene] .. "  [" .. scene .. "]"
end

local chapter_ui = {
    selected_index = 1,
    jump_status = "",
    jump_status_color = 0xFFFFFFFF,
    runtime_scenes = nil,
    progress_discovered = false,
    progress_target_value = 0,
}


-- == MurmurHash2 - matches game's internal hash for progress names ==

local band, bxor, rshift, lshift
if bit then
    band = bit.band; bxor = bit.bxor; rshift = bit.rshift; lshift = bit.lshift
else
    band = load("return function(a,b) return a & b end")()
    bxor = load("return function(a,b) return a ~ b end")()
    rshift = load("return function(a,b) return a >> b end")()
    lshift = load("return function(a,b) return a << b end")()
end

local function mul32(a, b)
    return band(a * b, 0xFFFFFFFF)
end

local function murmur_hash2(str, seed)
    seed = seed or 0xFFFFFFFF
    local len = #str
    local m = 0x5BD1E995
    local h = bxor(seed, len)

    local i = 1
    while i + 3 <= len do
        local k = str:byte(i) + str:byte(i+1) * 0x100 + str:byte(i+2) * 0x10000 + str:byte(i+3) * 0x1000000
        k = mul32(k, m)
        k = bxor(k, rshift(k, 24))
        k = mul32(k, m)
        h = mul32(h, m)
        h = bxor(h, k)
        i = i + 4
    end

    local rem = len - i + 1
    if rem >= 3 then h = bxor(h, lshift(str:byte(i+2), 16)) end
    if rem >= 2 then h = bxor(h, lshift(str:byte(i+1), 8)) end
    if rem >= 1 then
        h = bxor(h, str:byte(i))
        h = mul32(h, m)
    end

    h = bxor(h, rshift(h, 13))
    h = mul32(h, m)
    h = bxor(h, rshift(h, 15))

    return band(h, 0xFFFFFFFF)
end

local function compute_hash(name)
    if not name or name == "" then return nil end
    local ok, result = pcall(murmur_hash2, name)
    if ok then return result end
    return nil
end

-- == Progress Cache - persisted to JSON ==

local PROGRESS_CACHE_FILE = "re9_progress_cache.json"
local chapter_progress_cache = {}
local progress_hook_installed = false
local progress_value_hook_installed = false

pcall(function()
    local data = json.load_file(PROGRESS_CACHE_FILE)
    if data then
        chapter_progress_cache = data
        for _, entries in pairs(chapter_progress_cache) do
            for _, e in ipairs(entries) do
                if not e.values then e.values = {} end
            end
        end
    end
end)

local function save_progress_cache()
    pcall(function() json.dump_file(PROGRESS_CACHE_FILE, chapter_progress_cache) end)
end

local progress_hash_lookup = {}
local function rebuild_hash_lookup()
    progress_hash_lookup = {}
    for scene, entries in pairs(chapter_progress_cache) do
        for idx, entry in ipairs(entries) do
            if entry.hash then
                progress_hash_lookup[entry.hash] = { scene = scene, idx = idx }
            end
        end
    end
end

do
    local fixed = 0
    for _, entries in pairs(chapter_progress_cache) do
        for _, e in ipairs(entries) do
            if not e.hash and e.name then
                e.hash = compute_hash(e.name)
                if e.hash then fixed = fixed + 1 end
            end
        end
    end
    if fixed > 0 then
        save_progress_cache()
        log.info("[Trainer] Recomputed " .. fixed .. " missing hashes in progress cache")
    end
end
rebuild_hash_lookup()

local function cache_progress_name(scene_name, prog_name)
    if not scene_name or not prog_name or prog_name == "" then return end
    if not chapter_progress_cache[scene_name] then
        chapter_progress_cache[scene_name] = {}
    end
    for _, existing in ipairs(chapter_progress_cache[scene_name]) do
        if existing.name == prog_name then return end
    end
    local hash = compute_hash(prog_name)
    table.insert(chapter_progress_cache[scene_name], { name = prog_name, hash = hash, values = {} })
    save_progress_cache()
    rebuild_hash_lookup()
    log.info("[Trainer] Discovered progress name: " .. scene_name .. " -> " .. prog_name
        .. (hash and (" hash=0x" .. string.format("%X", hash)) or ""))
end

local function cache_progress_value(hash, value)
    if not hash or not value then return end
    local lookup = progress_hash_lookup[hash]
    if not lookup then return end
    local entry = chapter_progress_cache[lookup.scene] and chapter_progress_cache[lookup.scene][lookup.idx]
    if not entry then return end
    if not entry.values then entry.values = {} end
    for _, v in ipairs(entry.values) do
        if v == value then return end
    end
    table.insert(entry.values, value)
    table.sort(entry.values)
    save_progress_cache()
    log.info("[Trainer] Discovered progress value: " .. entry.name .. " = " .. tostring(value))
end

-- == Progress Hooks - capture progress names and values during gameplay ==

local function install_progress_value_hook()
    if progress_value_hook_installed then return end
    pcall(function()
        local lfm_td = sdk.find_type_definition("app.LevelFlowManager")
        if not lfm_td then return end
        local method = lfm_td:get_method("requestChangeProgressiveNumber")
        if not method then return end

        sdk.hook(method,
            function(args)
                pcall(function()
                    local hash = sdk.to_int64(args[3]) & 0xFFFFFFFF
                    local value = sdk.to_int64(args[4]) & 0xFFFFFFFF
                    if value >= 0x80000000 then value = value - 0x100000000 end
                    cache_progress_value(hash, value)
                end)
            end,
            function(retval) return retval end
        )
        progress_value_hook_installed = true
    end)
end

local function install_progress_hook()
    if progress_hook_installed then return end
    pcall(function()
        local lfm_td = sdk.find_type_definition("app.LevelFlowManager")
        if not lfm_td then return end

        local reg_m = lfm_td:get_method("registerProgressiveNumber")
        if not reg_m then return end

        sdk.hook(reg_m,
            function(args)
                pcall(function()
                    local user_data = sdk.to_managed_object(args[3])
                    if not user_data then return end

                    local name_list = user_data:get_field("_NameList")
                    if not name_list then return end

                    local count = name_list:call("get_Length") or 0

                    local scene = "unknown"
                    pcall(function()
                        local flow_mgr = mgr("app.MainGameFlowManager")
                        if flow_mgr then
                            local ctrl = flow_mgr:get_field("_CurrentController")
                            if ctrl then
                                scene = ctrl:get_field("_CurrentMainSceneName") or "unknown"
                            end
                        end
                    end)

                    for i = 0, count - 1 do
                        pcall(function()
                            local name = name_list:call("Get", i)
                            if name then
                                cache_progress_name(scene, tostring(name))
                            end
                        end)
                    end
                end)
            end,
            function(retval) return retval end
        )
        progress_hook_installed = true
    end)
end

install_progress_hook()
install_progress_value_hook()

-- == Chapter Info Update - reads scene, scenario time, level progress ==


local chapter_info = {
    scene_name = "Unknown",
    scenario_time = "Unknown",
    level_progress = "Unknown",
    level_progress_name = nil,
    level_progress_no = nil,
    is_main_game = false,
}

BACKEND_RE8.scan_chapter = function()
    local scene_name = "(unknown)"
    pcall(function()
        local scene = get_scene()
        if not scene then return end
        local chapter = nil
        local node = scene:call("get_FirstFolder")
        while node do
            local ok, nm = pcall(node.call, node, "get_Name")
            if ok and nm == "Chapter" then chapter = node; break end
            local ok2, nxt = pcall(node.call, node, "get_Next")
            node = ok2 and nxt or nil
        end
        if not chapter then return end
        local child = chapter:call("get_Child")
        while child do
            local ok, active = pcall(child.call, child, "get_Active")
            if ok and active then
                local ok2, nm = pcall(child.call, child, "get_Name")
                if ok2 and nm then scene_name = nm end
            end
            local ok3, nxt = pcall(child.call, child, "get_Next")
            child = ok3 and nxt or nil
        end
    end)

    local flow_parts = {}
    pcall(function()
        local scene = get_scene()
        if not scene then return end
        local controllers = scene:call("findComponents(System.Type)", sdk.typeof("app.LevelFlowController"))
        local count = controllers and controllers:call("get_Count") or 0
        for i = 0, count - 1 do
            pcall(function()
                local ctrl = controllers:call("get_Item", i)
                local go = ctrl and ctrl:call("get_GameObject")
                local name = go and go:call("get_Name")
                local bt = go and go:call("getComponent(System.Type)", sdk.typeof("via.behaviortree.BehaviorTree"))
                local node_name = bt and bt:call("getCurrentNodeName", 0)
                if name and node_name then
                    flow_parts[#flow_parts + 1] = name .. ": " .. tostring(node_name)
                end
            end)
        end
    end)

    R.chapter_info = {
        scene = scene_name,
        chapter_name = nil,
        progress = nil,
        scenario_time = nil,
        is_main_game = nil,
        level_progress = table.concat(flow_parts, ", "),
        level_progress_name = nil,
    }
    return R.chapter_info
end

BACKEND_RE9.scan_chapter = function()
    local ok, err = pcall(function()
        local flow_mgr = mgr("app.MainGameFlowManager")
        if not flow_mgr then
            chapter_info.scene_name = "(no FlowManager)"
            return
        end
        pcall(function() chapter_info.is_main_game = flow_mgr:call("IsMainGame") end)
        local controller = flow_mgr:get_field("_CurrentController")
        if not controller then
            chapter_info.scene_name = "(no controller)"
            return
        end
        local scene_name = controller:get_field("_CurrentMainSceneName")
        chapter_info.scene_name = scene_name or "(nil)"
    end)
    if not ok then
        chapter_info.scene_name = "(error: " .. tostring(err) .. ")"
    end

    pcall(function()
        local time_mgr = mgr("app.ScenarioTimeManager")
        if not time_mgr then return end
        local current_kind = time_mgr:call("get_CurrentKind")
        if not current_kind then return end
        local name = current_kind:get_field("_Name")
        if name then chapter_info.scenario_time = name end
    end)

    pcall(function()
        local level_mgr = mgr("app.LevelFlowManager")
        if not level_mgr then return end
        local progress_name = level_mgr:call("getDyingProgressName")
        local progress_no = level_mgr:call("getDyingProgressNo")
        if progress_name and progress_name ~= "" then
            chapter_info.level_progress = progress_name
            chapter_info.level_progress_name = progress_name
            chapter_info.level_progress_no = progress_no
            if progress_no then
                chapter_info.level_progress = chapter_info.level_progress .. " (#" .. tostring(progress_no) .. ")"
            end
            local scene = chapter_info.scene_name
            if scene and scene ~= "Unknown" and scene ~= "(nil)" and not scene:find("^%(") then
                cache_progress_name(scene, progress_name)
                if progress_no then
                    local hash = compute_hash(progress_name)
                    if hash then cache_progress_value(hash, progress_no) end
                end
            end
        end
    end)

    R.chapter_info = {
        scene = chapter_info.scene_name,
        chapter_name = CHAPTER_NAMES[chapter_info.scene_name] or nil,
        progress = chapter_info.level_progress_no,
        scenario_time = chapter_info.scenario_time,
        is_main_game = chapter_info.is_main_game,
        level_progress = chapter_info.level_progress,
        level_progress_name = chapter_info.level_progress_name,
    }
    return R.chapter_info
end

local function scan_chapter()
    if is_supported("scan_chapter") then return BACKEND.scan_chapter() end
    return R.chapter_info
end

-- == Per-game backend: RE7 ==

RE7 = {
    enemy_name_map = {
        Em4000 = "Molded", Em4100 = "Four-Legged Molded", Em4200 = "Fat Molded",
        Em3000 = "Jack Baker", Em3001 = "Jack (Boss)", Em3002 = "Jack (Final)",
        Em3100 = "Marguerite", Em3600 = "Eveline", Em2000 = "Mia",
        Em5400 = "Molded (DLC)", Em5510 = "Bug", Em5520 = "Swarm Bug",
        Em8000 = "Jack (Swamp)", Em8100 = "Lucas",
    },
    _eac_rt = nil,
    _mot_rt = nil,
    _cc_rt  = nil,
    diff_names = { [0] = "Easy", [1] = "Normal", [2] = "Madhouse", [3] = "Easy" },
    god_active = false,
}

local function re7_player()
    local om = sdk.get_managed_singleton("app.ObjectManager")
    return om and om:get_field("PlayerObj") or nil
end

local function re7_component(go, type_name)
    if not go then return nil end
    local td = sdk.find_type_definition(type_name)
    if not td then return nil end
    local ok, c = pcall(function()
        return go:call("getComponent(System.Type)", td:get_runtime_type())
    end)
    return ok and c or nil
end

local function re7_rt(cache_key, type_name)
    if not RE7[cache_key] then
        local td = sdk.find_type_definition(type_name)
        RE7[cache_key] = td and td:get_runtime_type() or false
    end
    return RE7[cache_key] or nil
end

local function re7_get_any(obj, names)
    if not obj then return nil end
    for _, n in ipairs(names) do
        local v
        local ok = pcall(function() v = obj:get_field(n) end)
        if ok and v ~= nil then return v end
        ok = pcall(function() v = obj:call("get_" .. n) end)
        if ok and v ~= nil then return v end
    end
    return nil
end

local function re7_dc_hp(dc)
    if not dc then return nil, nil end
    local hi = re7_get_any(dc, { "HealthInfo", "healthInfo", "_HealthInfo" })
    if not hi then return nil, nil end
    local hp  = re7_get_any(hi, { "Health", "health", "_Health", "CurrentHealth" })
    local mhp = re7_get_any(hi, { "MaxHealth", "maxHealth", "_MaxHealth", "DefaultHealth" })
    return hp, mhp
end

local function re7_enemy_friendly(raw_name)
    if not raw_name then return "Enemy" end
    for code, friendly in pairs(RE7.enemy_name_map) do
        if raw_name:find(code) then return friendly end
    end
    return raw_name
end

BACKEND_RE7.get_player_transform = function()
    local p = re7_player()
    if not p then return nil end
    local ok, xf = pcall(p.call, p, "get_Transform")
    return ok and xf or nil
end

BACKEND_RE7.get_player_hp = function()
    local p = re7_player()
    if not p then return nil, nil end
    return re7_dc_hp(re7_component(p, "app.DamageController"))
end

BACKEND_RE7.set_player_hp = function(value)
    local p = re7_player()
    if not p then return false end
    local dc = re7_component(p, "app.DamageController")
    if not dc then return false end
    return (pcall(function()
        local hi = dc:get_field("HealthInfo")
        if hi then hi:set_field("Health", value) end
    end))
end

BACKEND_RE7.get_player_layer = function()
    local p = re7_player()
    if not p then return nil end
    local rt = re7_rt("_mot_rt", "via.motion.Motion")
    local mot = rt and p:call("getComponent(System.Type)", rt)
    if not mot then return nil end
    local ok, l = pcall(mot.call, mot, "getLayer", 0)
    return ok and l or nil
end

BACKEND_RE7.scan_enemies = function()
    local out = {}
    local total = 0
    local seen = {}
    local pp = nil
    pcall(function() pp = ppos() end)
    local eac_rt = re7_rt("_eac_rt", "app.EnemyActionController")

    local function add_from_go(go, eac)
        if not go then return end
        local addr
        pcall(function() addr = go:get_address() end)
        if addr and seen[addr] then return end
        local name = "?"
        pcall(function() name = tostring(go:call("get_Name") or "?") end)
        local is_em_name = (name:match("^[Ee]m%d%d%d%d$") or name:match("^[Ee]m%d%d%d%d_%d+$")) ~= nil
        eac = eac or (eac_rt and go:call("getComponent(System.Type)", eac_rt))
        if not eac and not is_em_name then return end

        local xf = go:call("get_Transform")
        local p = xf and xf:call("get_Position")
        if not p then return end
        if p.x == 0 and p.y == 0 and p.z == 0 and not eac then return end
        if addr then seen[addr] = true end
        total = total + 1
        local pos = { x = p.x, y = p.y, z = p.z }
        local mdc = eac and (re7_get_any(eac, { "MyDamageController", "myDamageController", "DamageController" }))
            or re7_component(go, "app.DamageController")
        local hp, mhp = re7_dc_hp(mdc)
        hp, mhp = hp or 0, mhp or 0
        out[#out + 1] = {
            go = go, name = re7_enemy_friendly(name), raw_name = name,
            hp = hp, mhp = mhp,
            dead = (mhp > 0 and hp <= 0),
            pos = pos, dist = pp and dist3(pos, pp) or 0,
            hp_obj = nil,
            eac = eac,
        }
    end

    pcall(function()
        local om = sdk.get_managed_singleton("app.ObjectManager")
        local mo = om and om:get_field("ManagedObjects")
        if not mo then return end
        local nbuckets = 0
        pcall(function() nbuckets = mo:call("get_Count") or 0 end)
        for b = 0, nbuckets - 1 do
            pcall(function()
                local bucket = mo:call("get_Item", b)
                if not bucket then return end
                local count = bucket:call("get_Count") or 0
                for i = 0, count - 1 do
                    pcall(function() add_from_go(bucket:call("get_Item", i)) end)
                end
            end)
        end
    end)

    pcall(function()
        local scene = get_scene()
        if not scene or not eac_rt then return end
        local comps = scene:call("findComponents(System.Type)", eac_rt)
        local count = comps and comps:call("get_Count") or 0
        for i = 0, count - 1 do
            pcall(function()
                local eac = comps:call("get_Item", i)
                add_from_go(eac and eac:call("get_GameObject"), eac)
            end)
        end
    end)

    R.total_enemies = total
    table.sort(out, function(a, b) return (a.dist or 0) < (b.dist or 0) end)
    return out
end

BACKEND_RE7.god_on  = function() RE7.god_active = true end
BACKEND_RE7.god_off = function() RE7.god_active = false end

BACKEND_RE7.arsenal_tick = function()
end
BACKEND_RE7.arsenal_off = function() end

BACKEND_RE7.kill_all = function()
    local list = #R.enemies > 0 and R.enemies or BACKEND_RE7.scan_enemies()
    local n = 0
    for _, e in ipairs(list) do
        pcall(function()
            local eac = e.eac or (e.go and re7_component(e.go, "app.EnemyActionController"))
            if not eac then return end
            local mdc = eac:get_field("MyDamageController")
            local hi = mdc and mdc:get_field("HealthInfo")
            if hi then hi:set_field("Health", 0); n = n + 1 end
        end)
    end
    if log then log.info(("[Trainer][RE7] Killed %d"):format(n)) end
end

BACKEND_RE7.each_freezable_enemy = function(visit)
    for _, e in ipairs(R.enemies) do
        pcall(function()
            if e.go then visit(e.go, false) end
        end)
    end
end

BACKEND_RE7.set_player_position = function(xf, pos)
    if not xf then return end
    xf:call("set_Position", pos)
end

BACKEND_RE7.nc_resolve = function()
    local p = re7_player()
    if not p then return nil, nil, nil end
    local xf = pcall(p.call, p, "get_Transform") and p:call("get_Transform") or nil
    local cc = re7_component(p, "via.physics.CharacterController")
    return xf, cc, p
end

BACKEND_RE7.scan_chapter = function()
    local scene_name = "(unknown)"
    pcall(function()
        local s = get_scene()
        if s then scene_name = tostring(s:call("get_Name") or "(unknown)") end
    end)

    local chapter_name, chapter_no, difficulty, rank, da_score, play_time
    pcall(function()
        local gm = sdk.get_managed_singleton("app.GameManager")
        if not gm then return end
        chapter_no = gm:get_field("_CurrentChapter")
        pcall(function() chapter_name = tostring(gm:call("getChapterName", chapter_no) or "") end)
        pcall(function() da_score = gm:get_field("RankPoint") end)
        pcall(function() rank = gm:call("getGameRank") end)
        pcall(function() difficulty = gm:get_field("GameDifficulty") end)
        pcall(function() play_time = gm:get_field("ChapterPlayTime") end)
    end)
    if not chapter_name or chapter_name == "" or chapter_name == "nil" then
        chapter_name = chapter_no and ("Chapter " .. tostring(chapter_no)) or nil
    end

    local flow_name
    pcall(function()
        local gf = sdk.get_managed_singleton("app.GameFlowFsmManager")
        if not gf then return end
        local flow_id = gf:get_field("<CurrentMainGameFlow>k__BackingField") or 0
        local names = gf:get_field("GameFlowName")
        if names then
            local ok, nm = pcall(function() return tostring(names:call("get_Item", flow_id) or "") end)
            if ok and nm ~= "" and nm ~= "nil" then flow_name = nm end
        end
    end)

    local progress_bits = {}
    if flow_name then progress_bits[#progress_bits + 1] = flow_name end
    if rank and rank > 0 then
        progress_bits[#progress_bits + 1] = string.format("Rank %d/9 (%d pts)", rank, math.floor(da_score or 0))
    end

    R.chapter_info = {
        scene = scene_name,
        chapter_name = chapter_name,
        progress = chapter_no,
        scenario_time = difficulty and (RE7.diff_names[difficulty] or tostring(difficulty)) or nil,
        is_main_game = (flow_name ~= nil) or nil,
        level_progress = table.concat(progress_bits, "  |  "),
        level_progress_name = flow_name,
    }
    return R.chapter_info
end

BACKEND_RE7.freeze_blocked = function()
    local menus = sdk.get_managed_singleton("app.MenuManager")
    return menus ~= nil and menus:call("isPlayingEvent") == true
end

BACKEND_RE7.scan_area_name = function()
    local maps = sdk.get_managed_singleton("app.MapManager")
    local name = maps and maps:call("getAreaName")
    if name and name ~= "" then R.area_name = tostring(name) end
end

BACKEND_RE7.set_film_grain = function(enabled)
    local scene = get_scene()
    local rt = re7_rt("_grain_rt", "app.FilmGrainController")
    if not scene or not rt then return end
    local controllers = scene:call("findComponents(System.Type)", rt)
    for i = 0, (controllers and controllers:call("get_Count") or 0) - 1 do
        local grain = controllers:call("get_Item", i):get_field("FilmGrain")
        if grain and grain:call("get_Enabled") ~= enabled then grain:call("set_Enabled", enabled) end
    end
end

BACKEND_RE7.toggle_remote_storage = function()
    local menus = sdk.get_managed_singleton("app.MenuManager")
    if not menus then toast("MenuManager not found", 0xFFFF6666); return end
    if menus:call("isOpenItemBoxMenu") then
        if RE7.item_box_handle then RE7.item_box_handle:call("requestClose") end
        RE7.item_box_handle = nil
        return
    end
    if not menus:call("isCanOpenInventoryScreen") then
        toast("The item box cannot open right now", 0xFFFF6666)
        return
    end
    RE7.item_box_handle = menus:call("openItemBoxMenu", 0, 0.0)
end

BACKEND_RE7.difficulty_rows = function()
    local td = sdk.find_type_definition("app.GameManager.Difficulty")
    local rows = {}
    for _, entry in ipairs({ { "Easy", "Easy" }, { "Normal", "Normal" }, { "Hard", "Madhouse" } }) do
        local field = td and td:get_field(entry[1])
        if field then rows[#rows + 1] = { key = entry[1], name = entry[2], value = field:get_data(nil) } end
    end
    return rows
end

BACKEND_RE7.difficulty_current = function()
    local gm = sdk.get_managed_singleton("app.GameManager")
    local value = gm and gm:get_field("GameDifficulty")
    for _, row in ipairs(BACKEND_RE7.difficulty_rows()) do
        if row.value == value then return row.key end
    end
    return nil
end

BACKEND_RE7.difficulty_set = function(row)
    local gm = sdk.get_managed_singleton("app.GameManager")
    if not gm then return false end
    gm:call("set_gameDifficulty", row.value)
    return gm:get_field("GameDifficulty") == row.value
end

BACKEND_RE7.game_timers = function()
    local gm = sdk.get_managed_singleton("app.GameManager")
    local seconds = gm and gm:get_field("ChapterPlayTime")
    if not seconds then return {} end
    return { { index = 0, name = "Play", elapsed_secs = seconds } }
end

BACKEND_RE7.set_playtime = function(seconds)
    local gm = sdk.get_managed_singleton("app.GameManager")
    if gm then gm:set_field("ChapterPlayTime", seconds + 0.0) end
end

BACKEND_RE7.world_tick = function()
    local maps = sdk.get_managed_singleton("app.MapManager")
    if maps then
        if C.map_reveal then
            if RE7.map_full_open_before == nil then
                RE7.map_full_open_before = maps:call("get_MapFullOpen") == true
            end
            maps:call("set_MapFullOpen", true)
        elseif RE7.map_full_open_before ~= nil then
            maps:call("set_MapFullOpen", RE7.map_full_open_before)
            RE7.map_full_open_before = nil
        end
    end
    local gm = sdk.get_managed_singleton("app.GameManager")
    if gm then
        if C.highlight_items then
            if not gm:get_field("IsMegusuriOn") then gm:call("megusuriStart", false, 60.0) end
            RE7.highlight_applied = true
        elseif RE7.highlight_applied then
            gm:call("megusuriEnd")
            RE7.highlight_applied = false
        end
    end
end

local RE7_FAST_FORWARD_SPEED = 32.0
local RE7_FAST_FORWARD_MAX_DELTA = 16.0
local RE7_EVENT_PLAYING = 6
local RE7_MOVIE_PLAYING = 2
local RE7_TITLE_MOVIE = 1

local function re7_seed_skips_cutscenes()
    local shared = rawget(_G, "BIORAND_CUTSCENE_SKIP")
    return type(shared) == "table" and shared.owner == "seed"
end

local function re7_seed_is_skipping()
    local shared = rawget(_G, "BIORAND_CUTSCENE_SKIP")
    return type(shared) == "table" and shared.skipping == true
end

local function re7_application_methods()
    if RE7.speed_get == nil then
        local td = sdk.find_type_definition("via.Application")
        RE7.speed_get = td and td:get_method("get_GlobalSpeed") or false
        RE7.speed_set = td and td:get_method("set_GlobalSpeed") or false
        RE7.max_delta_get = td and td:get_method("get_MaxDeltaTime") or false
        RE7.max_delta_set = td and td:get_method("set_MaxDeltaTime") or false
    end
    return RE7.speed_get or nil, RE7.speed_set or nil, RE7.max_delta_get or nil, RE7.max_delta_set or nil
end

local function re7_event_is_running()
    if RE7.event_manager_field == nil then
        local td = sdk.find_type_definition("app.GameManager")
        RE7.event_manager_field = td and td:get_field("_GameEventMan") or false
    end
    local events = RE7.event_manager_field and RE7.event_manager_field:get_data(nil)
    local running = events and events:get_field("RunningEventControllers")
    return running ~= nil and running:call("get_Count") > 0
end

local function re7_cutscene_motion(controller)
    if not controller or controller:get_field("Process") ~= RE7_EVENT_PLAYING then return nil end
    local motion = controller:get_field("Motion")
    local layer = motion and motion:call("getLayer(System.UInt32)", 0)
    if not layer or layer:call("get_Loop") then return nil end
    return layer
end

local function re7_cutscene_is_skippable()
    if not C.skip_cutscenes or re7_seed_skips_cutscenes() then return false end
    if not re7_event_is_running() then return false end
    local gm = sdk.get_managed_singleton("app.GameManager")
    if not gm or gm:get_field("CurrentPause") ~= 0 then return false end
    return re7_cutscene_motion(re7_component(re7_player(), "app.GameEventActionController")) ~= nil
end

local function re7_end_cutscene_motions()
    local scene = get_scene()
    local rt = re7_rt("_event_actor_rt", "app.GameEventActionController")
    if not scene or not rt then return end
    local controllers = scene:call("findComponents(System.Type)", rt)
    for i = 0, (controllers and controllers:call("get_Count") or 0) - 1 do
        local layer = re7_cutscene_motion(controllers:call("get_Item", i))
        if layer then
            local last_frame = layer:call("get_EndFrame")
            if layer:call("get_Frame") < last_frame then layer:call("set_Frame", last_frame) end
        end
    end
end

local function re7_skip_movie(video)
    if not video or not C.skip_cutscenes or re7_seed_skips_cutscenes() then return end
    if not video:get_field("IsCutinCancel") or video:get_field("VideoType") == RE7_TITLE_MOVIE then return end
    if video:get_field("IsMovieCancel") or video:call("getMovieState") ~= RE7_MOVIE_PLAYING then return end
    video:set_field("IsMovieCancel", true)
end

local function re7_hook_movies()
    if RE7.movie_hooked then return end
    RE7.movie_hooked = true
    local td = sdk.find_type_definition("app.VideoControl")
    local update = td and td:get_method("update")
    if not update then return end
    sdk.hook(update, function(args)
        pcall(function() re7_skip_movie(sdk.to_managed_object(args[2])) end)
    end, function(retval) return retval end)
end

BACKEND_RE7.cutscene_speed_deferred = function()
    return R.cutscene_fast_forward or re7_seed_is_skipping()
end

BACKEND_RE7.cutscene_release = function()
    if not R.cutscene_fast_forward then return end
    R.cutscene_fast_forward = false
    local get, set, get_max_delta, set_max_delta = re7_application_methods()
    if get and set and get:call(nil) == RE7_FAST_FORWARD_SPEED then
        set:call(nil, R.cutscene_speed_before or 1.0)
    end
    if get_max_delta and set_max_delta and R.cutscene_max_delta_before
        and get_max_delta:call(nil) == RE7_FAST_FORWARD_MAX_DELTA then
        set_max_delta:call(nil, R.cutscene_max_delta_before)
    end
end

BACKEND_RE7.cutscene_tick = function()
    re7_hook_movies()
    local get, set, get_max_delta, set_max_delta = re7_application_methods()
    if not get or not set then return end
    if not re7_cutscene_is_skippable() then
        BACKEND_RE7.cutscene_release()
        return
    end
    local speed = get:call(nil)
    local max_delta = get_max_delta and get_max_delta:call(nil)
    if not R.cutscene_fast_forward then
        R.cutscene_speed_before = speed ~= RE7_FAST_FORWARD_SPEED and speed or 1.0
        R.cutscene_max_delta_before = max_delta
        R.cutscene_fast_forward = true
    end
    if set_max_delta and max_delta ~= RE7_FAST_FORWARD_MAX_DELTA then
        set_max_delta:call(nil, RE7_FAST_FORWARD_MAX_DELTA)
    end
    if speed ~= RE7_FAST_FORWARD_SPEED then set:call(nil, RE7_FAST_FORWARD_SPEED) end
    re7_end_cutscene_motions()
end

BACKEND_RE7.world_restore = function()
    local maps = sdk.get_managed_singleton("app.MapManager")
    if maps and RE7.map_full_open_before ~= nil then
        maps:call("set_MapFullOpen", RE7.map_full_open_before)
        RE7.map_full_open_before = nil
    end
    local gm = sdk.get_managed_singleton("app.GameManager")
    if gm and RE7.highlight_applied then
        gm:call("megusuriEnd")
        RE7.highlight_applied = false
    end
end

BACKEND_RE7.itemdb_build = function(db)
    local manager = sdk.get_managed_singleton("app.ItemManager")
    local settings = manager and manager:get_field("_ItemSettings")
    if not settings then error("not ready") end
    local message_td = sdk.find_type_definition("via.gui.message")
    local get_message = message_td and message_td:get_method("get(System.Guid)")
    local category_names = {}
    local sort_td = sdk.find_type_definition("app.ItemSortCategory")
    for _, field in ipairs(sort_td and sort_td:get_fields() or {}) do
        if field:is_static() then category_names[field:get_data(nil)] = field:get_name() end
    end
    local items, categories, seen = {}, {}, {}
    for s = 0, settings:call("get_Count") - 1 do
        local list = settings:call("get_Item", s):get_field("_Settings")
        for i = 0, (list and list:call("get_Count") or 0) - 1 do
            local data = list:call("get_Item", i)
            local id = data and data:get_field("ItemDataID")
            local category = data and category_names[data:get_field("SortCategory")] or "Other"
            if id and id ~= "" and not seen[id] and data:get_field("CanStoreItembox")
                and category ~= "ItemDummy" and category ~= "Invalid" then
                seen[id] = true
                local name = id
                if get_message then
                    local found, text = pcall(get_message.call, get_message, nil, data:get_field("NameMsg"))
                    local plain = found and text and tostring(text):gsub("<[^>]+>", "") or ""
                    if plain ~= "" then name = plain end
                end
                items[#items + 1] = {
                    id = id, name = name, caption = "", category = category,
                    base_cap = math.max(1, data:get_field("MaxStackNum") or 1), id_text = id, can_add = true,
                }
                categories[category] = true
            end
        end
    end
    if #items == 0 then error("no items found") end
    local names = {}
    for category in pairs(categories) do names[#names + 1] = category end
    table.sort(names)
    table.insert(names, 1, "All")
    db.items, db.categories, db.built = items, names, true
    log.info(("[Trainer][RE7] Item catalog: %d items loaded"):format(#items))
end

BACKEND_RE7.item_add = function(item, count)
    local inventory = re7_component(re7_player(), "app.Inventory")
    local box = inventory and inventory:get_field("<ItemBoxData>k__BackingField")
    if not box then toast("Item box not found", 0xFFFF6666); return end
    local amount = count or item.base_cap
    if box:call("addItem(System.String, System.Int32, app.WeaponGun.WeaponGunSaveData)", item.id, amount, nil) then
        toast(("Added to the item box: %d x %s"):format(amount, item.name), 0xFF44FF88)
    else
        toast("The item box has no room for " .. item.name, 0xFFFF6666)
    end
end

do
    local WATCH_SAVE_TICKS = 300
    local WATCH_LOAD_TICKS = 900

    local sm, svc_sing, svc_td
    local function resolve()
        if not sm then sm = sdk.get_managed_singleton("app.SaveDataManager") end
        if not svc_sing then
            svc_sing = sdk.get_native_singleton("via.storage.saveService.SaveService")
        end
        if not svc_td then
            svc_td = sdk.find_type_definition("via.storage.saveService.SaveService")
        end
        return sm
    end

    local function can_save()
        resolve()
        local blocked = false
        pcall(function() blocked = sm:call("isCantSave") end)
        return not blocked
    end
    local function svc_call(name, ...)
        resolve()
        if not svc_sing or not svc_td then return nil end
        local ok, r = pcall(sdk.call_native_func, svc_sing, svc_td, name, ...)
        return ok and r or nil
    end
    local function ticks_to_str(ticks)
        ticks = tonumber(ticks)
        if not ticks or ticks <= 0 then return "" end
        local unix = (ticks / 10000000) - 62135596800
        if unix <= 0 then return "" end
        return os.date("%Y-%m-%d %H:%M", math.floor(unix))
    end
    local function slot_max()
        resolve()
        local n = tonumber(sm:get_field("SLOT_MAX_PS4"))
        return (n and n > 0) and n or 28
    end
    local function check_slot(off)
        if not off or off < 0 or off >= slot_max() then
            toast("Slot " .. (off and (off + 1) or "?") .. " is outside RE7's 1-"
                  .. slot_max() .. " range", 0xFFFF6666)
            return false
        end
        return true
    end

    local function slot_detail(slot)
        local cnt = tonumber(svc_call("getSaveFileDetailTblCount")) or 0
        for i = 0, cnt - 1 do
            local det = svc_call("getSaveFileDetailTbl(System.UInt64)", i)
            if det then
                local ok, s = pcall(function() return tonumber(det:call("get_Slot")) end)
                if ok and s == slot then return det end
            end
        end
        return nil
    end

    local function slot_ts(slot)
        local det = slot_detail(slot)
        if not det then return nil end
        local ok, ts = pcall(function() return tonumber(det:call("get_LastUpdateTimeStamp")) end)
        return ok and ts or nil
    end

    local pending = nil
    local sop_ticks = 0

    local function arm(kind, slot)
        resolve()
        local prev_err, prev_res, prev_ts = false, nil, nil
        pcall(function()
            prev_err = sm:get_field("_IsLoadError")
            if kind == "save" then
                prev_res = tonumber(sm:get_field("_SaveFileResult"))
                prev_ts = slot_ts(slot)
            end
        end)
        pending = {
            kind = kind, slot = slot, prev_err = prev_err, prev_res = prev_res,
            prev_ts = prev_ts,
            deadline = sop_ticks + (kind == "save" and WATCH_SAVE_TICKS or WATCH_LOAD_TICKS),
        }
    end

    local function finish(ok, msg, col)
        pending = nil
        pcall(refresh_saves)
        toast(msg, ok and col or 0xFFFF6666)
    end

    BACKEND_RE7.reports_async = true

    BACKEND_RE7.init_save = function() return resolve() ~= nil end

    BACKEND_RE7.do_quicksave = function()
        resolve()
        if not can_save() then return false end
        return (pcall(function() sm:call("saveFileAuto", false) end))
    end

    BACKEND_RE7.do_save = function(_cat, off)
        resolve()
        off = tonumber(off)
        if not check_slot(off) then return false end
        if not can_save() then
            if (pcall(function() sm:call("saveFileAuto", false) end)) then
                toast("\xF0\x9F\x92\xBE Quick Saved (checkpoint)", 0xFF44BB44)
                return true
            end
            toast("Can't save right now", 0xFFFF6666)
            return false
        end
        local is_new = false
        pcall(function()
            is_new = (slot_detail(off) == nil) and not sm:call("isExistData", off)
        end)
        local ok, err = pcall(function()
            local msd = sm:get_field("_MySaveData")
            if not msd then error("_MySaveData is nil") end
            sm:call("prepareToSaveCharacterData")
            sm:call("prepareToSavePlayerData")
            sm:call("setSaveDataDetail", msd, is_new)
            local detail = sm:call("createSaveFileDetailGame")
            sm:call("saveFileGameSaveData", msd, off, detail)
        end)
        if not ok then
            toast("Save slot " .. (off + 1) .. " failed: " .. tostring(err), 0xFFFF6666)
            return false
        end
        arm("save", off)
        return true
    end

    BACKEND_RE7.do_load = function(_cat, off)
        resolve()
        off = tonumber(off)
        if not check_slot(off) then return false end
        if not slot_detail(off) then
            if (pcall(function() sm:call("loadFileAuto") end)) then
                toast("Slot " .. (off + 1) .. " is empty - loading checkpoint", 0xFF4488DD)
                return true
            end
            toast("Slot " .. (off + 1) .. " is empty - nothing to load", 0xFFFF6666)
            return false
        end
        if not (pcall(function()
            sm:call("loadFileAutoRequest", off, false, false, false)
        end)) then
            toast("Load slot " .. (off + 1) .. " request failed", 0xFFFF6666)
            return false
        end
        arm("load", off)
        return true
    end

    BACKEND_RE7.refresh_saves = function()
        resolve()
        local details = {}
        local cnt = tonumber(svc_call("getSaveFileDetailTblCount")) or 0
        for i = 0, cnt - 1 do
            local det = svc_call("getSaveFileDetailTbl(System.UInt64)", i)
            if det then
                local ok, slot = pcall(function() return tonumber(det:call("get_Slot")) end)
                if ok and slot then details[slot] = det end
            end
        end
        local slots = {}
        for slot = 0, slot_max() - 1 do
            local det = details[slot]
            local sub, ts = nil, nil
            if det then
                pcall(function() sub = det:call("get_SubTitle") end)
                pcall(function() ts = det:call("get_LastUpdateTimeStamp") end)
            end
            slots[#slots + 1] = {
                cat = QUICK_SAVE_CAT,
                off = slot,
                display = slot + 1,
                empty = (det == nil),
                difficulty = "?",
                objective = sub and tostring(sub) or "",
                datetime = ticks_to_str(ts),
                ng_plus = nil,
                auto_save = false,
            }
        end
        R.save_slots = slots
        R.save_time = os.date("%H:%M:%S")
    end

    BACKEND_RE7.save_op_tick = function()
        resolve()
        sop_ticks = sop_ticks + 1
        if not pending then return end
        local p = pending
        if sop_ticks > p.deadline then
            local what = (p.kind == "save") and "Save" or "Load"
            local why = (p.kind == "load" and not p.seen)
                        and "request was not serviced" or "timed out"
            finish(false, what .. " slot " .. (p.slot + 1) .. " " .. why, 0xFFFF6666)
            return
        end
        if p.kind == "save" then
            local saving, res = true, nil
            pcall(function()
                saving = sm:call("isNowSaving")
                res = tonumber(sm:get_field("_SaveFileResult"))
            end)
            if not saving then
                if res and res >= 10 then
                    finish(false, "Save slot " .. (p.slot + 1) .. " failed (code "
                           .. res .. ")", 0xFFFF6666)
                else
                    local ts = slot_ts(p.slot)
                    if (ts and ts ~= p.prev_ts) or (res == 2 and p.prev_res ~= 2) then
                        finish(true, "\xF0\x9F\x92\xBE Saved to slot " .. (p.slot + 1),
                               0xFF44BB44)
                    end
                end
            end
        else
            local loading, latch, err = false, false, false
            pcall(function()
                loading = sm:call("isNowLoading")
                latch = sm:get_field("_LoadFileAutoRequest")
                err = sm:get_field("_IsLoadError")
            end)
            if loading or latch then p.seen = true end
            if err and not p.prev_err then
                finish(false, "Load slot " .. (p.slot + 1) .. " failed", 0xFFFF6666)
            elseif p.seen and not loading and not latch then
                finish(true, "\xF0\x9F\x94\x84 Loaded slot " .. (p.slot + 1), 0xFF4488DD)
            end
        end
    end
end

-- == Jump Continuation - monitors transition, optionally sets progress ==

local jump_cont = {
    active = false,
    target_scene = nil,
    state = nil,
    frame_count = 0,
    last_running = nil,
    saw_scene_flow = false,
    progress_hash = nil,
    progress_value = nil,
}

local function process_jump_continuation()
    if not jump_cont.active then return end
    jump_cont.frame_count = jump_cont.frame_count + 1
    local f = jump_cont.frame_count

    local stm = mgr("app.SceneTransitionManager")
    local is_running = false
    if stm then pcall(function() is_running = stm:call("get_IsRunningTransition") end) end

    if jump_cont.state == "wait_transition" then
        if is_running then jump_cont.saw_scene_flow = true end

        if is_running ~= jump_cont.last_running then
            log.info("[Trainer] JUMP-CONT[f:" .. f .. "]: IsRunningTransition=" .. tostring(is_running))
            jump_cont.last_running = is_running
        end

        if not is_running and jump_cont.saw_scene_flow then
            log.info("[Trainer] JUMP-CONT[f:" .. f .. "]: transition complete - in gameplay")

            if jump_cont.progress_hash then
                pcall(function()
                    local level_mgr = mgr("app.LevelFlowManager")
                    if level_mgr then
                        level_mgr:call("requestChangeProgressiveNumber",
                            jump_cont.progress_hash, jump_cont.progress_value or 1)
                        log.info("[Trainer] JUMP-CONT: set progress hash="
                            .. string.format("0x%X", jump_cont.progress_hash)
                            .. " value=" .. tostring(jump_cont.progress_value))
                    end
                end)
                chapter_ui.jump_status = "Jumped to " .. (jump_cont.target_scene or "?")
                    .. " (progress set)"
            else
                chapter_ui.jump_status = "Jumped to " .. (jump_cont.target_scene or "?")
            end
            chapter_ui.jump_status_color = 0xFF00FF00
            jump_cont.active = false

            pcall(function()
                local fm = mgr("app.MainGameFlowManager")
                if fm then fm:call("resetOverrideNextJumpScene") end
            end)
            return
        end

        if f > 3600 then
            log.info("[Trainer] JUMP-CONT: timeout (running=" .. tostring(is_running)
                .. " saw_flow=" .. tostring(jump_cont.saw_scene_flow) .. ")")
            chapter_ui.jump_status = "Jump timeout"
            chapter_ui.jump_status_color = 0xFFFF8800
            jump_cont.active = false
            pcall(function()
                local fm = mgr("app.MainGameFlowManager")
                if fm then fm:call("resetOverrideNextJumpScene") end
            end)
        end
    end
end

-- == Jump To Chapter - with optional progress entry ==

local function jump_to_chapter(scene_name, progress_entry)
    if jump_cont.active then
        log.info("[Trainer] JUMP: cancelling previous jump")
        jump_cont.active = false
        pcall(function()
            local fm = mgr("app.MainGameFlowManager")
            if fm then fm:call("resetOverrideNextJumpScene") end
        end)
    end

    local flow_mgr = mgr("app.MainGameFlowManager")
    if not flow_mgr then return false, "MainGameFlowManager not found" end

    local stm = mgr("app.SceneTransitionManager")
    if not stm then return false, "SceneTransitionManager not found" end

    local already_running = false
    pcall(function() already_running = stm:call("get_IsRunningTransition") end)
    if already_running then
        log.info("[Trainer] JUMP: transition already running, aborting")
        return false, "Transition already in progress"
    end

    log.info("[Trainer] JUMP: target=" .. scene_name
        .. (progress_entry and (" progress=" .. progress_entry.name) or ""))

    local ok_override, err_override = pcall(function()
        flow_mgr:call("setOverrideNextJumpScene", scene_name)
    end)
    if not ok_override then
        log.info("[Trainer] JUMP: setOverrideNextJumpScene failed: " .. tostring(err_override))
        return false, "setOverrideNextJumpScene failed"
    end
    log.info("[Trainer] JUMP: setOverrideNextJumpScene(" .. scene_name .. ")")

    local ok_jump, err_jump = pcall(function()
        stm:call("requestMainGameJump(System.Boolean)", false)
    end)
    if not ok_jump then
        log.info("[Trainer] JUMP: requestMainGameJump(false) failed: " .. tostring(err_jump))
        return false, "requestMainGameJump failed: " .. tostring(err_jump)
    end
    log.info("[Trainer] JUMP: requestMainGameJump(false) called on SceneTransitionManager")

    jump_cont.active = true
    jump_cont.target_scene = scene_name
    jump_cont.state = "wait_transition"
    jump_cont.frame_count = 0
    jump_cont.last_running = nil
    jump_cont.saw_scene_flow = false

    if progress_entry and progress_entry.hash and progress_entry.value then
        jump_cont.progress_hash = progress_entry.hash
        jump_cont.progress_value = progress_entry.value
        log.info("[Trainer] JUMP: will set progress " .. progress_entry.name
            .. " (hash=0x" .. string.format("%X", progress_entry.hash)
            .. " value=" .. tostring(progress_entry.value) .. ") after transition")
    else
        jump_cont.progress_hash = nil
        jump_cont.progress_value = nil
    end

    return true, "Jump to " .. scene_name .. " initiated"
end

-- == Return to Title ==

local function return_to_title()
    pcall(function()
        jump_cont.active = false
        local stm = mgr("app.SceneTransitionManager")
        if stm then
            stm:call("requestTitleSceneJump", false)
            log.info("[Trainer] Requested title scene jump")
        end
    end)
end

-- == Exports ==

T.scan_chapter = scan_chapter
T.jump_to_chapter = jump_to_chapter
T.process_jump_continuation = process_jump_continuation
T.jump_cont = jump_cont
end

-- == Difficulty ==
do
local C, R = T.C, T.R
local mgr, toast = T.mgr, T.toast
local DIFFICULTY_IDS = {"ID0010", "ID0020", "ID0030", "ID0040"}
local DIFFICULTY_NAMES = {
    ID0010 = "Casual", ID0020 = "Modern", ID0030 = "Classic", ID0040 = "Insanity",
}

local _diff_state = {
    current = nil,
    rows = {},
    scanned = false,
}

local function difficulty_overwrite_enabled()
    return C.difficulty_overwrite == true
end

local function difficulty_refresh()
    if is_supported("difficulty_current") then _diff_state.current = BACKEND.difficulty_current() end
end

local function difficulty_scan()
    if is_supported("difficulty_rows") then
        _diff_state.rows = BACKEND.difficulty_rows()
        difficulty_refresh()
        _diff_state.scanned = true
        return
    end
    _diff_state.rows = {}
    pcall(function()
        local td = sdk.find_type_definition("app.GameDifficultyID")
        if not td then return end
        for _, key in ipairs(DIFFICULTY_IDS) do
            pcall(function()
                local f = td:get_field(key)
                if f and f:is_static() then
                    local v = f:get_data(nil)
                    _diff_state.rows[#_diff_state.rows + 1] = {
                        key = key,
                        name = DIFFICULTY_NAMES[key] or key,
                        value = v,
                    }
                end
            end)
        end
    end)
    pcall(function()
        local diff_mgr = mgr("app.GameDifficultyManager")
        if not diff_mgr then return end
        local diff = nil
        pcall(function() diff = diff_mgr:call("get_DifficultyID()") end)
        if not diff then pcall(function() diff = diff_mgr:call("get_DifficultyID") end) end
        if not diff then pcall(function() diff = diff_mgr:get_field("_DifficultyID") end) end
        if diff then
            local ok2, s = pcall(function() return tostring(diff:call("ToString()") or diff) end)
            if ok2 and s then _diff_state.current = s end
        end
    end)
    _diff_state.scanned = true
end

local function difficulty_apply(row)
    if not row or not row.key then toast("Invalid difficulty", 0xFFFF6666); return end
    if not difficulty_overwrite_enabled() then
        toast("Tick 'Overwrite Difficulty' to force a change", 0xFFFFAA44)
        return
    end
    if is_supported("difficulty_set") then
        local called, applied = pcall(BACKEND.difficulty_set, row)
        if called and applied then
            _diff_state.current = row.key
            toast("Difficulty: " .. row.name, 0xFF44DDFF)
        else
            toast("Difficulty change failed", 0xFFFF6666)
        end
        return
    end
    local ok = false
    local enum_val = nil
    pcall(function()
        local td = sdk.find_type_definition("app.GameDifficultyID")
        if not td then return end
        local f = td:get_field(row.key)
        if not f then return end
        enum_val = f:get_data(nil)
    end)
    if enum_val == nil then toast("Could not resolve difficulty enum", 0xFFFF6666); return end

    pcall(function()
        local diff_mgr = mgr("app.GameDifficultyManager")
        if not diff_mgr then toast("GameDifficultyManager not found - load a save first", 0xFFFF6666); return end
        pcall(function() diff_mgr:call("set_DifficultyID(app.GameDifficultyID)", enum_val); ok = true end)
        if not ok then pcall(function() diff_mgr:call("set_DifficultyID", enum_val); ok = true end) end
        if not ok then pcall(function() diff_mgr:call("setOverwriteDifficultyData(app.GameDifficultyID)", enum_val); ok = true end) end
        if not ok then pcall(function() diff_mgr:call("setOverwriteDifficultyData", enum_val); ok = true end) end
        if not ok then
            pcall(function()
                local bf = diff_mgr:get_type_definition():get_field("_DifficultyID")
                if bf then
                    local off = bf:get_offset_from_base()
                    if off and off > 0 then
                        diff_mgr:write_dword(off, enum_val)
                        ok = true
                    end
                end
            end)
        end
    end)
    if ok then
        _diff_state.current = row.key
        toast("Difficulty → " .. row.name, 0xFF44DDFF)
    else
        toast("Difficulty change failed - no compatible API found", 0xFFFF6666)
    end
end

pcall(difficulty_scan)

T._diff_state = _diff_state
T.difficulty_scan = difficulty_scan
T.difficulty_refresh = difficulty_refresh
T.difficulty_apply = difficulty_apply
end

-- == Item Indicator ==
do
local C, R = T.C, T.R
local mgr, toast = T.mgr, T.toast
local dist3 = T.dist3
local ppos = T.ppos
local get_scene = T.get_scene
local _message_td = sdk.find_type_definition("via.gui.message")
local _message_get = _message_td and _message_td:get_method("get")
local _item_category_td = sdk.find_type_definition("app.ItemCategory")

local _item_category_map = {}
pcall(function()
    if _item_category_td then
        local fields = _item_category_td:get_fields()
        for _, f in ipairs(fields) do
            if f:is_static() and f:get_type() == _item_category_td then
                local val = f:get_data(nil)
                _item_category_map[val] = f:get_name()
            end
        end
    end
end)

local _item_spawner_type = nil
pcall(function()
    _item_spawner_type = sdk.typeof("app.ItemSpawner")
end)

local function remove_str_tag(text)
    if not text then return "" end
    return text:gsub("<[^>]+>", "")
end

local function get_item_detail(item_id)
    if R.item_detail_cache[item_id] then
        return R.item_detail_cache[item_id]
    end
    local data = nil
    pcall(function()
        local im = mgr("app.ItemManager")
        if not im then return end
        local catalog = im:get_field("_ItemCatalog")
        if not catalog then return end
        local detail = catalog:call("getValue", item_id, nil)
        if not detail then return end
        local msg_id = detail:get_field("_NameMessageId")
        local name = _message_get and _message_get:call(nil, msg_id) or nil
        local cat_val = detail:get_field("_ItemCategory")
        data = {
            name = name and remove_str_tag(tostring(name)) or ("Item#" .. tostring(item_id)),
            category = _item_category_map[cat_val] or "Unknown",
            is_key = (_item_category_map[cat_val] == "KeyItem"),
        }
    end)
    if data then R.item_detail_cache[item_id] = data end
    return data
end

local function is_item_in_gimmick(go)
    if not go then return false end
    local result = false
    pcall(function()
        local xf = go:call("get_Transform")
        if not xf then return end
        local parent = xf:call("get_Parent")
        if not parent then return end
        local pgo = parent:call("get_GameObject")
        if not pgo then return end
        local pname = pgo:call("get_Name")
        if pname and type(pname) == "string" and pname:sub(1, 5) == "sm81_" then
            result = true
        end
    end)
    return result
end

local _re8_item_spawn_rt, _re8_props_spawn_rt = nil, nil
pcall(function()
    _re8_item_spawn_rt = sdk.find_type_definition("app.Spawn.ItemSpawnInfo"):get_runtime_type()
    _re8_props_spawn_rt = sdk.find_type_definition("app.Spawn.PropsSpawnInfo"):get_runtime_type()
end)

local function height_suffix(pos, pp)
    if pos.y > pp.y + 4 then return " ↑" end
    if pos.y < pp.y - 4 then return " ↓" end
    return ""
end

local function re8_components(scene, rt)
    local comps = rt and scene:call("findComponents(System.Type)", rt)
    local n = comps and comps:call("get_Count") or 0
    return comps, math.min(n, 1000)
end

local function re8_put(key, go, pos, dist, pp, now, entry)
    entry.pos, entry.dist, entry.update_time = pos, dist, now
    entry.suffix = height_suffix(pos, pp)
    pcall(function()
        if T.extract_go_addr then entry.go_addr = T.extract_go_addr(go) end
        entry.go_name = tostring(go:call("get_Name"))
    end)
    R.item_indicators[key] = entry
end

local function scan_re8_spawns(scene, pp, now)
    local comps, n = re8_components(scene, _re8_item_spawn_rt)
    for i = 0, n - 1 do
        pcall(function()
            local s = comps:call("get_Item", i)
            if s:get_field("ForMercenaries") then return end
            local inst = s:get_field("IsSpawned") and s:get_field("SpawnInstance") or nil
            if inst then
                if not C.show_item_core or not inst:call("get_Draw") then return end
            elseif not C.show_item_spawner or s:get_field("IsReferencePropsSpawnInfo") then
                return
            end
            local go = s:call("get_GameObject")
            local pos = (inst or go):call("get_Transform"):call("get_Position")
            local dist = dist3(pos, pp)
            if dist > C.item_distance then return end
            local id = s:call("get_spawnItemId")
            if (not id or id == 0) and inst then id = s:get_field("RequestDropItemID") end
            local info = id and id ~= 0 and T.re8_item_info(id)
            if not info then return end
            local stack = s:call("get_spawnStackNum") or 1
            re8_put(s:get_address(), go, pos, dist, pp, now, {
                name = stack > 1 and ("%s x%d"):format(info.name, stack) or info.name,
                category = inst and info.category or "Spawner",
                is_key = info.is_key,
                guid = tostring(s:call("get_myGUID"):call("ToString()")),
                source = inst and "core" or "spawner",
            })
        end)
    end
end

local function scan_re8_props(scene, pp, now)
    local comps, n = re8_components(scene, _re8_props_spawn_rt)
    for i = 0, n - 1 do
        pcall(function()
            local s = comps:call("get_Item", i)
            local go = s:call("get_GameObject")
            local go_name = tostring(go:call("get_Name"))
            local is_goat = go_name:find("^PropsSpawnInfo_BonusTotem") ~= nil
            local is_box = go_name:find("^PropsSpawnInfo_ItemBox") ~= nil
            if not ((is_goat and C.show_raccoon) or (is_box and C.show_box_items)) then return end
            local save = s:get_field("SaveProxy")
            if save and save:get_field("IsBroken") then return end
            local inst = s:get_field("IsSpawned") and s:get_field("SpawnInstance") or nil
            local pos = (inst or go):call("get_Transform"):call("get_Position")
            local dist = dist3(pos, pp)
            if dist > C.item_distance then return end
            local name, is_key = "Goat of Warding", false
            if is_box then
                local child = s:get_field("ChildItemSpawnInfo")
                local cid = child and child:call("get_spawnItemId")
                local info = cid and cid ~= 0 and T.re8_item_info(cid)
                name = info and ("Crate: " .. info.name) or "Crate"
                is_key = info and info.is_key or false
            end
            re8_put(s:get_address(), go, pos, dist, pp, now, {
                name = name,
                category = is_goat and "Goat" or "Box",
                is_key = is_key,
                guid = tostring(s:call("get_myGUID"):call("ToString()")),
            })
        end)
    end
end

local function scan_indicator_items_re8()
    local now = os.clock()
    if now - R.item_last_scan < C.item_scan_interval then return end
    R.item_last_scan = now
    local pp = ppos()
    local scene = get_scene()
    if not pp or not scene then return end
    if C.show_item_core or C.show_item_spawner then pcall(scan_re8_spawns, scene, pp, now) end
    if C.show_box_items or C.show_raccoon then pcall(scan_re8_props, scene, pp, now) end
    for addr, itm in pairs(R.item_indicators) do
        if now - itm.update_time > C.item_scan_interval + 1.0 then
            R.item_indicators[addr] = nil
        end
    end
end

local function scan_indicator_items()
    if not C.show_items then return end
    if IS_RE8 then return scan_indicator_items_re8() end
    local now = os.clock()
    if now - R.item_last_scan < C.item_scan_interval then return end
    R.item_last_scan = now

    local pp = ppos()
    if not pp then return end

    pcall(function()
        local im = mgr("app.ItemManager")
        if not im then return end
        local list = im:get_field("_ValidateCheckItems")
        if not list then return end
        local ok, count = pcall(list.call, list, "get_Count")
        if not ok or not count or count <= 0 then return end
        for i = 0, math.min(count - 1, 200) do
            pcall(function()
                local item = list:call("get_Item", i)
                if not item then return end
                local ok2, setupped = pcall(item.call, item, "get_Setupped")
                if not ok2 or not setupped then return end
                local go = item:call("get_GameObject")
                if not go then return end
                local is_draw = go:call("get_Draw")
                if not is_draw or is_item_in_gimmick(go) then return end
                local xf = go:call("get_Transform")
                if not xf then return end
                local pos = xf:call("get_Position")
                if not pos then return end
                local dist = dist3(pos, pp)
                if dist > C.item_distance then return end
                local ok3, item_id = pcall(item.call, item, "get_ItemID")
                if not ok3 then return end
                local detail = get_item_detail(item_id)
                if not detail then return end
                local addr = item:get_address()
                local go_guid = nil
                local go_addr = nil
                local go_name = nil
                pcall(function()
                    if T.extract_go_guid then go_guid = T.extract_go_guid(go) end
                    if T.extract_go_addr then go_addr = T.extract_go_addr(go) end
                    go_name = go:call("get_Name")
                    if go_name then go_name = tostring(go_name) end
                end)
                if not C.show_item_core then return end
                local suffix = ""
                if pos.y > pp.y + 4 then suffix = " ↑"
                elseif pos.y < pp.y - 4 then suffix = " ↓" end
                R.item_indicators[addr] = {
                    name = detail.name,
                    pos = pos,
                    category = detail.category,
                    is_key = detail.is_key,
                    dist = dist,
                    suffix = suffix,
                    update_time = now,
                    guid = go_guid,
                    source = "core",
                    go_addr = go_addr,
                    go_name = go_name,
                }
            end)
        end
    end)

    if C.show_box_items or C.show_raccoon then
        pcall(function()
            local gm = mgr("app.GimmickManager")
            if not gm then return end
            local db = gm:get_field("_GimmickCoreDB")
            if not db then return end
            local entries = db:get_field("_entries")
            if not entries then return end
            local ok, size = pcall(entries.call, entries, "get_size")
            if not ok or not size or size <= 0 then return end
            local GimmickLabels = { Gm17="Box", Gm16="Barrel", Gm15="Jar", Gm18="Box", Gm19="Cabinet" }
            for i = 0, math.min(size - 1, 1000) do
                pcall(function()
                    local entry = entries:call("get_element", i)
                    if not entry then return end
                    local core = entry:get_field("value")
                    if not core then return end
                    local is_done = core:get_field("_IsDone")
                    if is_done then return end
                    local go = core:call("get_GameObject")
                    if not go then return end
                    local xf = go:call("get_Transform")
                    if not xf then return end
                    local pos = xf:call("get_Position")
                    if not pos then return end
                    local dist = dist3(pos, pp)
                    if dist > C.item_distance then return end
                    local bases = core:get_field("_GmBases")
                    if not bases then return end
                    local ok2, blen = pcall(bases.call, bases, "get_size")
                    if not ok2 or not blen then return end
                    local has_drop, dropped, is_raccoon = false, false, false
                    for j = 0, math.min(blen - 1, 10) do
                        pcall(function()
                            local base = bases:call("get_element", j)
                            if not base then return end
                            local btype = base:get_type_definition()
                            if not btype then return end
                            local bname = btype:get_full_name()
                            if bname == "app.GmItemDrop" then
                                has_drop = true
                                dropped = (true == base:get_field("_IsItemDrop"))
                            elseif bname == "app.GmMultipleItemDrop" then
                                has_drop = true
                            elseif bname == "app.GmFragileSymbol" then
                                is_raccoon = true
                            end
                        end)
                    end
                    local addr = core:get_address()
                    local suffix = ""
                    if pos.y > pp.y + 4 then suffix = " ↑"
                    elseif pos.y < pp.y - 4 then suffix = " ↓" end
                    local gm_guid = nil
                    local gm_addr = nil
                    local gm_go_name = nil
                    pcall(function()
                        if T.extract_go_guid then gm_guid = T.extract_go_guid(go) end
                        if T.extract_go_addr then gm_addr = T.extract_go_addr(go) end
                        gm_go_name = go:call("get_Name")
                        if gm_go_name then gm_go_name = tostring(gm_go_name) end
                    end)
                    if is_raccoon and C.show_raccoon then
                        R.item_indicators[addr] = {
                            name = "Mr. Raccoon",
                            pos = pos, category = "Raccoon",
                            dist = dist, suffix = suffix, update_time = now,
                            guid = gm_guid, go_addr = gm_addr, go_name = gm_go_name,
                        }
                    elseif has_drop and not dropped and C.show_box_items then
                        local obj_name = gm_go_name or ""
                        local prefix = type(obj_name) == "string" and obj_name:sub(1, 4) or ""
                        local label = GimmickLabels[prefix]
                        if label then
                            R.item_indicators[addr] = {
                                name = label,
                                pos = pos, category = "Box",
                                dist = dist, suffix = suffix, update_time = now,
                                guid = gm_guid, go_addr = gm_addr, go_name = gm_go_name,
                            }
                        end
                    end
                end)
            end
        end)
    end

    if C.show_item_spawner and _item_spawner_type then
        pcall(function()
            local scene = get_scene()
            if not scene then return end
            local rt = sdk.find_type_definition("app.ItemSpawner")
            if not rt then return end
            local comps = scene:call("findComponents(System.Type)", rt:get_runtime_type())
            if not comps then return end
            local ok_c, comp_count = pcall(comps.call, comps, "get_Count")
            if not ok_c or not comp_count or comp_count <= 0 then return end
            for i = 0, math.min(comp_count - 1, 500) do
                pcall(function()
                    local spawner = comps:call("get_Item", i)
                    if not spawner then return end
                    local go = spawner:call("get_GameObject")
                    if not go then return end
                    local xf = go:call("get_Transform")
                    if not xf then return end
                    local pos = xf:call("get_Position")
                    if not pos then return end
                    local dist = dist3(pos, pp)
                    if dist > C.item_distance then return end
                    local sp_guid = nil
                    local sp_addr = nil
                    local sp_name = nil
                    pcall(function()
                        if T.extract_go_guid then sp_guid = T.extract_go_guid(go) end
                        if T.extract_go_addr then sp_addr = T.extract_go_addr(go) end
                        sp_name = go:call("get_Name")
                        if sp_name then sp_name = tostring(sp_name) end
                    end)
                    local suffix = ""
                    if pos.y > pp.y + 4 then suffix = " ↑"
                    elseif pos.y < pp.y - 4 then suffix = " ↓" end
                    local addr = spawner:get_address()
                    R.item_indicators[addr] = {
                        name = sp_name or "ItemSpawner",
                        pos = pos,
                        category = "Spawner",
                        is_key = false,
                        dist = dist,
                        suffix = suffix,
                        update_time = now,
                        guid = sp_guid,
                        source = "spawner",
                        go_addr = sp_addr,
                        go_name = sp_name,
                    }
                end)
            end
        end)
    end

    local spawners = {}
    local cores = {}
    for addr, itm in pairs(R.item_indicators) do
        if itm.source == "spawner" then
            spawners[#spawners + 1] = { addr = addr, itm = itm }
        elseif itm.source == "core" then
            cores[#cores + 1] = { addr = addr, itm = itm }
        end
    end
    for _, sp in ipairs(spawners) do
        for _, co in ipairs(cores) do
            if sp.itm.pos and co.itm.pos then
                local dx = sp.itm.pos.x - co.itm.pos.x
                local dy = sp.itm.pos.y - co.itm.pos.y
                local dz = sp.itm.pos.z - co.itm.pos.z
                local d2 = dx*dx + dy*dy + dz*dz
                if d2 < 4.0 then
                    co.itm.guid = sp.itm.guid or co.itm.guid
                    co.itm.source = "spawner"
                    co.itm.category = co.itm.category
                    R.item_indicators[sp.addr] = nil
                    break
                end
            end
        end
    end

    for addr, itm in pairs(R.item_indicators) do
        if now - itm.update_time > C.item_scan_interval + 1.0 then
            R.item_indicators[addr] = nil
        end
    end
end

T.scan_indicator_items = scan_indicator_items
end

-- == Hooks ==
do
local C, R = T.C, T.R

local function install_hooks()
    if R.hooks_ok then return end

    if IS_RE9 then
        local hp_td = sdk.find_type_definition("app.HitPoint")
        if hp_td then
            for _, mname in ipairs({"addDamageHitPoint", "invalidateHitPoint", "decreaseMaxHitPoint", "addDamageReactionHP"}) do
                pcall(function()
                    local m = hp_td:get_method(mname)
                    if not m then return end
                    sdk.hook(m,
                        function(args)
                            if not C.god_mode or not R.hp_ref or not args[2] then return sdk.PreHookResult.CALL_ORIGINAL end
                            local i = sdk.to_int64(args[2])
                            local g = sdk.to_int64(R.hp_ref:get_address())
                            if i and g and i == g then return sdk.PreHookResult.SKIP_ORIGINAL end
                            return sdk.PreHookResult.CALL_ORIGINAL
                        end,
                        function(rv) return rv end)
                end)
            end
        end
    end

    if IS_RE7 then
        pcall(function()
            local td = sdk.find_type_definition("app.PlayerDamageController")
            local m = td and td:get_method("get_isEnableDamage")
            if not m then return end
            sdk.hook(m, nil, function(retval)
                if C.god_mode or RE7.god_active then return false end
                return retval
            end)
        end)

        pcall(function()
            local td = sdk.find_type_definition("app.PlayerMovement")
            local m = td and td:get_method("getMoveSpeed")
            if not m then return end
            sdk.hook(m, nil, function(retval)
                if not C.player_speed_on then return retval end
                local mult = C.player_speed or 1.0
                if mult == 1.0 then return retval end
                return sdk.float_to_ptr(sdk.to_float(retval) * mult)
            end)
        end)

        pcall(function()
            local td = sdk.find_type_definition("app.WeaponGun")
            local m = td and td:get_method("set_loadNum")
            if not m then return end
            sdk.hook(m, function()
                if C.inf_ammo then return sdk.PreHookResult.SKIP_ORIGINAL end
                return sdk.PreHookResult.CALL_ORIGINAL
            end, nil)
        end)

        pcall(function()
            local td = sdk.find_type_definition("app.EnemyActionController")
            local m = td and td:get_method("calcDamageRate")
            if not m then return end
            sdk.hook(m, nil, function(retval)
                if C.ohk then return sdk.float_to_ptr(sdk.to_float(retval) * 100000) end
                return retval
            end)
        end)

        pcall(function()
            local td = sdk.find_type_definition("app.EnemyActionController")
            local m = td and td:get_method("get_latestAnimationSpeedRateForRank")
            if not m then return end
            sdk.hook(m, nil, function(retval)
                if R.freeze_active then return sdk.float_to_ptr(0.0) end
                if C.enemy_speed_on and (C.enemy_speed or 1.0) ~= 1.0 then
                    return sdk.float_to_ptr(sdk.to_float(retval) * C.enemy_speed)
                end
                return retval
            end)
        end)

        for _, tn in ipairs({ "app.AI.AIVisionSensor", "app.AI.AIHearingSensor" }) do
            pcall(function()
                local td = sdk.find_type_definition(tn)
                local m = td and td:get_method("update")
                if not m then return end
                sdk.hook(m, function()
                    if C.stealth then return sdk.PreHookResult.SKIP_ORIGINAL end
                    return sdk.PreHookResult.CALL_ORIGINAL
                end, nil)
            end)
        end
        pcall(function()
            local td = sdk.find_type_definition("app.EnemyThinkBase")
            local m = td and td:get_method("updateTarget")
            if not m then return end
            sdk.hook(m, function()
                if C.stealth then return sdk.PreHookResult.SKIP_ORIGINAL end
                return sdk.PreHookResult.CALL_ORIGINAL
            end, nil)
        end)

        for _, getter in ipairs({ "get_recoilXAngle", "get_recoilYAngle" }) do
            pcall(function()
                local td = sdk.find_type_definition("app.WeaponGun")
                local m = td and td:get_method(getter)
                if not m then return end
                sdk.hook(m, nil, function(retval)
                    if C.no_recoil then return sdk.float_to_ptr(0.0) end
                    return retval
                end)
            end)
        end

        for _, shake in ipairs({ "updateCameraShakeValue", "playExternalShakeCamera" }) do
            pcall(function()
                local td = sdk.find_type_definition("app.PlayerCamera")
                local m = td and td:get_method(shake)
                if not m then return end
                sdk.hook(m, function()
                    if C.no_sway then return sdk.PreHookResult.SKIP_ORIGINAL end
                    return sdk.PreHookResult.CALL_ORIGINAL
                end, nil)
            end)
        end

        for _, tape in ipairs({ "isHardModeSubTape", "isHardModeAddTape" }) do
            pcall(function()
                local td = sdk.find_type_definition("app.SaveDataManager")
                local m = td and td:get_method(tape)
                if not m then return end
                sdk.hook(m, function(args)
                    if not C.unlimited_saves then return sdk.PreHookResult.CALL_ORIGINAL end
                    sdk.to_managed_object(args[2]):set_field("IsTapeSub", false)
                    return sdk.PreHookResult.SKIP_ORIGINAL
                end, nil)
            end)
        end
    end

    if IS_RE8 then
        pcall(function()
            local hc_td = sdk.find_type_definition("app.HitController")
            local hc_update = hc_td and hc_td:get_method("update")
            if not hc_update then return end
            sdk.hook(hc_update, function(args)
                if RE8.player.locked then return end
                local ok, this_obj = pcall(sdk.to_managed_object, args[2])
                if not ok or not this_obj then return end
                local ok2, go = pcall(this_obj.call, this_obj, "get_GameObject")
                if not ok2 or not go then return end
                local ok3, name = pcall(go.call, go, "get_Name")
                if not ok3 or not name or not name:match("^pl%d+$") then return end
                RE8.player.go = go
                local ok4, xf = pcall(go.call, go, "get_Transform")
                if ok4 then RE8.player.transform = xf end
                local ok5, cc = pcall(go.call, go, "getComponent(System.Type)", sdk.typeof("via.physics.CharacterController"))
                if ok5 then RE8.player.cc = cc end
                local ok6, configure = pcall(go.call, go, "getComponent(System.Type)", sdk.typeof("app.PlayerConfigure"))
                if ok6 and configure then
                    local ok7, status = pcall(configure.get_field, configure, "<status>k__BackingField")
                    if ok7 and status then
                        RE8.player.status = status
                        local ok8, dc = pcall(status.call, status, "get_damageController")
                        if ok8 then RE8.player.damage_controller = dc end
                    end
                end
                local ok9, hc = pcall(go.call, go, "getComponent(System.Type)", sdk.typeof("app.HitController"))
                if ok9 then RE8.player.hit_controller = hc end
                if RE8.player.transform and RE8.player.damage_controller and RE8.player.hit_controller then
                    RE8.player.locked = true
                end
            end, nil)
        end)

        pcall(function()
            local dc_td = sdk.find_type_definition("app.DamageController")
            local scan_damage = dc_td and dc_td:get_method("scanDamage")
            if not scan_damage then return end
            sdk.hook(scan_damage, function(args)
                if not RE8.god_active or not RE8.player.damage_controller then return sdk.PreHookResult.CALL_ORIGINAL end
                local ok, this_obj = pcall(sdk.to_managed_object, args[2])
                if not ok or not this_obj then return sdk.PreHookResult.CALL_ORIGINAL end
                local ok2, this_addr = pcall(this_obj.get_address, this_obj)
                local ok3, player_addr = pcall(RE8.player.damage_controller.get_address, RE8.player.damage_controller)
                if ok2 and ok3 and this_addr == player_addr then return sdk.PreHookResult.SKIP_ORIGINAL end
                return sdk.PreHookResult.CALL_ORIGINAL
            end, nil)
        end)

        pcall(function()
            local hitc_td = sdk.find_type_definition("app.HitController")
            local pool_damage = hitc_td and hitc_td:get_method("poolDamage")
            if not pool_damage then return end
            sdk.hook(pool_damage, function(args)
                if not RE8.god_active or not RE8.player.hit_controller then return sdk.PreHookResult.CALL_ORIGINAL end
                local ok, this_obj = pcall(sdk.to_managed_object, args[2])
                if not ok or not this_obj then return sdk.PreHookResult.CALL_ORIGINAL end
                local ok2, this_addr = pcall(this_obj.get_address, this_obj)
                local ok3, player_addr = pcall(RE8.player.hit_controller.get_address, RE8.player.hit_controller)
                if ok2 and ok3 and this_addr == player_addr then return sdk.PreHookResult.SKIP_ORIGINAL end
                return sdk.PreHookResult.CALL_ORIGINAL
            end, nil)
        end)

        pcall(function()
            local ec_td = sdk.find_type_definition("app.EnemyCore")
            local ec_update = ec_td and ec_td:get_method("update")
            if not ec_update then return end
            RE8.enemy_core_dc_field = ec_td:get_field("DamageController")
            RE8.enemy_core_status_field = ec_td:get_field("CharacterStatus")
            sdk.hook(ec_update, function(args)
                local core_addr = sdk.to_int64(args[2])
                if RE8.enemy_core_seen[core_addr] then return end
                local ok, this_obj = pcall(sdk.to_managed_object, args[2])
                if not ok or not this_obj then return end
                local ok2, owner = pcall(this_obj.call, this_obj, "get_owner")
                if not ok2 or not owner then return end
                local ok3, addr = pcall(owner.get_address, owner)
                if not ok3 then return end
                RE8.enemy_core_cache[addr] = this_obj
                RE8.enemy_core_stamp[addr] = RE8.enemy_core_generation
                RE8.enemy_core_seen[core_addr] = true
            end, nil)
        end)

        pcall(function()
            local td = sdk.find_type_definition("app.WeaponGunCore")
            local m = td and td:get_method("get_isLoadNumInfinity")
            if not m then return end
            sdk.hook(m, nil, function(retval)
                if C.inf_ammo then return sdk.to_ptr(1) end
                return retval
            end)
        end)

        pcall(function()
            local td = sdk.find_type_definition("app.Inventory")
            local m = td and td:get_method("reduceItem(app.ItemCore.InstanceWork, System.Int32, System.Boolean)")
            if not m then return end
            sdk.hook(m, function(args)
                if not C.inf_ammo then return end
                local ok, work = pcall(sdk.to_managed_object, args[3])
                if not ok or not work then return end
                local ok2, id = pcall(work.get_field, work, "ItemID")
                if ok2 and id and RE8.throwable_ids[id] then args[4] = sdk.to_ptr(0) end
            end, nil)
        end)
    end

    pcall(function()
        local td = sdk.find_type_definition("app.Inventory")
        if not td then return end
        local m1 = td:get_method("consumeStock(app.ItemID, System.Int32, app.ItemStockChangedEventType)")
        local m2 = td:get_method("consumeStock(app.Inventory.PanelKey, System.Int32, app.ItemStockChangedEventType)")
        local hook_fn = function(args)
            if C.inf_grenades then return sdk.PreHookResult.SKIP_ORIGINAL end
            if C.inf_injector then
                local should_skip = false
                pcall(function()
                    local item_id = sdk.to_managed_object(args[3])
                    if item_id then
                        local ok, name = pcall(function()
                            return item_id:call("get_Name()") or item_id:call("ToString()")
                        end)
                        if ok and name == "it99_50_001" then should_skip = true end
                    end
                end)
                if should_skip then return sdk.PreHookResult.SKIP_ORIGINAL end
            end
            return sdk.PreHookResult.CALL_ORIGINAL
        end
        if m1 then sdk.hook(m1, hook_fn, nil) end
        if m2 then sdk.hook(m2, hook_fn, nil) end
    end)

    pcall(function()
        local classes = {
            {"app.CameraRecoilController", {"addRecoil", "updateRecoil"}},
            {"app.CameraAimShakeController", {"onUpdate"}},
        }
        for _, entry in ipairs(classes) do
            local td = sdk.find_type_definition(entry[1])
            if td then
                for _, meth in ipairs(td:get_methods()) do
                    local mn = meth:get_name()
                    for _, target in ipairs(entry[2]) do
                        if mn and mn:lower():find(target:lower()) then
                            pcall(function()
                                sdk.hook(meth,
                                    function(args) if C.no_recoil then return sdk.PreHookResult.SKIP_ORIGINAL end; return sdk.PreHookResult.CALL_ORIGINAL end,
                                    function(rv) return rv end)
                            end)
                            break
                        end
                    end
                end
            end
        end
    end)

    pcall(function()
        local td = sdk.find_type_definition("app.InteractActionItemPickup")
        if not td then return end
        local m = td:get_method("isInteractable")
        if not m then return end
        sdk.hook(m, function(args) return sdk.PreHookResult.CALL_ORIGINAL end, function(rv)
            if C.highlight then return sdk.to_ptr(1) end
            return rv
        end)
    end)

    pcall(function()
        local ts_type = sdk.find_type_definition("app.TargetSensor")
        if ts_type then
            for _, name in ipairs({"checkSightSensor", "checkPeripherelSightSensor", "checkHearingSensor", "checkTouchSensor", "checkFlashLightSensor", "checkLightDetection"}) do
                local m = ts_type:get_method(name)
                if m then
                    sdk.hook(m, function(args)
                        if C.stealth then return sdk.PreHookResult.SKIP_ORIGINAL end
                        return sdk.PreHookResult.CALL_ORIGINAL
                    end, function(rv) return rv end)
                end
            end
        end
        local fsc_type = sdk.find_type_definition("app.FindStateController")
        if fsc_type then
            for _, name in ipairs({"onSightTarget", "onAroundSightTarget", "onFlashLightSensed", "OnHearSound", "OnTouchTarget", "requestFind", "find", "forceFindOnSpawn", "beVigilant"}) do
                local m = fsc_type:get_method(name)
                if m then
                    sdk.hook(m, function(args)
                        if C.stealth then return sdk.PreHookResult.SKIP_ORIGINAL end
                        return sdk.PreHookResult.CALL_ORIGINAL
                    end, function(rv) return rv end)
                end
            end
            local update_m = fsc_type:get_method("update")
            if update_m then
                sdk.hook(update_m, function(args)
                    if not C.stealth then return sdk.PreHookResult.CALL_ORIGINAL end
                    pcall(function()
                        local this = sdk.to_managed_object(args[2])
                        if this then
                            pcall(this.set_field, this, "<AttentionGauge>k__BackingField", 0.0)
                            pcall(this.set_field, this, "<State>k__BackingField", 0)
                            pcall(this.set_field, this, "<FindingTimer>k__BackingField", 0.0)
                            pcall(this.set_field, this, "<TargetNormalSightedFrame>k__BackingField", false)
                            pcall(this.set_field, this, "<TargetAroundSightedFrame>k__BackingField", false)
                            pcall(this.set_field, this, "<HeardSoundToBeFoundFrame>k__BackingField", false)
                            pcall(this.set_field, this, "<TouchTargetFrame>k__BackingField", false)
                            pcall(this.set_field, this, "<FlashLightSensedFrame>k__BackingField", false)
                        end
                    end)
                end, function(rv) return rv end)
            end
        end
        local ssd_type = sdk.find_type_definition("app.SensedSoundDetectionManager")
        if ssd_type then
            local m = ssd_type:get_method("requestSoundDetection")
            if m then
                sdk.hook(m, function(args)
                    if C.stealth then return sdk.PreHookResult.SKIP_ORIGINAL end
                    return sdk.PreHookResult.CALL_ORIGINAL
                end, function(rv) return rv end)
            end
        end
    end)

    pcall(function()
        local fov_t = sdk.find_type_definition("app.PlayerCameraFOVCalc")
        if not fov_t then return end
        local getfov_m = fov_t:get_method("getFOV")
        if not getfov_m then return end
        sdk.hook(getfov_m,
            function(args)
                if not C.fov_enabled then return sdk.PreHookResult.CALL_ORIGINAL end
                pcall(function()
                    local this = sdk.to_managed_object(args[2])
                    if this then
                        local ok, fov_id = pcall(this.call, this, "getCameraFOVID")
                        if ok and fov_id then
                            R.fov_mode = fov_id:call("get_Mode") or 0
                            R.fov_type = fov_id:call("get_Type") or 0
                        end
                    end
                end)
                return sdk.PreHookResult.CALL_ORIGINAL
            end,
            function(retval)
                if not C.fov_enabled then return retval end
                local is_fps = (R.fov_mode or 0) == 1
                local is_ads = (R.fov_type or 0) == 1
                local target = 0.0
                if is_fps and is_ads then target = C.fov_fps_ads
                elseif is_fps then target = C.fov_fps_def
                elseif is_ads then target = C.fov_tps_ads
                else target = C.fov_tps_def end
                if target > 0.0 then return sdk.float_to_ptr(target) end
                return retval
            end)
    end)

    pcall(function()
        local gcr_type = sdk.find_type_definition("app.GuiCraftRecipe")
        if gcr_type then
            local craft_hooks = {
                {"get_IsCraftable", 1}, {"get_IsAcquired", 1},
                {"get_CanCharacterCraft", 1}, {"get_FailType", 0},
            }
            for _, entry in ipairs(craft_hooks) do
                local m = gcr_type:get_method(entry[1])
                if m then
                    local force_val = entry[2]
                    sdk.hook(m, function(args) return sdk.PreHookResult.CALL_ORIGINAL end, function(rv)
                        if C.free_craft then return sdk.to_ptr(force_val) end
                        if entry[1] == "get_IsAcquired" and C.unlock_recipes then return sdk.to_ptr(1) end
                        return rv
                    end)
                end
            end
        end
        local mat_type = sdk.find_type_definition("app.GuiCraftRecipeMaterial")
        if mat_type then
            local m = mat_type:get_method("get_IsEnough")
            if m then
                sdk.hook(m, function(args) return sdk.PreHookResult.CALL_ORIGINAL end, function(rv)
                    if C.free_craft then return sdk.to_ptr(1) end
                    return rv
                end)
            end
        end
        local inv_unit = sdk.find_type_definition("app.GuiInventoryController.Unit")
        if inv_unit then
            local m = inv_unit:get_method("get_IsInventoryFull")
            if m then
                sdk.hook(m, function(args) return sdk.PreHookResult.CALL_ORIGINAL end, function(rv)
                    if C.free_craft then return sdk.to_ptr(0) end
                    return rv
                end)
            end
        end
    end)

    pcall(function()
        local util_t = sdk.find_type_definition("app.InteractUtil")
        if util_t then
            local m = util_t:get_method("isIconPositionInDistance")
            if m then sdk.hook(m, function(args) return sdk.PreHookResult.CALL_ORIGINAL end, function(rv) if C.highlight_items then return sdk.to_ptr(1) end; return rv end) end
        end
        local key_t = sdk.find_type_definition("app.InteractTriggerKeyInput")
        if key_t then
            local m = key_t:get_method("isDrawIconDisplay")
            if m then sdk.hook(m, function(args) return sdk.PreHookResult.CALL_ORIGINAL end, function(rv) if C.highlight_items then return sdk.to_ptr(1) end; return rv end) end
        end
        local screen_t = sdk.find_type_definition("app.InteractTriggerInScreen")
        if screen_t then
            local m = screen_t:get_method("isInnerScreen")
            if m then sdk.hook(m, function(args) return sdk.PreHookResult.CALL_ORIGINAL end, function(rv) if C.highlight_items then return sdk.to_ptr(1) end; return rv end) end
        end
    end)

    pcall(function()
        local im_t = sdk.find_type_definition("app.ItemManager")
        if im_t then
            local m = im_t:get_method("isSealCraftRecipe")
            if m then sdk.hook(m, function(args) return sdk.PreHookResult.CALL_ORIGINAL end, function(rv) if C.unlock_recipes then return sdk.to_ptr(0) end; return rv end) end
            local m2 = im_t:get_method("isOpenedCraftRecipeSection")
            if m2 then sdk.hook(m2, function(args) return sdk.PreHookResult.CALL_ORIGINAL end, function(rv) if C.unlock_recipes then return sdk.to_ptr(1) end; return rv end) end
        end
    end)

    pcall(function()
        local beh_t = sdk.find_type_definition("app.SaveServiceManagerBehaviorApp")
        if not beh_t then return end
        local add_m = beh_t:get_method("addManualSaveCount")
        if add_m then sdk.hook(add_m, function(args) if C.unlimited_saves then return sdk.PreHookResult.SKIP_ORIGINAL end; return sdk.PreHookResult.CALL_ORIGINAL end, function(rv) return rv end) end
        local sub_m = beh_t:get_method("subManualSaveCount")
        if sub_m then sdk.hook(sub_m, function(args) if C.unlimited_saves then return sdk.PreHookResult.SKIP_ORIGINAL end; return sdk.PreHookResult.CALL_ORIGINAL end, function(rv) return rv end) end
        local get_m = beh_t:get_method("get_ManualSaveCount")
        if get_m then sdk.hook(get_m, function(args) return sdk.PreHookResult.CALL_ORIGINAL end, function(rv) if C.unlimited_saves then return sdk.to_ptr(0) end; return rv end) end
    end)

    pcall(function()
        local map_type = sdk.find_type_definition("app.structure.MapIconStatus")
        if not map_type then return end
        local method = map_type:get_method("get_IsDiscovered")
        if not method then return end
        sdk.hook(method, function(args) return sdk.PreHookResult.CALL_ORIGINAL end, function(retval)
            if C.map_reveal then return sdk.to_ptr(1) end
            return retval
        end)
    end)

    pcall(function()
        local cs_type = sdk.find_type_definition("app.CameraSystem")
        if not cs_type then return end
        for _, mname in ipairs({"addCameraShakeRequest", "clearCameraShakeForce"}) do
            local m = cs_type:get_method(mname)
            if m then
                sdk.hook(m, function(args)
                    if C.no_sway or C.no_recoil then return sdk.PreHookResult.SKIP_ORIGINAL end
                    return sdk.PreHookResult.CALL_ORIGINAL
                end, function(rv) return rv end)
            end
        end
    end)

    R.hooks_ok = true
end

T.install_hooks = install_hooks
end

-- == Rendering ==
do
local C, R = T.C, T.R
local mgr, toast = T.mgr, T.toast
local get_scene = T.get_scene
local get_enemy_list = T.get_enemy_list
local dist3 = T.dist3
local hp_vals, player_name, player_hp_level = T.hp_vals, T.player_name, T.player_hp_level

local has_d2d  = (d2d ~= nil)
local has_draw = (draw ~= nil)

T.has_d2d = has_d2d
T.has_draw = has_draw

-- == Overlay font cache ==
local _font_cache = {}
local _font_name = ""

local OFont = {}
function OFont.get(size, bold)
    if not has_d2d then return nil end
    local cur_name = C.overlay_font or "Consolas"
    if cur_name ~= _font_name then
        _font_cache = {}
        _font_name = cur_name
    end
    local key = size .. (bold and "_b" or "_r")
    if not _font_cache[key] then
        pcall(function() _font_cache[key] = d2d.Font.new(cur_name, size, bold) end)
    end
    return _font_cache[key]
end
T.OFont = OFont

local function draw_rect(x, y, w, h, col)
    if has_d2d then d2d.fill_rect(x, y, w, h, col)
    elseif has_draw then draw.filled_rect(x, y, w, h, col) end
end

local _panel_d2d_font = nil

local function draw_text(x, y, col, msg)
    if has_d2d and _panel_d2d_font then d2d.text(_panel_d2d_font, msg, x, y, col)
    elseif has_draw then draw.text(msg, x, y, col) end
end

local _gui_w2s = nil
local _gui_insight = nil
pcall(function()
    local td = sdk.find_type_definition("app.GuiUtil")
    if td then
        _gui_w2s = td:get_method("transformWorldToScreen(via.vec3, System.Boolean)")
        _gui_insight = td:get_method("isCameraInSide(via.vec3)")
    end
end)

local function re7_world_to_screen(wp)
    local cam = sdk.get_primary_camera()
    if not cam then return nil end
    local view = cam:call("get_ViewMatrix")
    if not view then return nil end
    local fov = cam:call("get_FOV") or 80
    local aspect = cam:call("get_AspectRatio") or (16 / 9)
    local c0, c1, c2, c3 = view[0], view[1], view[2], view[3]
    if not c0 then return nil end
    local x, y, z = wp.x, wp.y, wp.z
    local vx = c0.x * x + c1.x * y + c2.x * z + c3.x
    local vy = c0.y * x + c1.y * y + c2.y * z + c3.y
    local vz = c0.z * x + c1.z * y + c2.z * z + c3.z
    if vz <= 0.05 then return nil end
    local tvh = math.tan(math.rad(fov) * 0.5)
    local tvw = tvh * aspect
    local ndx = (vx / vz) / tvw
    local ndy = (vy / vz) / tvh
    local sw, sh = 1920, 1080
    if d2d and d2d.surface_size then
        local a, b = d2d.surface_size()
        if a and a > 0 then sw, sh = a, b end
    end
    local sx = (ndx * 0.5 + 0.5) * sw
    local sy = (1 - (ndy * 0.5 + 0.5)) * sh
    if sx ~= sx or sy ~= sy then return nil end
    return { x = sx, y = sy }
end

local function world_to_screen(world_pos)
    if not world_pos then return nil end
    if IS_RE7 then return re7_world_to_screen(world_pos) end
    local sp
    if _gui_w2s then
        local ok, r = pcall(_gui_w2s.call, _gui_w2s, nil, world_pos, false)
        if ok then sp = r end
    end
    if not sp and draw and draw.world_to_screen then
        local ok, r = pcall(draw.world_to_screen, world_pos)
        if ok then sp = r end
    end
    if not sp then return nil end
    local sx, sy = tonumber(sp.x), tonumber(sp.y)
    if not sx or not sy then return nil end
    if sx ~= sx or sy ~= sy then return nil end
    if sx == math.huge or sx == -math.huge then return nil end
    if sy == math.huge or sy == -math.huge then return nil end
    return {x = sx, y = sy}
end

local function is_in_sight(world_pos)
    if not _gui_insight or not world_pos then return true end
    local ok, v = pcall(_gui_insight.call, _gui_insight, nil, world_pos)
    if not ok then return true end
    return v == true
end

local function hp_gradient_color(ratio)
    local r_val, g_val
    if ratio > 0.5 then
        r_val = math.floor((1.0 - ratio) * 2 * 255)
        g_val = 255
    else
        r_val = 255
        g_val = math.floor(ratio * 2 * 255)
    end
    return 0xFF000000 + (g_val * 0x100) + r_val
end

-- == Enemy Panel (D2D) ==

local function draw_enemy_panel()
    if not C.enemy_panel or not R.in_game then return end
    if not has_d2d and not has_draw then return end
    if has_d2d then _panel_d2d_font = OFont.get(C.panel_font, true) end

    local COL_TEXT = 0xFFFFFFFF
    local COL_BG   = 0xCC000000
    local COL_ACCENT = 0xFF00FF00
    local COL_BAR_FILL = 0xFF00FF00
    local COL_BAR_EMPTY = 0xFFB8B8B8
    local INSET = 14

    local x0, y0 = C.panel_x, C.panel_y
    if C.show_dev_overlay and R.dev_overlay_bottom and y0 < R.dev_overlay_bottom then
        y0 = R.dev_overlay_bottom
    end
    local w = C.panel_w or 480
    local line_h = C.panel_font + 6
    local bar_w = C.panel_bar_w or 150
    local bar_h = C.panel_bar_h or 8
    local bar_gap = 4

    local nearby = {}
    for _, e in ipairs(R.enemies) do
        local hp_known = (e.mhp or 0) > 0
        if C.hide_dead and hp_known and (e.dead or e.hp <= 0) then
        elseif C.filter_full_hp and hp_known and e.hp >= e.mhp then
        elseif (e.dist or 0) <= C.esp_range then
            nearby[#nearby + 1] = e
        end
    end
    local rows = math.min(#nearby, C.panel_rows)

    local entry_h = line_h + (C.show_bars and (bar_h + bar_gap) or 0)
    local rank_lines = 0
    if (IS_RE9 or IS_RE7) and C.show_rank and R.rank_data then rank_lines = rank_lines + 1 end
    local sep_h = 6
    local panel_h = INSET + line_h + (C.show_bars and (bar_h + bar_gap) or 0)
                  + sep_h + line_h
                  + (rank_lines * line_h)
                  + (rows > 0 and sep_h or 0)
                  + (rows * entry_h) + INSET

    draw_rect(x0, y0, w, panel_h, COL_BG)
    draw_rect(x0, y0, 4, panel_h, COL_ACCENT)
    local x, y = x0 + INSET, y0 + INSET

    local p_cur, p_max = hp_vals()
    local pname = player_name()
    local plv, pmlv = player_hp_level()
    local hp_str = p_cur and p_max and string.format("%d/%d", math.max(0, math.ceil(p_cur)), math.max(1, math.ceil(p_max))) or "---"
    local lv_str = ""
    if plv or pmlv then lv_str = string.format(" Upgrade: %s/%s", tostring(plv or "?"), tostring(pmlv or "?")) end
    draw_text(x, y, COL_TEXT, string.format("%s - HP %s%s", pname, hp_str, lv_str))
    y = y + line_h

    if C.show_bars and p_cur and p_max and p_max > 0 then
        local r = math.max(0, math.min(1, p_cur / p_max))
        local bx = x + 16
        draw_rect(bx, y, bar_w, bar_h, COL_BAR_EMPTY)
        draw_rect(bx, y, math.floor(bar_w * r), bar_h, COL_BAR_FILL)
        y = y + bar_h + bar_gap
    end

    y = y + 2; draw_rect(x, y, w - INSET * 2, 1, 0x60FFFFFF); y = y + 4

    if (IS_RE9 or IS_RE7) and C.show_rank and R.rank_data then
        local rd = R.rank_data
        local fmt_n = function(v) return v and tostring(v) or "N/A" end
        draw_text(x, y, COL_TEXT, string.format("Rank: %s   DA: %s", fmt_n(rd.rank), fmt_n(rd.points)))
        y = y + line_h
    end

    if rows > 0 then
        y = y + 2; draw_rect(x, y, w - INSET * 2, 1, 0x60FFFFFF); y = y + 4
    end

    for i = 1, rows do
        local e = nearby[i]
        local hp_cur = math.max(0, math.ceil(e.hp or 0))
        local hp_max = math.max(1, math.ceil(e.mhp or 1))
        local ratio  = hp_max > 0 and math.max(0, math.min(1, hp_cur / hp_max)) or 0

        if i % 2 == 0 then
            draw_rect(x0, y - 2, w, entry_h + 2, 0x12FFFFFF)
        end

        local name_col = 0xFFDDDDDD
        if C.dist_color then
            if e.dist < 5 then name_col = 0xFF7777FF
            elseif e.dist < 15 then name_col = 0xFF66CCFF end
        end

        local display_name = e.name
        if #display_name > 12 then display_name = display_name:sub(1, 11) .. "\xE2\x80\xA6" end

        local pct_str = ""
        if C.show_pct and hp_max > 0 then pct_str = string.format("  %d%%", math.floor(ratio * 100)) end
        local dist_str = string.format("%.0fm", e.dist)

        draw_text(x, y, name_col, display_name)
        local hp_str = string.format("%d / %d%s   %s", hp_cur, hp_max, pct_str, dist_str)
        local hp_col = 0xFFBBBBBB
        if ratio < 0.25 then hp_col = 0xFFFF6666
        elseif ratio < 0.5 then hp_col = 0xFFFFAA44 end
        draw_text(x + 120, y, hp_col, hp_str)
        y = y + line_h

        if C.show_bars and hp_max > 0 then
            local bx = x + 4
            draw_rect(bx, y, bar_w, bar_h, 0xFF222233)
            local fill_col = hp_gradient_color(ratio)
            draw_rect(bx, y, math.floor(bar_w * ratio), bar_h, fill_col)
            draw_rect(bx, y, bar_w, 1, 0x30FFFFFF)
            draw_rect(bx, y + bar_h - 1, bar_w, 1, 0x30FFFFFF)
            y = y + bar_h + bar_gap
        end
    end
end

-- == World-space text pill (shared by spawn/item/level-flow 3D overlays) ==

local BG_ESP = 0x99111118
local function draw_text_pill(font, text, x, y, text_col, font_size, bg_col)
    if not font or not text then return end
    if C.esp_bg_plates ~= false then
        local tw = #text * (font_size or 14) * 0.55
        local th = (font_size or 14)
        local px, py = 5, 2
        local rx, ry = x - px, y - py
        local rw, rh = tw + px * 2, th + py * 2
        pcall(d2d.fill_rect, rx, ry, rw, rh, bg_col or BG_ESP)
        pcall(d2d.text, font, text, x, y, text_col)
    else
        pcall(d2d.text, font, text, x + 1, y + 1, 0xCC000000)
        pcall(d2d.text, font, text, x, y, text_col)
    end
end

-- == Toast Rendering ==


local function render_toasts()
    local toast_list = T.toast_list
    if #toast_list == 0 then return end
    if not has_d2d then return end
    local toast_font = OFont.get(18, true)
    if not toast_font then return end
    local sw, sh = d2d.surface_size()
    sw = sw or 1920; sh = sh or 1080
    local now = os.clock()
    local to_draw = {}
    local pad = 10
    local line_h = 26
    local panel_w = 320
    local write = 1
    for read = 1, #toast_list do
        local t = toast_list[read]
        local elapsed = now - t.time
        if elapsed <= t.duration then
            toast_list[write] = t
            write = write + 1
            local alpha = 255
            if elapsed < 0.15 then alpha = math.floor(255 * elapsed / 0.15)
            elseif elapsed > t.duration - 0.5 then alpha = math.floor(255 * (t.duration - elapsed) / 0.5) end
            alpha = math.max(0, math.min(255, alpha))
            if alpha >= 3 then to_draw[#to_draw + 1] = { t = t, alpha = alpha } end
        end
    end
    for i = #toast_list, write, -1 do toast_list[i] = nil end
    local y = sh - 40
    for i = #to_draw, 1, -1 do
        local entry = to_draw[i]
        local t = entry.t
        local alpha = entry.alpha
        local bx = sw - panel_w - 24
        local by = y - line_h - pad
        local bg_alpha = math.floor(alpha * 0.75)
        pcall(d2d.fill_rect, bx, by, panel_w, line_h + pad, (bg_alpha << 24) | 0x1A1A2E)
        local accent_rgb = (t.color or 0xFF44FF88) & 0x00FFFFFF
        pcall(d2d.fill_rect, bx, by, 3, line_h + pad, (alpha << 24) | accent_rgb)
        pcall(d2d.text, toast_font, t.text, bx + 12, by + pad / 2 + 1, (alpha << 24) | 0xEEEEEE)
        y = by - 6
    end
end

-- == Active-Feature HUD Strip ==



local function render_hud_strip()
    if not C.show_hud or not R.in_game then return end
    if not has_d2d then return end
    local tags = {}
    if C.god_mode then tags[#tags + 1] = "GOD" end
    if C.hp_lock then tags[#tags + 1] = "HP-LOCK" end
    if C.ohk then tags[#tags + 1] = "OHK" end
    if C.no_recoil then tags[#tags + 1] = "NO-REC" end
    if C.inf_grenades then tags[#tags + 1] = "\xE2\x88\x9EGREN" end
    if C.inf_ammo then tags[#tags + 1] = "\xE2\x88\x9EAMMO" end
    if C.inf_melee then tags[#tags + 1] = "\xE2\x88\x9EMEL" end
    if C.inf_injector then tags[#tags + 1] = "\xE2\x88\x9EINJ" end
    if C.player_speed_on then tags[#tags + 1] = string.format("%.1fx", C.run_speed) end
    if C.game_speed_on then tags[#tags + 1] = string.format("G:%.1fx", C.game_speed) end
    if C.skip_cutscenes then tags[#tags + 1] = "SKIP" end
    if C.motion_freeze then tags[#tags + 1] = R.freeze_paused and "FREEZE (paused)" or "FREEZE" end
    if C.stealth then tags[#tags + 1] = "GHOST" end
    if C.free_craft then tags[#tags + 1] = "CRAFT" end
    if C.map_reveal then tags[#tags + 1] = "MAP" end
    if C.highlight_items then tags[#tags + 1] = "ITEMS" end
    if C.unlock_recipes then tags[#tags + 1] = "RECIPE" end
    if C.unlimited_saves then tags[#tags + 1] = "∞SAVE" end
    if C.remote_storage then tags[#tags + 1] = "BOX" end
    if C.enemy_speed_on then tags[#tags + 1] = string.format("ESPD:%.1fx", C.enemy_speed) end
    if #tags == 0 then return end
    local hud_font = OFont.get(14, true)
    if not hud_font then return end
    local sw = d2d.surface_size() or 1920
    local text = table.concat(tags, "  \xC2\xB7  ")
    local pad_x = 10
    local h = 24
    local w = #text * 7.5 + pad_x * 2 + 20
    local x = sw - w - 16
    local y = 16
    pcall(d2d.fill_rect, x, y, w, h, 0xBB1A1A2E)
    pcall(d2d.fill_rect, x, y + h, w, 1, 0x44444466)
    pcall(d2d.text, hud_font, text, x + pad_x, y + 4, 0xDD88CCFF)
end

-- == Dev Overlay - Debug player info at top-left ==



local function dev_scan_rotation()
    local xf = T.pxf()
    if not xf then return end
    local ok, euler = pcall(xf.call, xf, "get_EulerAngle")
    if not ok or not euler then ok, euler = pcall(xf.call, xf, "get_LocalEulerAngle") end
    if ok and euler then
        R.dev_rotation = { x = math.deg(euler.x), y = math.deg(euler.y), z = math.deg(euler.z) }
    end
end

local function dev_scan_location()
    if T.feature("area_name") and T.scan_area_name then pcall(T.scan_area_name) end
end

local function dev_read_mesh_plugin()
    if not (json and json.load_file) then return nil end
    local ok, data = pcall(json.load_file, "biorand_mesh_limit.json")
    if not ok or type(data) ~= "table" or type(data.capacity) ~= "number" or data.capacity < 8192 then return nil end
    if type(data.written_unix) == "number" and math.abs(os.time() - data.written_unix) > 15 then return nil end
    return data
end

local MESH_PLUGIN_SCAN_TICKS = 60
local MESH_SCENE_WALK_TICKS = 180

local function dev_scan_meshes()
    if not IS_RE8 then return end
    local plugin = dev_read_mesh_plugin()
    if plugin then
        R._mesh_limit = math.floor(plugin.capacity)
        R._mesh_limit_checked_at = os.time()
        if type(plugin.used) == "number" then
            R.dev_mesh_count = math.floor(plugin.used)
            R.dev_mesh_scan_ticks = MESH_PLUGIN_SCAN_TICKS
            return
        end
    end
    R.dev_mesh_scan_ticks = MESH_SCENE_WALK_TICKS
    local scene = get_scene()
    local meshes = scene and scene:call("findComponents(System.Type)", sdk.typeof("via.render.Mesh"))
    R.dev_mesh_count = meshes and meshes:call("get_Count")
end

local function dev_scan_info()
    pcall(dev_scan_rotation)
    pcall(dev_scan_location)
    pcall(dev_scan_meshes)
end

local function dev_scan_due(tick)
    if tick % 15 == 5 then pcall(dev_scan_rotation) end
    if tick % 120 == 5 then pcall(dev_scan_location) end
    if tick % (R.dev_mesh_scan_ticks or MESH_PLUGIN_SCAN_TICKS) == 5 then pcall(dev_scan_meshes) end
end

local function render_dev_overlay()
    if not C.show_dev_overlay or not R.in_game then return end
    if not has_d2d and not has_draw then return end

    if not R._dev_first_scan then
        R._dev_first_scan = true
        dev_scan_info()
    else
        dev_scan_due(R.tick or 0)
    end

    local pos = T.ppos()
    local area = R.area_name or ""

    local COL_WHITE = 0xFFFFFFFF
    local rows = {}

    local p_cur, p_max = hp_vals()
    local hp_text = (p_cur and p_max) and string.format("%.0f / %.0f", p_cur, p_max) or "-"
    local hp_ratio = (p_cur and p_max and p_max > 0) and math.max(0, math.min(1, p_cur / p_max)) or nil
    local hp_color = hp_ratio and hp_gradient_color(hp_ratio) or COL_WHITE

    rows[#rows + 1] = { label = "Player", value = player_name() or "-", color = COL_WHITE }
    rows[#rows + 1] = { label = "HP", value = hp_text, color = hp_color }
    rows[#rows + 1] = { label = "Area", value = area ~= "" and area or "-", color = COL_WHITE }
    local chapter_text = "-"
    if R.chapter_info then
        chapter_text = R.chapter_info.chapter_name or R.chapter_info.scene or "-"
    end
    rows[#rows + 1] = { label = "Chapter", value = chapter_text, color = COL_WHITE }
    rows[#rows + 1] = { label = "Pos", value = pos and string.format("%.2f,  %.2f,  %.2f", pos.x, pos.y, pos.z) or "-", color = COL_WHITE }
    if IS_RE8 or IS_RE7 then
        local rot = R.dev_rotation
        rows[#rows + 1] = { label = "Rot", value = rot and string.format("P %.1f  Y %.1f  R %.1f", rot.x, rot.y, rot.z) or "-", color = COL_WHITE }
    end
    if R.dev_mesh_count then
        local now_sec = os.time()
        if not R._mesh_limit_checked_at or (now_sec - R._mesh_limit_checked_at) >= 10 then
            R._mesh_limit_checked_at = now_sec
            local detected = 8192
            if json and json.load_file then
                local ok, data = pcall(json.load_file, "biorand_mesh_limit.json")
                if ok and type(data) == "table" and type(data.capacity) == "number" and data.capacity >= 8192
                        and (type(data.written_unix) ~= "number" or math.abs(now_sec - data.written_unix) <= 15) then
                    detected = math.floor(data.capacity)
                end
            end
            R._mesh_limit = detected
        end
        local mesh_limit = R._mesh_limit or 8192
        local mesh_free = mesh_limit - R.dev_mesh_count
        local t = math.max(0, math.min(1, mesh_free / 2048))
        local r_val = t > 0.5 and math.floor((1.0 - t) * 2 * 255) or 255
        local g_val = t > 0.5 and 255 or math.floor(t * 2 * 255)
        rows[#rows + 1] = {
            label = "Meshes",
            value = string.format("%d / %d  (%d free)", R.dev_mesh_count, mesh_limit, mesh_free),
            color = has_d2d and (0xFF000000 | (r_val << 16) | (g_val << 8)) or (0xFF000000 | (g_val << 8) | r_val),
        }
    end

    if has_d2d then
        local header_font = OFont.get(18, true)
        local value_font = OFont.get(18, false)
        if not header_font or not value_font then return end

        local x, y = 30, 30
        local width = 600
        local height = 172 + (#rows - 5) * 26

        pcall(d2d.fill_rect, x, y, width, height, 0xCC000000)
        pcall(d2d.fill_rect, x, y, 4, height, 0xFF00FF00)
        R.dev_overlay_bottom = y + height + 8

        pcall(d2d.text, header_font, "DEV", x + 14, y + 10, 0xFF00FF00)
        for index, row in ipairs(rows) do
            local row_y = y + 10 + (index * 26)
            pcall(d2d.text, header_font, row.label, x + 14, row_y, 0xFF00FF00)
            pcall(d2d.text, value_font, row.value, x + 150, row_y, row.color)
        end
    elseif has_draw then
        local x, y = 30, 30
        draw.text("DEV", x, y, 0xFF00FF00)
        y = y + 24
        for _, row in ipairs(rows) do
            draw.text(row.label .. ":  " .. row.value, x, y, row.color)
            y = y + 24
        end
    end
end

-- == Spawn Point Visualization ==

local spawn_cache = {}
local spawn_last_scan = 0
local spawn_font = nil


local function scan_spawn_points()
    local results = {}

    pcall(function()
        local scene = get_scene()
        if not scene then return end

        local xf_td = sdk.find_type_definition("via.Transform")
        if not xf_td then return end

        local obj_mgr = mgr("app.ObjectManager")
        if not obj_mgr then
            local spawn_types = {}
            pcall(function()
                local type_names = {
                    "app.Cp_E010SpawnParam", "app.Cp_E110SpawnParam",
                    "app.Cp_E210SpawnParam", "app.Cp_E310SpawnParam",
                    "app.Cp_E410SpawnParam", "app.Cp_E510SpawnParam",
                    "app.Cp_B000SpawnParam", "app.Cp_B001SpawnParam",
                    "app.Cp_B002SpawnParam", "app.Cp_B003SpawnParam",
                    "app.Cp_B004SpawnParam", "app.Cp_B007SpawnParam",
                    "app.Cp_B050SpawnParam", "app.Cp_B051SpawnParam",
                    "app.Cp_B052SpawnParam", "app.Cp_B053SpawnParam",
                    "app.Cp_B060SpawnParam", "app.Cp_B070SpawnParam",
                }
                for _, tn in ipairs(type_names) do
                    local td = sdk.find_type_definition(tn)
                    if td then spawn_types[#spawn_types + 1] = td end
                end
            end)

            for _, sp_td in ipairs(spawn_types) do
                pcall(function()
                    local comps = scene:call("findComponents(System.Type)", sp_td:get_runtime_type())
                    if comps then
                        local count = comps:call("get_Count")
                        for i = 0, (count or 0) - 1 do
                            pcall(function()
                                local comp = comps:call("get_Item", i)
                                if not comp then return end
                                local go = comp:call("get_GameObject")
                                if not go then return end
                                local xf = go:call("get_Transform")
                                if not xf then return end
                                local pos = xf:get_Position()
                                if not pos then return end
                                local name = go:call("get_Name") or "Spawn"
                                local spawn_id = nil
                                if T.extract_field_guid then
                                    pcall(function() spawn_id = T.extract_field_guid(comp, "_SpawnID") end)
                                end
                                local go_guid = nil
                                local go_addr = nil
                                if T.extract_go_guid then
                                    pcall(function() go_guid = T.extract_go_guid(go) end)
                                end
                                if T.extract_go_addr then
                                    pcall(function() go_addr = T.extract_go_addr(go) end)
                                end
                                results[#results + 1] = {
                                    name = tostring(name),
                                    x = pos.x, y = pos.y, z = pos.z,
                                    type = sp_td:get_name(),
                                    spawn_id = spawn_id and tostring(spawn_id) or nil,
                                    guid = go_guid,
                                    go_addr = go_addr,
                                }
                            end)
                        end
                    end
                end)
            end
            return
        end
    end)

    if #results == 0 then
        pcall(function()
            local scene = get_scene()
            if not scene then return end

            local tf_td = sdk.find_type_definition("via.Transform")
            local get_next = tf_td and tf_td:get_method("get_Next")
            local get_child = tf_td and tf_td:get_method("get_Child")
            if not get_next then return end

            local scene_td = sdk.find_type_definition("via.Scene")
            if not scene_td then return end
            local root_m = scene_td:get_method("get_FirstTransform")
            if not root_m then return end

            local root_xf = root_m:call(root_m, scene)
            if not root_xf then return end

            local count = 0
            local xf = root_xf
            while xf and count < 5000 do
                count = count + 1
                pcall(function()
                    local go = xf:call("get_GameObject")
                    if not go then return end
                    local go_name = go:call("get_Name") or ""
                    if go_name:find("SpawnParam") then
                        local pos = xf:get_Position()
                        if pos then
                            local go_guid = nil
                            local go_addr = nil
                            if T.extract_go_guid then
                                pcall(function() go_guid = T.extract_go_guid(go) end)
                            end
                            if T.extract_go_addr then
                                pcall(function() go_addr = T.extract_go_addr(go) end)
                            end
                            results[#results + 1] = {
                                name = tostring(go_name),
                                x = pos.x, y = pos.y, z = pos.z,
                                type = "SpawnParam",
                                guid = go_guid,
                                go_addr = go_addr,
                            }
                        end
                    end
                end)
                local next_ok, next_xf = pcall(get_next.call, get_next, xf)
                if next_ok and next_xf then
                    xf = next_xf
                else
                    break
                end
            end
        end)
    end

    spawn_cache = results
end

-- == Style 1: Cylinder (original) ==

local function render_spawn_cylinder(sp, dist, pp, short)
    local COL_FILL    = 0x5500AAFF
    local COL_BORDER  = 0xCC00CCFF
    local COL_TOP     = 0x4400DDFF
    local COL_LINE    = 0xAA00CCFF
    local COL_TEXT    = 0xFFFFCC44
    local COL_DIST    = 0xFFBBBBBB
    local COL_DOT     = 0xFFFFFFFF

    local wp_bot = Vector3f.new(sp.x, sp.y, sp.z)
    local wp_top = Vector3f.new(sp.x, sp.y + 1.8, sp.z)
    local wp_label = Vector3f.new(sp.x, sp.y + 1.9, sp.z)

    if not is_in_sight(wp_bot) and not is_in_sight(wp_top) then return end

    local sb = world_to_screen(wp_bot)
    local st = world_to_screen(wp_top)
    local sl = world_to_screen(wp_label)
    if not sb or not st then return end

    local cx_bot, cy_bot = sb.x, sb.y
    local cx_top, cy_top = st.x, st.y

    local cyl_h = cy_bot - cy_top
    if cyl_h < 4 then cyl_h = 4 end

    local radius = math.max(8, math.min(40, math.floor(600 / (dist + 5))))

    local oval_h = math.max(3, math.floor(radius * 0.35))
    pcall(d2d.fill_rect, cx_bot - radius, cy_bot - oval_h/2, radius * 2, oval_h, COL_FILL)
    pcall(d2d.fill_rect, cx_bot - radius, cy_bot - 1, radius * 2, 2, COL_BORDER)

    pcall(d2d.fill_rect, cx_top - radius, cy_top, radius * 2, cyl_h, COL_FILL)

    pcall(d2d.fill_rect, cx_bot - radius, cy_top, 2, cyl_h, COL_LINE)
    pcall(d2d.fill_rect, cx_bot + radius - 2, cy_top, 2, cyl_h, COL_LINE)
    pcall(d2d.fill_rect, cx_bot - 1, cy_top, 2, cyl_h, 0x4400CCFF)

    pcall(d2d.fill_rect, cx_top - radius, cy_top - oval_h/2, radius * 2, oval_h, COL_TOP)
    pcall(d2d.fill_rect, cx_top - radius, cy_top - 1, radius * 2, 2, COL_BORDER)

    pcall(d2d.fill_rect, cx_bot - 3, cy_bot - 3, 6, 6, COL_DOT)

    local lx = sl and sl.x or cx_top
    local ly = sl and sl.y or (cy_top - 4)
    local label = pp and string.format("%s  %.0fm", short, dist) or short
    draw_text_pill(spawn_font, label, lx - 20, ly - 14, COL_TEXT, 14)
    if C.show_guid_titles and sp.guid and spawn_font then
        draw_text_pill(spawn_font, sp.guid, lx - 20, ly, 0xFFAABBCC, 14, 0x66111118)
    end
end

-- == Style 2: Diamond ==

local function render_spawn_diamond(sp, dist, pp, short)
    local COL_FILL   = 0x7700BBFF
    local COL_BORDER = 0xDD00DDFF
    local COL_LINE   = 0x6600AAFF
    local COL_TEXT   = 0xFFFFCC44
    local COL_DIST   = 0xFFBBBBBB
    local COL_DOT    = 0xFFFFFFFF

    local wp_ground = Vector3f.new(sp.x, sp.y, sp.z)
    local wp_mid    = Vector3f.new(sp.x, sp.y + 1.4, sp.z)
    local wp_label  = Vector3f.new(sp.x, sp.y + 1.5, sp.z)

    if not is_in_sight(wp_ground) and not is_in_sight(wp_mid) then return end

    local sg = world_to_screen(wp_ground)
    local sm = world_to_screen(wp_mid)
    local sl = world_to_screen(wp_label)
    if not sm then return end

    local cx, cy = sm.x, sm.y
    local size = math.max(6, math.min(24, math.floor(360 / (dist + 5))))

    for i = 0, size do
        local w = math.floor(size - i)
        if w > 0 then
            pcall(d2d.fill_rect, cx - w, cy - i, w * 2, 1, COL_FILL)
        end
    end
    for i = 0, size do
        local w = math.floor(size - i)
        if w > 0 then
            pcall(d2d.fill_rect, cx - w, cy + i, w * 2, 1, COL_FILL)
        end
    end

    pcall(d2d.fill_rect, cx - 1, cy - size - 1, 2, 2, COL_BORDER)
    pcall(d2d.fill_rect, cx - 1, cy + size, 2, 2, COL_BORDER)
    pcall(d2d.fill_rect, cx - size - 1, cy - 1, 2, 2, COL_BORDER)
    pcall(d2d.fill_rect, cx + size, cy - 1, 2, 2, COL_BORDER)

    if sg then
        local line_h = sg.y - (cy + size)
        if line_h > 2 then
            pcall(d2d.fill_rect, cx - 1, cy + size, 2, line_h, COL_LINE)
        end
        pcall(d2d.fill_rect, sg.x - 3, sg.y - 3, 6, 6, COL_DOT)
    end

    local lx, ly = sl and sl.x or cx, sl and sl.y or (cy - size - 4)
    local label = pp and string.format("%s  %.0fm", short, dist) or short
    draw_text_pill(spawn_font, label, lx - 20, ly - 14, COL_TEXT, 14)
    if C.show_guid_titles and sp.guid and spawn_font then
        draw_text_pill(spawn_font, sp.guid, lx - 20, ly, 0xFFAABBCC, 14, 0x66111118)
    end
end

-- == Style 3: Beacon ==

local function render_spawn_beacon(sp, dist, pp, short)
    local COL_LINE_MAIN = 0xAA00CCFF
    local COL_LINE_DIM  = 0x4400AAFF
    local COL_TEXT      = 0xFFFFCC44
    local COL_DIST      = 0xFFBBBBBB
    local COL_DOT       = 0xFFFFFFFF

    local wp_ground = Vector3f.new(sp.x, sp.y, sp.z)
    local wp_top    = Vector3f.new(sp.x, sp.y + 4.0, sp.z)
    local wp_label  = Vector3f.new(sp.x, sp.y + 4.1, sp.z)

    if not is_in_sight(wp_ground) and not is_in_sight(wp_top) then return end

    local sg = world_to_screen(wp_ground)
    local st = world_to_screen(wp_top)
    local sl = world_to_screen(wp_label)
    if not sg then return end

    if st then
        local line_h = sg.y - st.y
        if line_h > 2 then
            local mid = math.floor(line_h * 0.4)
            pcall(d2d.fill_rect, sg.x - 1, st.y, 2, line_h - mid, COL_LINE_DIM)
            pcall(d2d.fill_rect, sg.x - 1, st.y + line_h - mid, 2, mid, COL_LINE_MAIN)
        end
    end

    local pulse = (os.clock() * 2.0) % 1.0
    local ring_max = math.max(10, math.min(50, math.floor(800 / (dist + 5))))
    local ring_r = math.floor(ring_max * pulse)
    local ring_alpha = math.floor(200 * (1.0 - pulse))
    local ring_col = (ring_alpha << 24) | 0x00CCFF

    if ring_r > 2 then
        local rx, ry = sg.x, sg.y
        pcall(d2d.fill_rect, rx - ring_r, ry - 1, ring_r * 2, 2, ring_col)
        pcall(d2d.fill_rect, rx - 1, ry - math.floor(ring_r * 0.35), 2, math.floor(ring_r * 0.7), ring_col)
        local arc_w = math.floor(ring_r * 0.7)
        pcall(d2d.fill_rect, rx - arc_w, ry - math.floor(ring_r * 0.35), arc_w * 2, 1, ring_col)
        pcall(d2d.fill_rect, rx - arc_w, ry + math.floor(ring_r * 0.35), arc_w * 2, 1, ring_col)
    end

    pcall(d2d.fill_rect, sg.x - 3, sg.y - 3, 6, 6, COL_DOT)

    local static_r = math.max(6, math.floor(ring_max * 0.3))
    pcall(d2d.fill_rect, sg.x - static_r, sg.y - 1, static_r * 2, 2, 0x8800CCFF)
    local static_arc = math.floor(static_r * 0.5)
    pcall(d2d.fill_rect, sg.x - static_arc, sg.y - math.floor(static_r * 0.2), static_arc * 2, 1, 0x6600CCFF)
    pcall(d2d.fill_rect, sg.x - static_arc, sg.y + math.floor(static_r * 0.2), static_arc * 2, 1, 0x6600CCFF)

    local lx, ly = sl and sl.x or sg.x, sl and sl.y or (sg.y - 40)
    local label = pp and string.format("%s  %.0fm", short, dist) or short
    draw_text_pill(spawn_font, label, lx - 20, ly - 14, COL_TEXT, 14)
    if C.show_guid_titles and sp.guid and spawn_font then
        draw_text_pill(spawn_font, sp.guid, lx - 20, ly, 0xFFAABBCC, 14, 0x66111118)
    end
end

-- == Style 4: Minimal (text-only) ==

local function render_spawn_minimal(sp, dist, pp, short)
    local COL_TEXT = 0xFFFFCC44
    local COL_DIST = 0xFFBBBBBB
    local COL_BG   = 0x88000000

    local wp = Vector3f.new(sp.x, sp.y + 1.5, sp.z)
    if not is_in_sight(wp) then return end
    local sc = world_to_screen(wp)
    if not sc then return end

    local cx, cy = sc.x, sc.y
    local label = pp and string.format("%s  %.0fm", short, dist) or short
    local text_w = #label * 7 + 12
    pcall(d2d.fill_rect, cx - text_w / 2, cy - 10, text_w, 20, COL_BG)
    pcall(d2d.text, spawn_font, label, cx - text_w / 2 + 6, cy - 8, COL_TEXT)
    if C.show_guid_titles and sp.guid and spawn_font then
        pcall(d2d.text, spawn_font, sp.guid, cx - #sp.guid * 3.5, cy + 12, 0xFFAABBCC)
    end
end

-- == Spawn Marker Dispatcher ==

local function render_enemy_markers_re7()
    if not C.show_spawns then return end
    if not (has_d2d or has_draw) then return end
    local font = has_d2d and OFont.get(14, true) or nil
    local pp = T.ppos and T.ppos() or nil
    local max_dist = C.spawn_range or 100
    for _, e in ipairs(R.enemies or {}) do
        pcall(function()
            if not e.pos then return end
            local d = pp and dist3(e.pos, pp) or 0
            if d > max_dist then return end
            local wp = { x = e.pos.x, y = e.pos.y + 1.7, z = e.pos.z }
            local sp = world_to_screen(wp)
            if not sp then return end
            local hp_txt = (e.mhp and e.mhp > 0) and string.format("  %d/%d", math.ceil(e.hp or 0), math.ceil(e.mhp)) or ""
            local label = string.format("%s%s  %.0fm", e.name or "Enemy", hp_txt, d)
            local col = e.dead and 0xFF888888 or 0xFF44FF88
            if has_d2d and font then
                pcall(d2d.fill_rect, sp.x - 4, sp.y - 2, #label * 8 + 8, 18, 0x99111118)
                pcall(d2d.text, font, label, sp.x, sp.y, col)
            elseif has_draw then
                pcall(draw.text, label, sp.x, sp.y, col)
            end
        end)
    end
end

local function render_spawn_markers()
    if IS_RE7 then return render_enemy_markers_re7() end
    if not C.show_spawns then return end
    if not R.spawn_ui_open then return end
    if not has_d2d then return end

    spawn_font = OFont.get(14, true)
    if not spawn_font then return end

    local tick = R.tick or 0
    if tick - spawn_last_scan > 120 or #spawn_cache == 0 then
        spawn_last_scan = tick
        pcall(scan_spawn_points)
        R.spawn_cache = spawn_cache
    end

    if #spawn_cache == 0 then return end

    local pp = T.ppos()
    local max_dist = C.spawn_range or 100
    local style = C.spawn_style or 1

    for _, sp in ipairs(spawn_cache) do
        pcall(function()
            local dist = pp and dist3(sp, pp) or 0
            if dist > max_dist then return end

            local label = sp.name or "Spawn"
            local short = label:match("cp_(%w+)SpawnParam") or label:match("cp_(%w+)") or label

            if style == 2 then
                render_spawn_diamond(sp, dist, pp, short)
            elseif style == 3 then
                render_spawn_beacon(sp, dist, pp, short)
            elseif style == 4 then
                render_spawn_minimal(sp, dist, pp, short)
            else
                render_spawn_cylinder(sp, dist, pp, short)
            end
        end)
    end
end

-- == Register D2D rendering ==

-- == Damage Numbers (RE7) ==

local dmg_list = {}
local dmg_coalesce = {}
local dmg_hooks_ok = false
local dmg_hook_label = "none"
local dmg_dbg = { fires = 0, spawns = 0, draws = 0, last = 0 }

local function dmg_coalesce_key(wx, wy, wz)
    return string.format("%d_%d_%d",
        math.floor(wx * 0.5), math.floor(wy * 0.5), math.floor(wz * 0.5))
end

local function dmg_spawn(damage, wx, wy, wz)
    dmg_dbg.spawns = dmg_dbg.spawns + 1
    if #dmg_list >= (C.dmg_max or 80) then table.remove(dmg_list, 1) end
    dmg_list[#dmg_list + 1] = {
        time = os.clock(),
        text = tostring(math.floor(damage)),
        val = damage,
        wx = wx, wy = wy, wz = wz,
        jitter = (math.random() - 0.5) * 2,
    }
end

local function dmg_new(damage, wx, wy, wz)
    if not C.show_damage or not damage or damage <= 0 then return end
    dmg_dbg.fires = dmg_dbg.fires + 1
    dmg_dbg.last = damage
    if C.dmg_combine then
        local key = dmg_coalesce_key(wx, wy, wz)
        local e = dmg_coalesce[key]
        if e and (os.clock() - e.time) < (C.dmg_combine_window or 0.15) then
            e.damage = e.damage + damage
            e.time = os.clock()
            e.wx, e.wy, e.wz = wx, wy, wz
        else
            dmg_coalesce[key] = { damage = damage, wx = wx, wy = wy, wz = wz, time = os.clock() }
        end
        return
    end
    dmg_spawn(damage, wx, wy, wz)
end

local function dmg_flush_coalesce()
    if not C.dmg_combine then
        if next(dmg_coalesce) then dmg_coalesce = {} end
        return
    end
    local now = os.clock()
    for key, e in pairs(dmg_coalesce) do
        if (now - e.time) >= (C.dmg_combine_window or 0.15) then
            dmg_spawn(e.damage, e.wx, e.wy, e.wz)
            dmg_coalesce[key] = nil
        end
    end
end

local function install_dmg_hooks()
    if dmg_hooks_ok then return end
    if not IS_RE7 then return end
    pcall(function()
        local eac_td = sdk.find_type_definition("app.EnemyActionController")
        if not eac_td then return end
        local di_td = sdk.find_type_definition("app.Collision.HitController.DamageInfo")
        if not di_td then return end
        local dmg_field = di_td:get_field("Damage")
        local get_pos = di_td:get_method("get_Position")
        local get_scale = di_td:get_method("get_DamageScale")
        if not dmg_field or not get_pos or not get_scale then return end
        local give_damage = eac_td:get_method("giveDamage")
        local give_die = eac_td:get_method("giveDie")
        if not give_damage or not give_die then return end
        local function on_damage(args)
            if not C.show_damage then return end
            pcall(function()
                if not args[3] then return end
                local info = sdk.to_managed_object(args[3])
                if not info then return end
                local dmg = dmg_field:get_data(info)
                if not dmg or dmg == 0 then return end
                local scale = get_scale:call(info)
                if not scale or scale == 0 then return end
                local pos = get_pos:call(info)
                if not pos then return end
                dmg_new(math.abs(dmg / scale), pos.x, pos.y, pos.z)
            end)
        end
        local hook_fn = function(args) on_damage(args) end
        local post_fn = function(rv) return rv end
        sdk.hook(give_damage, hook_fn, post_fn)
        sdk.hook(give_die, hook_fn, post_fn)
        dmg_hooks_ok = true
        dmg_hook_label = "giveDamage/giveDie"
    end)
end

if has_d2d then
    d2d.register(function() end, function()
        pcall(draw_enemy_panel)
        pcall(render_toasts)
        pcall(render_hud_strip)
        pcall(render_dev_overlay)
        pcall(render_spawn_markers)
        if C.show_damage and T.render_damage_numbers then pcall(T.render_damage_numbers, true) end
    end)
end

-- == Damage-number fonts, emitters and render ==

local _dmg_font_cache = {}
local _dmg_font_name = ""
local function dmg_font(size)
    if not has_d2d then return nil end
    if (C.dmg_font_name or "") ~= _dmg_font_name then
        _dmg_font_cache = {}
        _dmg_font_name = C.dmg_font_name or ""
    end
    size = math.floor(size + 0.5)
    if size < 8 then size = 8 elseif size > 110 then size = 110 end
    local f = _dmg_font_cache[size]
    if not f then
        pcall(function() f = d2d.Font.new(C.dmg_font_name, size, true) end)
        _dmg_font_cache[size] = f
    end
    return f
end

local function dmg_screen_size()
    local sw, sh
    if has_d2d then pcall(function() sw, sh = d2d.surface_size() end) end
    if not sw then sw = R.screen_w end
    if not sh then sh = R.screen_h end
    return sw or 1920, sh or 1080
end

local function dmg_ease_out(t) local u = 1 - t; return 1 - u * u end

local function dmg_pop_scale(t)
    if t < 0.12 then return 1.0 + 0.40 * (t / 0.12)
    elseif t < 0.30 then return 1.40 - 0.40 * ((t - 0.12) / 0.18)
    else return 1.0 end
end

local function dmg_tier_color(val)
    if not C.dmg_color_on then return 0xFF, 0xF0, 0xE0 end
    if val >= (C.dmg_thresh_huge or 500) then return 0xFF, 0x33, 0x33 end
    if val >= (C.dmg_thresh_big or 200) then return 0xFF, 0x88, 0x22 end
    return 0xFF, 0xF0, 0xE0
end

local function dmg_tier_scale(val)
    if not C.dmg_scale_dmg then return 1.0 end
    if val >= (C.dmg_thresh_huge or 500) then return 1.35 end
    if val >= (C.dmg_thresh_big or 200) then return 1.15 end
    return 1.0
end

local function dmg_emit_d2d(text, cx, cy, size, alpha, r, g, b)
    local font = dmg_font(size)
    if not font then return end
    local w = #text * size * 0.55
    local x = cx - w * 0.5
    local y = cy - size * 0.5
    local text_col = (alpha << 24) | (r << 16) | (g << 8) | b
    local shadow_col = math.floor(alpha * 0.8) << 24
    if C.dmg_outline then
        local o = 1
        pcall(d2d.text, font, text, x - o, y, shadow_col)
        pcall(d2d.text, font, text, x + o, y, shadow_col)
        pcall(d2d.text, font, text, x, y - o, shadow_col)
        pcall(d2d.text, font, text, x, y + o, shadow_col)
    end
    if (C.dmg_shadow or 0) > 0 then
        pcall(d2d.text, font, text, x + C.dmg_shadow, y + C.dmg_shadow, shadow_col)
    end
    dmg_dbg.draws = dmg_dbg.draws + 1
    pcall(d2d.text, font, text, x, y, text_col)
end

local DMG_SEG = {
    ["0"] = { A=1, B=1, C=1, D=1, E=1, F=1 },
    ["1"] = { B=1, C=1 },
    ["2"] = { A=1, B=1, G=1, E=1, D=1 },
    ["3"] = { A=1, B=1, G=1, C=1, D=1 },
    ["4"] = { F=1, G=1, B=1, C=1 },
    ["5"] = { A=1, F=1, G=1, C=1, D=1 },
    ["6"] = { A=1, F=1, G=1, E=1, C=1, D=1 },
    ["7"] = { A=1, B=1, C=1 },
    ["8"] = { A=1, B=1, C=1, D=1, E=1, F=1, G=1 },
    ["9"] = { A=1, B=1, C=1, D=1, F=1, G=1 },
    ["-"] = { G=1 },
}

local function dmg_seg_digit(ch, x, y, w, h, th, col)
    local s = DMG_SEG[ch]
    if not s then return end
    local hh = h * 0.5
    if s.A then pcall(draw.filled_rect, x,          y,                 w,  th, col) end
    if s.G then pcall(draw.filled_rect, x,          y + hh - th * 0.5, w,  th, col) end
    if s.D then pcall(draw.filled_rect, x,          y + h  - th,       w,  th, col) end
    if s.F then pcall(draw.filled_rect, x,          y,                 th, hh, col) end
    if s.B then pcall(draw.filled_rect, x + w - th, y,                 th, hh, col) end
    if s.E then pcall(draw.filled_rect, x,          y + hh,            th, hh, col) end
    if s.C then pcall(draw.filled_rect, x + w - th, y + hh,            th, hh, col) end
end

local function dmg_seg_number(text, x0, y0, w, h, th, gap, col)
    local x = x0
    for i = 1, #text do
        dmg_seg_digit(text:sub(i, i), x, y0, w, h, th, col)
        x = x + w + gap
    end
end

local function dmg_emit_draw(text, cx, cy, size, alpha, r, g, b)
    local h   = size * 1.25
    local w   = h * 0.55
    local th  = math.max(2, h * 0.16)
    local gap = w * 0.35
    local n   = #text
    local total = n * w + (n - 1) * gap
    local x0  = cx - total * 0.5
    local y0  = cy - h * 0.5
    local col = (alpha << 24) | (b << 16) | (g << 8) | r
    if C.dmg_outline then
        local o   = math.max(1, math.floor(th * 0.6))
        local blk = math.floor(alpha * 0.9) << 24
        dmg_seg_number(text, x0 - o, y0,     w, h, th, gap, blk)
        dmg_seg_number(text, x0 + o, y0,     w, h, th, gap, blk)
        dmg_seg_number(text, x0,     y0 - o, w, h, th, gap, blk)
        dmg_seg_number(text, x0,     y0 + o, w, h, th, gap, blk)
    end
    dmg_seg_number(text, x0, y0, w, h, th, gap, col)
    dmg_dbg.draws = dmg_dbg.draws + 1
end

local function render_damage_numbers(is_d2d)
    if not C.show_damage then return end
    if is_d2d and not has_d2d then return end
    if not is_d2d and not has_draw then return end
    local now = os.clock()
    local sw, sh = dmg_screen_size()
    local duration = C.dmg_duration or 1.2
    local alive = {}
    for _, dn in ipairs(dmg_list) do
        if (now - dn.time) / duration <= 1 then alive[#alive + 1] = dn end
    end
    dmg_list = alive
    local SPREAD = 22
    for idx, dn in ipairs(dmg_list) do
        local t = (now - dn.time) / duration
        if t < 0 then t = 0 end
        local alpha = 255
        if t < 0.05 then alpha = math.floor(255 * (t / 0.05))
        elseif t > 0.60 then alpha = math.floor(255 * (1.0 - (t - 0.60) / 0.40)) end
        local show = alpha >= 3 and alpha <= 255
        local cx, cy = nil, nil
        if show then
            local spread = (idx - 1) % 6
            if (C.dmg_mode or 0) == 1 then
                cx = sw * 0.5 + dn.jitter * (C.dmg_drift or 0) + spread * SPREAD
                cy = sh * 0.5 - 70 - (C.dmg_rise or 90) * dmg_ease_out(t) - spread * SPREAD
            else
                local sp = world_to_screen({ x = dn.wx, y = dn.wy, z = dn.wz })
                if sp then
                    cx = sp.x + dn.jitter * (C.dmg_drift or 0) * t + spread * (SPREAD * 0.5)
                    cy = sp.y - 24 - (C.dmg_rise or 90) * dmg_ease_out(t) - spread * (SPREAD * 0.5)
                else
                    show = false
                end
            end
        end
        if show then
            local r, g, b = dmg_tier_color(dn.val)
            local size = (C.dmg_font_size or 22) * dmg_tier_scale(dn.val)
            if C.dmg_pop then size = size * dmg_pop_scale(t) end
            if is_d2d then
                dmg_emit_d2d(dn.text, cx, cy, size, alpha, r, g, b)
            else
                dmg_emit_draw(dn.text, cx, cy, size, alpha, r, g, b)
            end
        end
    end
end

local function dmg_test_spawn()
    dmg_spawn(math.random(50, (C.dmg_thresh_huge or 500) + 200), 0, 0, 0)
end
local function dmg_live_count() return #dmg_list end

T.draw_enemy_panel = draw_enemy_panel
T.dev_scan_rotation = dev_scan_rotation
T.scan_spawn_points = scan_spawn_points
T.install_dmg_hooks = install_dmg_hooks
T.dmg_flush_coalesce = dmg_flush_coalesce
T.render_damage_numbers = render_damage_numbers
T.dmg_test_spawn = dmg_test_spawn
T.dmg_live_count = dmg_live_count
T.dmg_dbg = dmg_dbg
T.dmg_hook_label = function() return dmg_hook_label end

-- == Item Indicator Rendering ==

local function render_item_indicators()
    if not C.show_items then return end
    local items = R.item_indicators
    if not items or not next(items) then return end

    local camera = sdk.get_primary_camera()
    if not camera then return end
    local vpm = camera:call("get_ViewProjMatrix")
    if not vpm then return end

    local sm = sdk.get_native_singleton("via.SceneManager")
    local sm_td = sdk.find_type_definition("via.SceneManager")
    if not sm or not sm_td then return end
    local mainView = sdk.call_native_func(sm, sm_td, "get_MainView")
    if not mainView then return end
    local screen_size = mainView:call("get_WindowSize")
    if not screen_size then return end
    local sw, sh = screen_size.w, screen_size.h

    for _, itm in pairs(items) do
        local show = true
        if itm.is_key then
            show = C.show_key_items
        elseif itm.category == "Box" then
            show = C.show_box_items
        elseif itm.category == "Raccoon" or itm.category == "Goat" then
            show = C.show_raccoon
        elseif itm.category == "Spawner" then
            show = C.show_item_spawner
        else
            show = C.show_item_core
        end

        if show and itm.pos then
            local v0, v1, v2, v3 = vpm[0], vpm[1], vpm[2], vpm[3]
            local px, py, pz = itm.pos.x, itm.pos.y, itm.pos.z
            local clipX = v0.x * px + v1.x * py + v2.x * pz + v3.x
            local clipY = v0.y * px + v1.y * py + v2.y * pz + v3.y
            local clipW = v0.w * px + v1.w * py + v2.w * pz + v3.w
            if clipW > 0.001 then
                local nx, ny = clipX / clipW, clipY / clipW
                local sx = (1.0 + nx) * 0.5 * sw
                local sy = (1.0 - ny) * 0.5 * sh

                local color = 0xFFCCCCCC
                if itm.source == "spawner" then
                    color = C.color_item_spawner
                elseif itm.source == "core" then
                    color = C.color_item_core
                end
                if itm.is_key then
                    color = C.color_item_key
                elseif itm.category == "Box" then
                    color = C.color_item_box
                elseif itm.category == "Raccoon" or itm.category == "Goat" then
                    color = C.color_item_raccoon
                end

                local src_tag = ""
                if itm.source == "spawner" then src_tag = " (IS)"
                elseif itm.source == "core" then src_tag = " [C]" end
                local text = string.format("%s%s%s: %.0fm", itm.name, itm.suffix or "", src_tag, itm.dist or 0)
                draw.text(text, sx, sy, color)
                if (C.show_guid_titles or C.show_item_guids) and itm.guid then
                    draw.text(itm.guid, sx, sy + 16, 0xFFFFCC44)
                end
            end
        end
    end
end

T.render_item_indicators = render_item_indicators

end

-- == UI ==
do
local C, R = T.C, T.R
local mgr, toast = T.mgr, T.toast
local get_scene = T.get_scene
local cfg_save, cfg_flush = T.cfg_save, T.cfg_flush
local vk_name = T.vk_name
local hp_vals, ppos, pxf, php = T.hp_vals, T.ppos, T.pxf, T.php
local dist3 = T.dist3

-- == UI - Colors ==

local CLR = {
    ON        = 0xFF44FF88,
    OFF       = 0xFFEEEEFF,
    SUCCESS   = 0xFF44FF88,
    DANGER    = 0xFF6666FF,
    ACCENT    = 0xFFFFDD88,
    HEAD      = 0xFFEEEEFF,
    CAT       = 0xFFFFDD88,
    MUTED     = 0xFF999999,
    WARN      = 0xFFE0E0E0,
    HP_BG     = 0xFF333344,
    WHITE     = 0xFFEEEEFF,
    GOLD      = 0xFFE0E0E0,
}

function CLR.to_d2d(col)
    local a = bit.band(bit.rshift(col, 24), 0xFF)
    local b = bit.band(bit.rshift(col, 16), 0xFF)
    local g = bit.band(bit.rshift(col,  8), 0xFF)
    local r = bit.band(col, 0xFF)
    return bit.bor(bit.lshift(a, 24), bit.lshift(r, 16), bit.lshift(g, 8), b)
end

T.CLR = CLR

local function ui_scale()
    local ok, fs = pcall(imgui.get_font_size)
    return ok and fs and (fs / 13.0) or 1.0
end
T.ui_scale = ui_scale

local function scaled(px)
    if C.ui_dpi_scale == false then return px end
    return math.floor(px * ui_scale())
end


-- == UI - Helpers ==

local function section(text, color)
    imgui.spacing()
    imgui.spacing()
    imgui.push_style_color(27, color or CLR.CAT)
    imgui.separator()
    imgui.pop_style_color(1)
    imgui.text_colored("  " .. text, color or CLR.CAT)
    imgui.spacing()
end

local feature = T.feature

local function hotkey_tag(hk_key)
    local vk = hk_key and C[hk_key]
    if vk and vk > 0 then
        imgui.same_line()
        imgui.text_colored("[" .. vk_name(vk) .. "]", CLR.MUTED)
    end
end

local function tog(label, key, off_fn, hk_key, tip)
    local v = C[key] == true
    imgui.push_style_color(0, v and CLR.ON or CLR.OFF)
    local ch, nv = imgui.checkbox(label, v)
    imgui.pop_style_color(1)
    if tip and imgui.is_item_hovered() then imgui.set_tooltip(tip) end
    hotkey_tag(hk_key)
    if ch then
        C[key] = nv
        if not nv and off_fn then pcall(off_fn) end
        pcall(cfg_save)
    end
end

local function slide(label, key, lo, hi, fmt)
    local ch, v = imgui.slider_float(label, C[key], lo, hi, fmt)
    if ch then C[key] = v; T.cfg_touch() end
end

local function slide_int(label, key, lo, hi)
    local ch, v = imgui.slider_int(label, C[key], lo, hi)
    if ch then C[key] = v; T.cfg_touch() end
end

local function drag_int(label, key, step, lo, hi)
    local ch, v = imgui.drag_int(label, C[key], step, lo, hi)
    if ch then C[key] = v; T.cfg_touch() end
end

local function hp_bar(cur, mx, w)
    if not cur or not mx or mx <= 0 then imgui.text_colored("HP: ---", CLR.MUTED); return end
    local r = math.max(0, math.min(1, cur / mx))
    imgui.progress_bar(r, {w, 16}, ("%d / %d"):format(cur, mx))
end

-- == UI - Player ==

local SPEED_PRESETS = { {1.0, "1x"}, {1.5, "1.5x"}, {2.0, "2x"}, {2.5, "2.5x"}, {3.0, "3x"} }
local HAS_WALK_AND_RUN_SPEED = not (IS_RE8 or IS_RE7 or IS_ONIMUSHA)

local function ui_player_speed()
    for i, preset in ipairs(SPEED_PRESETS) do
        if i > 1 then imgui.same_line() end
        if imgui.small_button(preset[2] .. "##spd") then
            C.player_speed = preset[1]; C.walk_speed = preset[1]; C.run_speed = preset[1]
            T.cfg_touch()
        end
    end
    if HAS_WALK_AND_RUN_SPEED then
        slide("Walk Speed##ps", "walk_speed", 0.5, 5.0, "%.2fx")
        slide("Run Speed##ps", "run_speed", 0.5, 5.0, "%.2fx")
    else
        slide("Speed##ps", "player_speed", 0.5, 5.0, "%.2fx")
    end
end

local function ui_noclip()
    imgui.push_style_color(0, C.noclip and CLR.ON or CLR.OFF)
    local ch, nv = imgui.checkbox("NoClip", C.noclip)
    imgui.pop_style_color(1)
    if imgui.is_item_hovered() then imgui.set_tooltip("Fly through walls. Always starts off after a restart") end
    hotkey_tag("hk_noclip")
    if ch then
        if nv then pcall(T.noclip_on) else pcall(T.noclip_off) end
    end
    if C.noclip and T.nc_state and T.nc_state.pos then
        local np = T.nc_state.pos
        local ch_x, vx = imgui.drag_float("X##nc_pos", np.x, 0.5, -99999, 99999, "%.2f")
        local ch_y, vy = imgui.drag_float("Y##nc_pos", np.y, 0.5, -99999, 99999, "%.2f")
        local ch_z, vz = imgui.drag_float("Z##nc_pos", np.z, 0.5, -99999, 99999, "%.2f")
        if ch_x or ch_y or ch_z then
            T.nc_state.pos = Vector3f.new(ch_x and vx or np.x, ch_y and vy or np.y, ch_z and vz or np.z)
        end
        if imgui.small_button("Copy Position##nc") then
            local s = string.format("%.4f, %.4f, %.4f", np.x, np.y, np.z)
            pcall(imgui.set_clipboard, s)
            toast("Copied: " .. s, 0xFFFFCC44)
        end
    end
    if imgui.tree_node("NoClip Settings##ncs") then
        slide("Speed##nc", "noclip_speed", 1.0, 50.0, "%.1f")
        slide("Vertical Speed##nc", "noclip_vert_speed", 1.0, 50.0, "%.1f")
        slide("Boost##nc", "noclip_boost", 1.0, 10.0, "%.1fx")
        slide("Slow##nc", "noclip_slow", 0.05, 1.0, "%.2fx")
        slide("Yaw Offset##nc", "noclip_yaw_offset", 0, 360, "%.0f°")
        tog("Anti-Death", "noclip_anti_death", nil, nil, "Prevent player death while noclipping")
        tog("No Fall Damage", "noclip_no_fall", nil, nil, "Suppress fall system to prevent fall death")
        tog("Sync Rotation", "noclip_sync_rotation", nil, nil, "Rotate player body to face camera direction")
        imgui.tree_pop()
    end
end

local function ui_position()
    if imgui.button("Set Bookmark") then T.set_bookmark() end
    hotkey_tag("hk_bookmark")
    local mark = R.bookmark
    if mark then
        imgui.same_line()
        if imgui.button("Warp to Bookmark") then T.warp_to_bookmark() end
        hotkey_tag("hk_warp")
        imgui.text_colored(("Bookmark: %.1f, %.1f, %.1f"):format(mark.x, mark.y, mark.z), CLR.MUTED)
    end
    local pos = ppos()
    if not pos then
        imgui.text_colored("No player in the scene", CLR.MUTED)
        return
    end
    if imgui.tree_node("Coordinates##pos_tree") then
        local ch_x, vx = imgui.drag_float("X##pos", pos.x, 0.5, -99999, 99999, "%.1f")
        local ch_y, vy = imgui.drag_float("Y##pos", pos.y, 0.5, -99999, 99999, "%.1f")
        local ch_z, vz = imgui.drag_float("Z##pos", pos.z, 0.5, -99999, 99999, "%.1f")
        if ch_x or ch_y or ch_z then
            T.warp_player(ch_x and vx or pos.x, ch_y and vy or pos.y, ch_z and vz or pos.z)
        end
        tog("Freeze X", "freeze_x"); imgui.same_line(); tog("Freeze Y", "freeze_y"); imgui.same_line(); tog("Freeze Z", "freeze_z")
        imgui.tree_pop()
    end
end

local function ui_perspective()
    if imgui.button("Toggle 1P / 3P##toggle_pov") and T.toggle_perspective then pcall(T.toggle_perspective) end
    if imgui.is_item_hovered() then imgui.set_tooltip("Switch between First-Person and Third-Person camera") end
    hotkey_tag("hk_perspective")
    local mode = T.get_current_view_mode and T.get_current_view_mode()
    if mode ~= nil then
        local label = mode == 0 and "Third-Person" or (mode == 1 and "First-Person" or ("Mode " .. tostring(mode)))
        imgui.same_line()
        imgui.text_colored(label, CLR.ON)
    end
end

local function ui_player()
    section("Health", CLR.CAT)
    local cur, max = hp_vals()
    hp_bar(cur, max, scaled(240))
    if feature("god_mode") then tog("God Mode", "god_mode", T.god_off, "hk_god", "Take no damage") end
    if feature("hp_lock") then
        tog("Lock HP", "hp_lock", nil, nil, "Hold health at a fixed value")
        if C.hp_lock then
            imgui.same_line()
            imgui.set_next_item_width(scaled(120))
            drag_int("##hplv", "hp_lock_val", 1, 1, 99999)
        end
    end
    if feature("stealth") then tog("Stealth", "stealth", nil, "hk_stealth", "Enemies cannot see or hear you") end

    if feature("player_speed") or feature("noclip") then section("Movement", CLR.CAT) end
    if feature("player_speed") then
        tog("Player Speed", "player_speed_on", T.reset_speed, "hk_speed")
        if C.player_speed_on then ui_player_speed() end
    end
    if feature("noclip") then ui_noclip() end

    if feature("warp") then
        section("Position", CLR.CAT)
        ui_position()
    end

    if feature("perspective") then
        section("Perspective", CLR.CAT)
        ui_perspective()
    end
end

-- == UI - Combat ==

local function ui_damage_numbers()
    section("Damage Numbers", CLR.CAT)
    tog("Show Damage Numbers", "show_damage", nil, nil, "Floating damage popups (EnemyActionController.giveDamage/giveDie)")
    if C.show_damage then
        if C.ohk then imgui.text_colored("Values reflect the OHK multiplier while One-Hit Kill is on", CLR.MUTED) end
        local ch, v
        ch, v = imgui.combo("Mode##dmg", (C.dmg_mode or 0) + 1, { "World (on enemy)", "Crosshair (center)" })
        if ch then C.dmg_mode = v - 1; pcall(cfg_save) end
        do
            local font_list = { "Impact", "Arial Black", "Bahnschrift", "Segoe UI Black", "Franklin Gothic Medium", "Consolas", "Verdana", "Tahoma" }
            local cur_idx = 0
            for i, f in ipairs(font_list) do if f == C.dmg_font_name then cur_idx = i; break end end
            if cur_idx == 0 then font_list[#font_list + 1] = C.dmg_font_name; cur_idx = #font_list end
            ch, v = imgui.combo("Font##dmg", cur_idx, font_list)
            if ch then C.dmg_font_name = font_list[v]; pcall(cfg_save) end
        end
        ch, v = imgui.slider_int("Font Size##dmg", C.dmg_font_size, 14, 72)
        if ch then C.dmg_font_size = v; pcall(cfg_save) end
        ch, v = imgui.slider_int("Shadow##dmg", C.dmg_shadow, 0, 6)
        if ch then C.dmg_shadow = v; pcall(cfg_save) end
        ch, v = imgui.slider_float("Duration##dmg", C.dmg_duration, 0.3, 3.0, "%.1fs")
        if ch then C.dmg_duration = v; pcall(cfg_save) end
        ch, v = imgui.slider_float("Rise##dmg", C.dmg_rise, 20, 220, "%.0f px")
        if ch then C.dmg_rise = v; pcall(cfg_save) end
        ch, v = imgui.slider_float("Drift##dmg", C.dmg_drift, 0, 60, "%.0f px")
        if ch then C.dmg_drift = v; pcall(cfg_save) end
        tog("Outline", "dmg_outline")
        tog("Scale Pop", "dmg_pop")
        tog("Scale by Damage", "dmg_scale_dmg")
        tog("Combine Multi-Hit", "dmg_combine", nil, nil, "Sum near-simultaneous hits (shotgun pellets) into one number")
        if C.dmg_combine then
            ch, v = imgui.slider_float("Combine Window##dmg", C.dmg_combine_window, 0.05, 0.5, "%.2fs")
            if ch then C.dmg_combine_window = v; pcall(cfg_save) end
        end
        tog("Color Tiers", "dmg_color_on")
        if C.dmg_color_on then
            ch, v = imgui.slider_int("Big Hit (Orange)##dmg", C.dmg_thresh_big, 50, 1000)
            if ch then C.dmg_thresh_big = v; pcall(cfg_save) end
            ch, v = imgui.slider_int("Huge Hit (Red)##dmg", C.dmg_thresh_huge, 100, 5000)
            if ch then C.dmg_thresh_huge = v; pcall(cfg_save) end
        end
        if imgui.tree_node("Debug##dmg_dbg") then
            local hook_label = "none"
            if T.dmg_hook_label then pcall(function() hook_label = T.dmg_hook_label() or "none" end) end
            local fires, spawns, draws, last = 0, 0, 0, 0
            if T.dmg_dbg then fires, spawns, draws, last = T.dmg_dbg.fires or 0, T.dmg_dbg.spawns or 0, T.dmg_dbg.draws or 0, T.dmg_dbg.last or 0 end
            local live = 0
            if T.dmg_live_count then pcall(function() live = T.dmg_live_count() or 0 end) end
            imgui.text(("Hook: %s"):format(hook_label))
            imgui.text(("Fires: %d   Spawns: %d   Draws: %d"):format(fires, spawns, draws))
            imgui.text(("Live: %d   Last: %d"):format(live, last))
            imgui.text_colored("Tip: Test spawns show only in Crosshair mode.", CLR.MUTED)
            if imgui.button("Spawn Test Number##dmg") then pcall(T.dmg_test_spawn) end
            imgui.tree_pop()
        end
    end
end

local function ui_enemy_list()
    local count = #R.enemies
    local label = count > 0 and ("Enemy List (%d)###enemy_list"):format(count) or "Enemy List###enemy_list"
    if not imgui.tree_node(label) then return end
    R.enemy_list_shown_tick = R.tick
    if count == 0 then imgui.text_colored("No enemies nearby", CLR.MUTED) end
    for i, e in ipairs(R.enemies) do
        if i > 30 then imgui.text_colored("...", CLR.MUTED); break end
        local header
        if C.show_guid_titles and e.guid then
            header = string.format("%s  HP:%d/%d  (%.0fm)###enemy_%d", e.guid, e.hp, e.mhp, e.dist, i)
        else
            header = string.format("%s  HP:%d/%d  (%.0fm)###enemy_%d", e.name, e.hp, e.mhp, e.dist, i)
        end
        if imgui.tree_node(header) then
            imgui.text(("Name:     %s"):format(e.name))
            if e.go_name then imgui.text(("Object:   %s"):format(e.go_name)) end
            if e.kind_type then imgui.text(("Type:     %s"):format(e.kind_type)) end
            imgui.text(("HP:       %d / %d"):format(e.hp, e.mhp))
            if e.lv or e.mlv then imgui.text(("HP Level: %s / %s"):format(tostring(e.lv or "?"), tostring(e.mlv or "?"))) end
            imgui.text(("Distance: %.1fm"):format(e.dist))
            if e.pos then imgui.text(("Position: %.3f, %.3f, %.3f"):format(e.pos.x, e.pos.y, e.pos.z)) end
            imgui.text(("Dead:     %s"):format(tostring(e.dead or false)))
            if e.guid then
                imgui.text(("GUID:     %s"):format(e.guid))
                imgui.same_line()
                if imgui.button("Copy##eguid_" .. i) then pcall(function() imgui.set_clipboard(e.guid) end); toast("GUID: " .. e.guid, 0xFF44FF88) end
            end
            if e.go_addr then
                imgui.text(("Path:     %s"):format(e.go_addr))
                imgui.same_line()
                if imgui.button("Copy##epath_" .. i) then pcall(function() imgui.set_clipboard(e.go_addr) end); toast("Path: " .. e.go_addr, 0xFF44FF88) end
            end
            if e.spawn_id then
                imgui.text(("SpawnID:  %s"):format(e.spawn_id))
                imgui.same_line()
                if imgui.button("Copy##esid_" .. i) then toast("SpawnID: " .. e.spawn_id, 0xFF44FF88) end
            end
            imgui.tree_pop()
        end
    end
    imgui.tree_pop()
end

local function ui_combat()
    section("Weapons", CLR.CAT)
    if feature("infinite_ammo") then tog("Infinite Ammo", "inf_ammo", T.arsenal_off, nil, "Never run out of ammunition") end
    if feature("one_hit_kill") then
        tog("One-Hit Kill", "ohk", T.ohk_off, nil, "Keeps every tracked enemy's HP at 2, so any hit kills them")
    end
    if feature("no_recoil") then tog("No Recoil", "no_recoil", nil, nil, "Remove all camera recoil and aim shake") end
    if feature("no_sway") then tog("No Sway", "no_sway", nil, nil, "Suppress all camera sway and shake effects") end
    if feature("melee_durability") then
        tog("Indestructible Melee", "inf_melee", T.arsenal_off)
        tog("Infinite Axe/Knife Durability", "inf_durability", nil, nil, "Axe and knife handles never break")
    end
    if feature("consumables") then
        tog("Infinite Grenades", "inf_grenades")
        tog("Infinite Injector", "inf_injector", nil, nil, "Hemolytic Injector never consumed")
    end

    if feature("enemy_scan") or feature("freeze_enemies") then section("Enemies", CLR.CAT) end
    if feature("freeze_enemies") then
        tog("Freeze Enemies", "motion_freeze", T.freeze_enemies, "hk_freeze",
            "Stops enemy animation. Merchants and anyone acting in a cutscene keep moving.\nAlways starts off after a restart")
        if C.motion_freeze and R.freeze_paused then
            imgui.same_line()
            imgui.text_colored("paused during cutscene", CLR.ACCENT)
        end
    end
    if feature("enemy_speed") then
        tog("Enemy Speed Override", "enemy_speed_on", nil, nil, "Change enemy walk/run speed")
        if C.enemy_speed_on then slide("Enemy Speed##espd", "enemy_speed", 0.1, 5.0, "%.2fx") end
    end
    if feature("enemy_scan") then ui_enemy_list() end

    if feature("damage_numbers") then ui_damage_numbers() end
end

-- == UI - Item Indicator ==

local function ui_item_indicator()
    tog("Show Item Indicators", "show_items")
    if C.show_items then
        tog("Show GUIDs", "show_item_guids", nil, nil, IS_RE8 and "Show each item's items.csv GUID below its label" or "Show each item's GUID below its label")
        section("Source Type", CLR.CAT)
        if IS_RE8 then
            tog("Pickups", "show_item_core", nil, nil, "Items in the world, ready to pick up")
            tog("Unspawned Spawn Points", "show_item_spawner", nil, nil, "Placed items that have not appeared yet (closed drawers, events). May include items already collected")
        else
            tog("ItemCore (Pickups)", "show_item_core", nil, nil, "Direct item pickups on the ground")
            tog("ItemSpawner (Triggers)", "show_item_spawner", nil, nil, "Items from drawers, enemy drops, etc.")
        end
        section("Category", CLR.CAT)
        tog("Key Items", "show_key_items")
        if IS_RE8 then
            tog("Crates", "show_box_items", nil, nil, "Unbroken crates, with the item inside")
            tog("Goats of Warding", "show_raccoon")
        else
            tog("Boxes / Barrels", "show_box_items")
            tog("Mr. Raccoon", "show_raccoon")
        end
        imgui.spacing()
        local ch_d, vd = imgui.slider_float("Visible Distance##itm", C.item_distance, 5, 200, "%.0fm")
        if ch_d then C.item_distance = vd; pcall(cfg_save) end
        local ch_s, vs = imgui.slider_float("Scan Interval##itm", C.item_scan_interval, 0.5, 5.0, "%.1fs")
        if ch_s then C.item_scan_interval = vs; pcall(cfg_save) end
        local ch_f, vf = imgui.slider_int("Font Size##itm", C.item_font_size, 12, 48)
        if ch_f then C.item_font_size = vf; pcall(cfg_save) end
        imgui.spacing()
        if imgui.tree_node("Item Colors##itm_col") then
            local PRESETS = {
                { name = "Red",     color = 0xFF0000FF },
                { name = "Green",   color = 0xFF00CC44 },
                { name = "Blue",    color = 0xFFFF8800 },
                { name = "Cyan",    color = 0xFFFFDD00 },
                { name = "Yellow",  color = 0xFF00FFFF },
                { name = "Orange",  color = 0xFF00AAFF },
                { name = "Gold",    color = 0xFF00D4FF },
                { name = "Pink",    color = 0xFFBB77FF },
                { name = "Magenta", color = 0xFFFF44FF },
                { name = "Purple",  color = 0xFFCC4488 },
                { name = "Gray",    color = 0xFF808080 },
                { name = "White",   color = 0xFFFFFFFF },
            }
            local preset_names = {}
            for i, p in ipairs(PRESETS) do preset_names[i] = p.name end

            local function color_row(label, cfg_key)
                local cur = C[cfg_key] or 0xFFFFFFFF
                local sel_idx = #PRESETS
                for i, p in ipairs(PRESETS) do
                    if p.color == cur then sel_idx = i; break end
                end
                imgui.text_colored("■", cur); imgui.same_line()
                local changed, new_idx = imgui.combo(label .. "##cc", sel_idx, preset_names)
                if changed then
                    C[cfg_key] = PRESETS[new_idx].color
                    pcall(cfg_save)
                end
            end

            imgui.text_colored("Category Colors", CLR.HEAD)
            color_row("Key Item",    "color_item_key")
            color_row(IS_RE8 and "Crate" or "Box", "color_item_box")
            color_row(IS_RE8 and "Goat" or "Raccoon", "color_item_raccoon")
            imgui.spacing()
            imgui.text_colored("Source Colors", CLR.HEAD)
            color_row("Pickup",      "color_item_core")
            color_row("Spawner",     "color_item_spawner")
            imgui.tree_pop()
        end
        local count = 0
        local sorted_items = {}
        for addr, itm in pairs(R.item_indicators) do count = count + 1; sorted_items[#sorted_items + 1] = { addr = addr, data = itm } end
        imgui.spacing(); imgui.separator()
        if count > 0 and imgui.tree_node(("Item List (%d)###item_list"):format(count)) then
            table.sort(sorted_items, function(a, b) return (a.data.dist or 999) < (b.data.dist or 999) end)
            for i, entry in ipairs(sorted_items) do
                if i > 50 then imgui.text_colored("...", CLR.MUTED); break end
                local itm = entry.data
                local cat_tag = itm.category or "Item"
                local header
                if C.show_guid_titles and itm.guid then
                    header = string.format("[%s] %s  (%.0fm)###itm_%s", cat_tag, itm.guid, itm.dist or 0, tostring(entry.addr))
                else
                    header = string.format("[%s] %s  (%.0fm)###itm_%s", cat_tag, itm.name or "?", itm.dist or 0, tostring(entry.addr))
                end
                if imgui.tree_node(header) then
                    imgui.text(("Name:     %s"):format(itm.name or "?"))
                    if itm.go_name then imgui.text(("Object:   %s"):format(itm.go_name)) end
                    imgui.text(("Category: %s"):format(itm.category or "?"))
                    if itm.source then
                        local src_label = itm.source == "spawner" and (IS_RE8 and "Spawn point" or "ItemSpawner")
                            or (IS_RE8 and "Pickup" or "ItemCore")
                        local src_col = itm.source == "spawner" and 0xFFFF44FF or 0xFF00DDFF
                        imgui.text("Source:   "); imgui.same_line(); imgui.text_colored(src_label, src_col)
                    end
                    imgui.text(("Distance: %.1fm"):format(itm.dist or 0))
                    if itm.pos then imgui.text(("Position: %.3f, %.3f, %.3f"):format(itm.pos.x, itm.pos.y, itm.pos.z)) end
                    if itm.guid then
                        imgui.text(("GUID:     %s"):format(itm.guid))
                        imgui.same_line()
                        if imgui.button("Copy##iguid_" .. tostring(entry.addr)) then pcall(function() imgui.set_clipboard(itm.guid) end); toast("GUID: " .. itm.guid, 0xFF44FF88) end
                    end
                    if itm.go_addr then
                        imgui.text(("Path:     %s"):format(itm.go_addr))
                        imgui.same_line()
                        if imgui.button("Copy##ipath_" .. tostring(entry.addr)) then pcall(function() imgui.set_clipboard(itm.go_addr) end); toast("Path: " .. itm.go_addr, 0xFF44FF88) end
                    end
                    if itm.is_key then imgui.text_colored("★ Key Item", 0xFF4444FF) end
                    imgui.tree_pop()
                end
            end
            imgui.tree_pop()
        elseif count == 0 then
            imgui.text_colored("No items in range", CLR.MUTED)
        end
    end
end

-- == UI - Inventory / Weapons ==

local function ui_inventory()
    if feature("unlock_recipes") or feature("remote_storage") then section("Cheats", CLR.CAT) end
    if feature("unlock_recipes") then tog("Unlock All Recipes", "unlock_recipes", nil, nil, "Show all crafting recipes") end
    if feature("remote_storage") then
        tog("Remote Storage", "remote_storage", nil, "hk_remote_storage", "Open the item box from anywhere")
        if C.remote_storage and imgui.button("Open / Close Item Box") then pcall(T.toggle_remote_storage) end
    end
    section("Item Spawner", CLR.CAT)
    if IS_RE7 then imgui.text_colored("Items are added to the item box", CLR.MUTED) end
    if T._itemdb then
        local db = T._itemdb
        if #db.items == 0 then
            if T.itemdb_try_build then pcall(T.itemdb_try_build) end
            imgui.text_colored("Loading item database... load a save first.", CLR.MUTED)
        else
            if not db._sorted then
                table.sort(db.items, function(a, b) return a.name < b.name end)
                db._sorted = true
            end

            imgui.set_next_item_width(scaled(150))
            local cat_idx = 1
            for i, c in ipairs(db.categories) do
                if c == db.sel_cat then cat_idx = i end
            end
            local cc, cv = imgui.combo("Category##ie_cat", cat_idx, db.categories)
            if cc then db.sel_cat = db.categories[cv] or "All"; db._filtered = nil end

            imgui.set_next_item_width(-1)
            local sc, sv = imgui.input_text("Search##ie_search", db.search)
            if sc then db.search = sv; db._filtered = nil end
            imgui.spacing()

            local srch = (db.search or ""):lower()
            if not db._filtered then
                db._filtered = {}
                db._filtered_labels = {}
                local name_counts = {}
                for _, item in ipairs(db.items) do
                    local cat_ok = (db.sel_cat == "All" or db.sel_cat == item.category)
                    local srch_ok = (srch == "" or item.name:lower():find(srch, 1, true))
                    if cat_ok and srch_ok then
                        name_counts[item.name] = (name_counts[item.name] or 0) + 1
                    end
                end
                for _, item in ipairs(db.items) do
                    local cat_ok = (db.sel_cat == "All" or db.sel_cat == item.category)
                    local srch_ok = (srch == "" or item.name:lower():find(srch, 1, true))
                    if cat_ok and srch_ok then
                        db._filtered[#db._filtered + 1] = item
                        local lbl = item.name
                        if name_counts[item.name] and name_counts[item.name] > 1 then
                            local suffix = item.id_text:gsub("^Item_", ""):gsub("_", " ")
                            lbl = lbl .. "  (" .. suffix .. ")"
                        end
                        if item.category and item.category ~= "Other" then
                            lbl = lbl .. "  [" .. item.category .. "]"
                        end
                        lbl = lbl .. "##" .. item.id_text
                        db._filtered_labels[#db._filtered_labels + 1] = lbl
                    end
                end
            end

            imgui.text_colored(#db._filtered .. " / " .. #db.items .. " items", CLR.MUTED)
            db._sel_idx = db._sel_idx or 1
            if db._sel_idx > #db._filtered then db._sel_idx = 1 end
            imgui.set_next_item_width(-1)
            local ic, iv = imgui.combo("##ie_item", db._sel_idx, db._filtered_labels)
            if ic then db._sel_idx = iv end
            imgui.spacing()

            local sel = db._filtered[db._sel_idx]
            if sel then
                imgui.text_colored("Selected: " .. sel.name, CLR.ON)
                if sel.caption and sel.caption ~= "" then
                    imgui.text_colored(sel.caption, CLR.MUTED)
                end
                imgui.spacing()

                db._qty = db._qty or 1
                if sel.base_cap > 1 then
                    imgui.set_next_item_width(scaled(120))
                    local qc, qv = imgui.slider_int("Qty##ie_qty", db._qty, 1, sel.base_cap)
                    if qc then db._qty = qv end
                    imgui.same_line()
                end
                if imgui.button("  Add  ##ie_add") then
                    if T.item_spawn_add then pcall(T.item_spawn_add, sel, db._qty or 1) end
                end
                if sel.base_cap > 1 then
                    imgui.same_line()
                    if imgui.button("  Max  ##ie_max") then
                        if T.item_spawn_add then pcall(T.item_spawn_add, sel, nil) end
                    end
                end
            else
                imgui.text_colored("No items match filter", CLR.MUTED)
            end
        end
    else
        imgui.text_colored("Item spawner module not loaded", CLR.MUTED)
    end
end

-- == UI - Saves ==

local function find_save_slot(cat, off)
    for _, s in ipairs(R.save_slots) do
        if s.cat == cat and s.off == off then return s end
    end
    return nil
end

local function slot_name(s)
    return s.display or s.off
end

local function save_slot_preview(s)
    if not s then return "(empty)", CLR.MUTED end
    local icon = s.auto_save and "[A]" or "[M]"
    local label = icon .. " Slot " .. slot_name(s)
    if s.empty then return label .. "  (empty)", CLR.MUTED end
    if s.difficulty and s.difficulty ~= "?" and s.difficulty ~= "" then label = label .. "  |  " .. s.difficulty end
    if s.ng_plus then label = label .. "  [NG+]" end
    if s.objective and s.objective ~= "" then label = label .. "  -  " .. s.objective end
    return label, 0xFF44FF88
end

local function ui_saves()
    if not R._saves_auto_refreshed then
        R._saves_auto_refreshed = true
        pcall(T.refresh_saves)
    end
    if feature("unlimited_saves") then
        tog("Unlimited Saves", "unlimited_saves", nil, nil, IS_RE7
            and "Saving on Madhouse does not use up a Cassette Tape"
            or "Save count never increases - unlimited manual saves")
    end
    section("Quick Actions", CLR.CAT)
    imgui.push_style_color(0, 0xFF44BB44)
    if imgui.button("  Quick Save [" .. vk_name(C.hk_save) .. "]  ") then
        T.quick_save()
    end
    imgui.pop_style_color(1)
    imgui.same_line()
    imgui.push_style_color(0, 0xFF4488DD)
    if imgui.button("  Quick Load [" .. vk_name(C.hk_load) .. "]  ") then
        T.quick_load()
    end
    imgui.pop_style_color(1)
    imgui.spacing()
    if IS_RE8 then
        imgui.text_colored("Quick Save / Quick Load use the Auto-Saved Data slot", CLR.MUTED)
    else
        local ch_qs, v_qs
        if IS_RE7 then
            ch_qs, v_qs = imgui.slider_int("Quick Save Slot##qs", C.quick_save_slot or 0, 0, 27,
                                           "Slot " .. ((C.quick_save_slot or 0) + 1))
        else
            ch_qs, v_qs = imgui.slider_int("Quick Save Slot##qs", C.quick_save_slot or 0, 0, 19)
        end
        if ch_qs then C.quick_save_slot = v_qs; pcall(cfg_save) end
        local label, col = save_slot_preview(find_save_slot(QUICK_SAVE_CAT, C.quick_save_slot or 0))
        imgui.text_colored("  " .. label, col)
        local ch_ql, v_ql
        if IS_RE7 then
            ch_ql, v_ql = imgui.slider_int("Quick Load Slot##ql", C.quick_load_slot or 0, 0, 27,
                                           "Slot " .. ((C.quick_load_slot or 0) + 1))
        else
            ch_ql, v_ql = imgui.slider_int("Quick Load Slot##ql", C.quick_load_slot or 0, 0, 19)
        end
        if ch_ql then C.quick_load_slot = v_ql; pcall(cfg_save) end
        label, col = save_slot_preview(find_save_slot(QUICK_SAVE_CAT, C.quick_load_slot or 0))
        imgui.text_colored("  " .. label, col)
    end
    section("Slot Browser", CLR.CAT)
    if imgui.button("Refresh") then T.refresh_saves() end
    imgui.same_line()
    local slot_count = #R.save_slots
    if slot_count > 0 then imgui.text_colored(slot_count .. " slots found", CLR.ON)
    else imgui.text_colored("No slots  (click Refresh)", CLR.MUTED) end
    if R.save_time then imgui.same_line(); imgui.text_colored("  last: " .. R.save_time, CLR.MUTED) end
    imgui.spacing()
    if not C.slot_bindings then C.slot_bindings = {} end
    for i, s in ipairs(R.save_slots) do
        local icon = s.auto_save and "[A]" or "[M]"
        local slot_label = icon .. " Slot " .. slot_name(s)
        if s.empty then slot_label = slot_label .. "  (empty)" end
        if s.difficulty and s.difficulty ~= "?" and s.difficulty ~= "" then slot_label = slot_label .. "  |  " .. s.difficulty end
        if s.ng_plus then slot_label = slot_label .. "  [NG+]" end
        local bind_key = s.cat .. "_" .. s.off
        local bind = C.slot_bindings[bind_key] or {}
        local bind_tags = ""
        if bind.save and bind.save > 0 then bind_tags = bind_tags .. " [S:" .. vk_name(bind.save) .. "]" end
        if bind.load and bind.load > 0 then bind_tags = bind_tags .. " [L:" .. vk_name(bind.load) .. "]" end
        slot_label = slot_label .. bind_tags
        if imgui.tree_node(slot_label .. "###sv" .. i) then
            if s.objective and s.objective ~= "" then imgui.text_colored("  Objective:", CLR.MUTED); imgui.same_line(); imgui.text(s.objective) end
            if s.datetime and s.datetime ~= "" then imgui.text_colored("  Date:", CLR.MUTED); imgui.same_line(); imgui.text(s.datetime) end
            if s.ng_plus ~= nil then imgui.text_colored("  Mode:", CLR.MUTED); imgui.same_line(); imgui.text(s.ng_plus and "New Game+" or "Standard") end
            imgui.spacing()
            if feature("save_to_slot") then
                imgui.push_style_color(0, 0xFF44BB44)
                if imgui.button("  Save  ##sv" .. i) then T.do_save(s.cat, s.off); T.refresh_saves() end
                imgui.pop_style_color(1)
                imgui.same_line()
            end
            imgui.push_style_color(0, 0xFF4488DD)
            if imgui.button("  Load  ##ld" .. i) then pcall(function() if T.init_save() then T.do_load(s.cat, s.off) end end) end
            imgui.pop_style_color(1)
            imgui.spacing()
            imgui.text_colored("Hotkeys:", CLR.MUTED)
            local is_bind_save = (T.hk_listening == "slot_save_" .. bind_key)
            local is_bind_load = (T.hk_listening == "slot_load_" .. bind_key)
            if not feature("save_to_slot") then
            elseif is_bind_save then imgui.text_colored("  Press key for SAVE... (Esc=cancel)", 0xFF44FFFF)
            else
                local sv_label = (bind.save and bind.save > 0) and ("[" .. vk_name(bind.save) .. "]##ssv_" .. i) or ("[Bind]##ssv_" .. i)
                if imgui.button(sv_label) then T.hk_listening = "slot_save_" .. bind_key end
                if bind.save and bind.save > 0 then imgui.same_line(); if imgui.button("X##xsv" .. i) then bind.save = 0; C.slot_bindings[bind_key] = bind; pcall(cfg_save) end end
                imgui.same_line(); imgui.text("Save Hotkey")
            end
            if is_bind_load then imgui.text_colored("  Press key for LOAD... (Esc=cancel)", 0xFF44FFFF)
            else
                local ld_label = (bind.load and bind.load > 0) and ("[" .. vk_name(bind.load) .. "]##sld_" .. i) or ("[Bind]##sld_" .. i)
                if imgui.button(ld_label) then T.hk_listening = "slot_load_" .. bind_key end
                if bind.load and bind.load > 0 then imgui.same_line(); if imgui.button("X##xld" .. i) then bind.load = 0; C.slot_bindings[bind_key] = bind; pcall(cfg_save) end end
                imgui.same_line(); imgui.text("Load Hotkey")
            end
            imgui.tree_pop()
        end
    end
    imgui.spacing()
    imgui.text_colored("Tip: Always backup saves before overwriting!", CLR.MUTED)
end

-- == Press-to-Bind Scanner ==

local function hk_scanner()
    if not T.hk_listening then return end
    for vk = 0x08, 0xFF do
        if vk ~= 0x01 and vk ~= 0x02 and vk ~= 0x04
           and vk ~= 0x10 and vk ~= 0x11 and vk ~= 0x12 then
            local ok, down = pcall(function() return reframework:is_key_down(vk) end)
            if ok and down then
                if vk == 0x1B then T.hk_listening = nil
                else
                    local listen_key = T.hk_listening
                    local slot_type, slot_key = listen_key:match("^slot_(save)_(.+)$")
                    if not slot_type then slot_type, slot_key = listen_key:match("^slot_(load)_(.+)$") end
                    if slot_type and slot_key then
                        if not C.slot_bindings then C.slot_bindings = {} end
                        if not C.slot_bindings[slot_key] then C.slot_bindings[slot_key] = {} end
                        C.slot_bindings[slot_key][slot_type] = vk
                    else
                        C[listen_key] = vk
                    end
                    pcall(cfg_save); T.hk_listening = nil
                end
                break
            end
        end
    end
end

-- == UI - Overlays ==

local OVERLAY_FONTS = { "Segoe UI", "Consolas", "Verdana", "Calibri", "Tahoma", "Arial" }

local function ui_enemy_panel()
    tog("Enemy HP Panel", "enemy_panel", nil, "hk_overlay", "List nearby enemies and their health on screen")
    if not C.enemy_panel then return end
    slide("Range##ep", "esp_range", 5, 200, "%.0fm")
    if feature("enemy_rank") then tog("Show Rank", "show_rank") end
    tog("Show Bars", "show_bars"); imgui.same_line(); tog("Show %", "show_pct")
    tog("Distance Color", "dist_color"); imgui.same_line(); tog("Hide Dead", "hide_dead")
    tog("Filter Full HP", "filter_full_hp")
    if imgui.tree_node("Panel Layout##ep_layout") then
        drag_int("Panel X##ep", "panel_x", 1, 0, 8000)
        drag_int("Panel Y##ep", "panel_y", 1, 0, 8000)
        drag_int("Panel Width##ep", "panel_w", 1, 200, 2000)
        slide_int("Rows##ep", "panel_rows", 1, 20)
        drag_int("Bar Width##ep", "panel_bar_w", 1, 20, 1200)
        drag_int("Bar Height##ep", "panel_bar_h", 1, 2, 60)
        imgui.tree_pop()
    end
end

local function ui_overlay_font()
    local current = 1
    for i, name in ipairs(OVERLAY_FONTS) do
        if name == (C.overlay_font or "Consolas") then current = i; break end
    end
    imgui.set_next_item_width(scaled(160))
    local changed, picked = imgui.combo("Overlay Font##ofont", current, OVERLAY_FONTS)
    if changed then C.overlay_font = OVERLAY_FONTS[picked]; pcall(cfg_save) end
end

local function ui_overlays()
    if feature("enemy_scan") then
        section("Enemies", CLR.CAT)
        ui_enemy_panel()
    end
    section("Items", CLR.CAT)
    ui_item_indicator()
    section("Display", CLR.CAT)
    tog("Active Cheats HUD", "show_hud", nil, nil, "List the active cheats in the top-right corner")
    tog("Show GUIDs", "show_guid_titles", nil, nil, "Show GUID below enemy/item/spawn labels in 3D overlay and as tree node titles")
    tog("Background Plates", "esp_bg_plates", nil, nil, "Semi-transparent dark plates behind 3D world text for readability")
    ui_overlay_font()
end

-- == UI - Settings ==

local HOTKEYS = {
    { "God Mode", "hk_god", "god_mode" },
    { "Stealth", "hk_stealth", "stealth" },
    { "Player Speed", "hk_speed", "player_speed" },
    { "NoClip", "hk_noclip", "noclip" },
    { "Set Bookmark", "hk_bookmark", "warp" },
    { "Warp to Bookmark", "hk_warp", "warp" },
    { "Toggle 1P / 3P", "hk_perspective", "perspective" },
    { "Enemy HP Panel", "hk_overlay", "enemy_scan" },
    { "Freeze Enemies", "hk_freeze", "freeze_enemies" },
    { "Game Speed", "hk_gamespeed", "game_speed" },
    { "Auto-Skip Cutscenes", "hk_skip", "skip_cutscenes" },
    { "Quick Save", "hk_save", "save_slots" },
    { "Quick Load", "hk_load", "save_slots" },
    { "Remote Storage", "hk_remote_storage", "remote_storage" },
}

local function hotkey_row(label, cfg_key)
    imgui.table_next_row()
    imgui.table_next_column()
    imgui.text(label)
    imgui.table_next_column()
    if T.hk_listening == cfg_key then
        imgui.text_colored("Press a key (Esc cancels)", 0xFF44FFFF)
        return
    end
    local vk = C[cfg_key] or 0
    if imgui.small_button((vk > 0 and vk_name(vk) or "Bind") .. "##" .. cfg_key) then T.hk_listening = cfg_key end
    imgui.table_next_column()
    if vk > 0 and imgui.small_button("Clear##" .. cfg_key) then
        C[cfg_key] = 0
        pcall(cfg_save)
    end
end

local function hotkey_rows()
    imgui.table_setup_column("Action", 0, 1, 0)
    imgui.table_setup_column("Key", 16, scaled(190), 0)
    imgui.table_setup_column("", 16, scaled(60), 0)
    for _, row in ipairs(HOTKEYS) do
        if feature(row[3]) then hotkey_row(row[1], row[2]) end
    end
end

local function ui_hotkeys()
    if not imgui.begin_table("trainer_hotkeys", 3, 0, Vector2f.new(0, 0), 0) then return end
    pcall(hotkey_rows)
    imgui.end_table()
end

local function ui_settings()
    section("Hotkeys", CLR.CAT)
    ui_hotkeys()

    section("Interface", CLR.CAT)
    tog("UI DPI Scaling", "ui_dpi_scale", nil, nil, "Scale widget widths and indents based on font size (disable if layout breaks)")

    section("System", CLR.CAT)
    imgui.text(("Hooks: %s  |  Draw: %s  |  D2D: %s"):format(
        R.hooks_ok and "OK" or "pending", T.has_draw and "OK" or "N/A", T.has_d2d and "OK" or "N/A"))
    if imgui.button("Save Settings") then
        pcall(cfg_save)
        if T.cfg_last_save_err then toast("JSON save failed: " .. T.cfg_last_save_err, 0xFFFF9944)
        else toast("Settings saved", 0xFF44FF88) end
    end
    imgui.same_line()
    if imgui.button("Load Settings") then
        if json then
            local ok, d = pcall(json.load_file, T.CFG)
            if ok and type(d) == "table" then
                for _, k in ipairs(T.PERSIST_KEYS) do if d[k] ~= nil and type(d[k]) == type(C[k]) then C[k] = d[k] end end
                toast("Settings loaded", 0xFF44FF88)
            else toast("No saved settings found", 0xFFFF6666) end
        else toast("json module not available", 0xFFFF6666) end
    end
    if T.cfg_last_save_err then imgui.text_colored("Last save error: " .. T.cfg_last_save_err, 0xFFFF6666) end
end

-- == UI - Dev (Debug Player + Coordinate Logger) ==

local DEV_POS_FILE = "biorand_trainer/dev_positions.json"
local dev_positions = {}
local dev_loaded = false

local function dev_load_positions()
    if not json then return end
    local ok, d = pcall(json.load_file, DEV_POS_FILE)
    if ok and type(d) == "table" and type(d.positions) == "table" then dev_positions = d.positions
    else dev_positions = {} end
    dev_loaded = true
end

local function dev_save_positions()
    if not json then return end
    pcall(json.dump_file, DEV_POS_FILE, { positions = dev_positions })
end

local function ui_object_editor()
    imgui.spacing(); imgui.separator(); imgui.spacing()
    imgui.text_colored("Selected Object Editor", CLR.HEAD); imgui.spacing()
    
    local selected = nil
    pcall(function()
        local oe = reframework:get_object_explorer()
        if oe then
            local get_m = oe:get_type_definition():get_method("get_LastSelectedObject") or oe:get_type_definition():get_method("get_SelectedObject")
            if get_m then selected = get_m:call(oe) end
        end
    end)
    
    if selected then
        local valid_go = false
        pcall(function()
            if sdk.is_managed_object(selected) and selected:get_type_definition():is_a("via.GameObject") then
                valid_go = true
            elseif sdk.is_managed_object(selected) and selected:get_type_definition():is_a("via.Transform") then
                selected = selected:call("get_GameObject")
                if selected then valid_go = true end
            elseif sdk.is_managed_object(selected) and selected:get_type_definition():is_a("via.behavior.Behavior") then
                selected = selected:call("get_GameObject")
                if selected then valid_go = true end
            end
        end)
        
        if valid_go then
            local name = "?"
            pcall(function() name = selected:call("get_Name") or "?" end)
            imgui.text_colored("Target: " .. name, 0xFF88DDFF)
            
            local xf = nil
            pcall(function() xf = selected:call("get_Transform") end)
            if xf then
                local px, py, pz = 0, 0, 0
                local p = nil
                pcall(function()
                    p = xf:call("get_Position")
                    if p then px, py, pz = p.x, p.y, p.z end
                end)
                
                if p then
                    local cx, vx = imgui.drag_float("X##sel_x", px, 0.05, -99999, 99999, "%.3f")
                    local cy, vy = imgui.drag_float("Y##sel_y", py, 0.05, -99999, 99999, "%.3f")
                    local cz, vz = imgui.drag_float("Z##sel_z", pz, 0.05, -99999, 99999, "%.3f")
                    
                    if cx or cy or cz then
                        local nx = cx and vx or px
                        local ny = cy and vy or py
                        local nz = cz and vz or pz
                        pcall(function()
                            local m_set = sdk.find_type_definition("via.Transform"):get_method("set_Position")
                            if m_set then m_set:call(xf, Vector3f.new(nx, ny, nz)) else xf:set_Position(Vector3f.new(nx, ny, nz), true) end
                        end)
                    end
                else
                    imgui.text_colored("(Cannot read position)", CLR.MUTED)
                end
            else
                imgui.text_colored("(No Transform)", CLR.MUTED)
            end
        else
            imgui.text_colored("Selected object is not a GameObject", CLR.MUTED)
            imgui.text("Type: " .. (selected:get_type_definition() and selected:get_type_definition():get_full_name() or "Unknown"))
        end
    else
        imgui.text_colored("No object selected.", CLR.MUTED)
        imgui.text("To use this, select any GameObject or Transform in the original REFramework Object Explorer window.")
    end
end

local function ui_dev()
    if not dev_loaded then dev_load_positions() end
    tog("Dev Overlay", "show_dev_overlay", nil, nil, "Show debug info overlay at top-left of screen")

    if imgui.tree_node("Spawn Points") then
        R.spawn_ui_open = true
        tog("Show Spawns", "show_spawns", nil, nil, "Show enemy spawn markers in 3D world")
        if C.show_spawns then
            local SPAWN_STYLES = {"1: Cylinder", "2: Diamond", "3: Beacon", "4: Minimal"}
            local style_ch, style_v = imgui.combo("Spawn Style", C.spawn_style or 1, SPAWN_STYLES)
            if style_ch then C.spawn_style = style_v; pcall(cfg_save) end
            local changed_range, new_range = imgui.slider_int("Spawn Range", C.spawn_range or 100, 10, 500, "%dm")
            if changed_range then C.spawn_range = new_range; pcall(cfg_save) end
            if imgui.button("Rescan Spawns") then
                if T.scan_spawn_points then pcall(T.scan_spawn_points) end
                toast("Rescanned spawn points", 0xFFFFCC44)
            end
            local spawns = R.spawn_cache or {}
            imgui.spacing()
            imgui.text_colored("Spawn Points (" .. #spawns .. " found)", CLR.HEAD)
            if #spawns > 0 then
                local pp = ppos()
                local sorted = {}
                for i, sp in ipairs(spawns) do sorted[i] = sp end
                if pp then
                    table.sort(sorted, function(a, b)
                        local da = math.sqrt((a.x-pp.x)^2 + (a.y-pp.y)^2 + (a.z-pp.z)^2)
                        local db = math.sqrt((b.x-pp.x)^2 + (b.y-pp.y)^2 + (b.z-pp.z)^2)
                        return da < db
                    end)
                end
                for sp_i, sp in ipairs(sorted) do
                    local dist = pp and dist3(sp, pp) or 0
                    local short = (sp.name or "Spawn"):match("cp_(%w+)SpawnParam") or (sp.name or ""):match("cp_(%w+)") or sp.name or "Spawn"
                    local header
                    if C.show_guid_titles and sp.guid then
                        header = string.format("%s  (%.0fm)###sp_%d", sp.guid, dist, sp_i)
                    else
                        header = string.format("%s  (%.0fm)###sp_%d", short, dist, sp_i)
                    end
                    if imgui.tree_node(header) then
                        imgui.text(("Name:     %s"):format(sp.name or "N/A"))
                        imgui.text(("Type:     %s"):format(sp.type or "N/A"))
                        imgui.text(("Position: %.3f, %.3f, %.3f"):format(sp.x, sp.y, sp.z))
                        imgui.text(("Distance: %.1fm"):format(dist))
                        if sp.spawn_id then imgui.text(("SpawnID:  %s"):format(sp.spawn_id)); imgui.same_line()
                            if imgui.button("Copy##sid_" .. sp_i) then toast("SpawnID: " .. sp.spawn_id, 0xFF44FF88) end end
                        if sp.guid then imgui.text(("GUID:     %s"):format(sp.guid)); imgui.same_line()
                            if imgui.button("Copy##guid_" .. sp_i) then pcall(function() imgui.set_clipboard(sp.guid) end); toast("GUID: " .. sp.guid, 0xFF44FF88) end end
                        if sp.go_addr then imgui.text(("Path:     %s"):format(sp.go_addr)); imgui.same_line()
                            if imgui.button("Copy##path_" .. sp_i) then pcall(function() imgui.set_clipboard(sp.go_addr) end); toast("Path: " .. sp.go_addr, 0xFF44FF88) end end
                        if imgui.button("Copy Position##pos_" .. sp_i) then
                            local pos_str = string.format("%.3f, %.3f, %.3f", sp.x, sp.y, sp.z)
                            toast("Pos: " .. pos_str, 0xFF44FF88)
                        end
                        imgui.tree_pop()
                    end
                end
            else imgui.text_colored("No spawn points found. Try Rescan.", CLR.MUTED) end
        end
        imgui.tree_pop()
    else R.spawn_ui_open = false end


    imgui.spacing(); imgui.separator(); imgui.spacing()
    imgui.text_colored("Debug Player", CLR.HEAD); imgui.spacing()
    local pos = ppos()
    local rot = R.dev_rotation
    local area = R.area_name or ""
    if T.dev_scan_rotation then pcall(T.dev_scan_rotation) end
    if pos then imgui.text(("Position:  %.3f,  %.3f,  %.3f"):format(pos.x, pos.y, pos.z))
    else imgui.text_colored("Position:  N/A (no player)", CLR.MUTED) end
    if rot then imgui.text(("Rotation:  %.1f,  %.1f,  %.1f"):format(rot.x, rot.y, rot.z))
    else imgui.text_colored("Rotation:  N/A", CLR.MUTED) end
    if area ~= "" then imgui.text("Area:      " .. area) end
    imgui.spacing()
    imgui.push_style_color(0, 0xFF44BB44)
    if imgui.button("  Save Position  ") then
        if pos then
            local entry = {
                x = math.floor(pos.x * 1000 + 0.5) / 1000, y = math.floor(pos.y * 1000 + 0.5) / 1000, z = math.floor(pos.z * 1000 + 0.5) / 1000,
                pitch = rot and math.floor(rot.x * 10 + 0.5) / 10 or 0, yaw = rot and math.floor(rot.y * 10 + 0.5) / 10 or 0, roll = rot and math.floor(rot.z * 10 + 0.5) / 10 or 0,
                area = area ~= "" and area or nil, time = os.date("%Y-%m-%d %H:%M:%S"),
            }
            dev_positions[#dev_positions + 1] = entry; dev_save_positions()
            toast(("Saved (%.1f, %.1f, %.1f)"):format(pos.x, pos.y, pos.z), 0xFF44FF88)
        else toast("No player - cannot save position", 0xFFFF6666) end
    end
    imgui.pop_style_color(1)
    imgui.same_line(); imgui.text_colored(("%d saved"):format(#dev_positions), CLR.MUTED)
    imgui.same_line()
    if #dev_positions > 0 then
        imgui.push_style_color(0, 0xFFFF6666)
        if imgui.button("Clear All") then dev_positions = {}; dev_save_positions(); toast("Cleared all saved positions", 0xFFFF6666) end
        imgui.pop_style_color(1)
    end
    imgui.same_line()
    if imgui.button("Reload") then dev_load_positions(); toast("Reloaded positions from file", 0xFF88DDFF) end

    if #dev_positions > 0 then
        imgui.spacing(); imgui.separator(); imgui.spacing()
        imgui.text_colored("Saved Positions", CLR.HEAD); imgui.spacing()
        local to_remove = nil
        for i, e in ipairs(dev_positions) do
            if i > 50 then imgui.text_colored("...", CLR.MUTED); break end
            local label = ("#%d"):format(i)
            if e.area and e.area ~= "" then label = label .. "  " .. e.area
            elseif e.scene and e.scene ~= "" then label = label .. "  " .. e.scene end
            label = label .. ("###devpos%d"):format(i)
            if imgui.tree_node(label) then
                imgui.text(("  Pos:   %.3f,  %.3f,  %.3f"):format(e.x or 0, e.y or 0, e.z or 0))
                imgui.text(("  Rot:   %.1f,  %.1f,  %.1f"):format(e.pitch or 0, e.yaw or 0, e.roll or 0))
                if e.scene then imgui.text(("  Scene: %s"):format(e.scene)) end
                if e.area then imgui.text(("  Area:  %s"):format(e.area)) end
                if e.time then imgui.text_colored(("  Saved: %s"):format(e.time), CLR.MUTED) end
                imgui.spacing()
                imgui.push_style_color(0, 0xFF4488DD)
                if imgui.button(("Warp##dw%d"):format(i)) then
                    if T.warp_player(e.x or 0, e.y or 0, e.z or 0) then toast(("Warped to #%d"):format(i), 0xFF88DDFF) end
                end
                imgui.pop_style_color(1)
                imgui.same_line()
                imgui.push_style_color(0, 0xFFFF6666)
                if imgui.button(("Delete##dd%d"):format(i)) then to_remove = i end
                imgui.pop_style_color(1)
                imgui.tree_pop()
            end
        end
    if to_remove then table.remove(dev_positions, to_remove); dev_save_positions(); toast(("Removed position #%d"):format(to_remove), 0xFFFF6666) end
    end

    if feature("object_editor") then ui_object_editor() end
end

-- == UI - Tools (Item Spawner, Perspective, Costume, Difficulty) ==

local ui_cache = {}

local function cached(name, seconds, produce)
    local entry = ui_cache[name]
    local now = os.clock()
    if not entry or now - entry.at >= seconds then
        entry = { at = now, value = produce() }
        ui_cache[name] = entry
    end
    return entry.value
end

local function world_difficulty()
    do
        section("Difficulty Modifier", CLR.CAT)
        imgui.indent(scaled(6))
        if T._diff_state then
            local ds = T._diff_state
            cached("difficulty", 2, T.difficulty_refresh)
            if not ds.scanned or #ds.rows == 0 then
                imgui.text_colored("Scanning difficulties...", CLR.MUTED)
                local now = os.clock()
                if T.difficulty_scan and (not ds._last_try or now - ds._last_try > 2) then
                    ds._last_try = now
                    pcall(T.difficulty_scan)
                end
            else
                local ch, v = imgui.checkbox("Overwrite Difficulty##diff_overwrite", C.difficulty_overwrite == true)
                if ch then
                    C.difficulty_overwrite = v
                    pcall(cfg_save)
                end
                imgui.spacing()
                if ds.current then
                    imgui.text_colored("Current: " .. ds.current, CLR.ON)
                    imgui.spacing()
                end
                for _, row in ipairs(ds.rows) do
                    local is_current = ds.current and ds.current:find(row.key, 1, true)
                    if is_current then
                        imgui.push_style_color(21, 0xFF2A2A3A)
                        imgui.push_style_color(22, 0xFF33334A)
                        imgui.push_style_color(0, 0xFF777788)
                        if imgui.button("  " .. row.name .. " (current)  ##diff_" .. row.key) then end
                        imgui.pop_style_color(3)
                    else
                        imgui.push_style_color(21, 0xFF333355)
                        imgui.push_style_color(22, 0xFF444477)
                        imgui.push_style_color(0, 0xFFBBBBDD)
                        if imgui.button("  " .. row.name .. "  ##diff_" .. row.key) then
                            if T.difficulty_apply then pcall(T.difficulty_apply, row) end
                        end
                        imgui.pop_style_color(3)
                    end
                    imgui.same_line()
                end
                imgui.text("")
            end
        else
            imgui.text_colored("Difficulty module not loaded", CLR.MUTED)
        end
        imgui.unindent(scaled(6))
        imgui.spacing()
    end
end

local function world_game_speed()
    section("Game Speed", CLR.CAT)
    tog("Game Speed", "game_speed_on", T.game_speed_revert, "hk_gamespeed")
    if C.game_speed_on then
        local ch, v = imgui.slider_float("Speed##gs", C.game_speed, 0.05, 5.0, "%.2fx")
        if ch then C.game_speed = v; pcall(cfg_save) end
        if imgui.button("0.25x") then C.game_speed = 0.25; pcall(cfg_save) end; imgui.same_line()
        if imgui.button("0.5x") then C.game_speed = 0.5; pcall(cfg_save) end; imgui.same_line()
        if imgui.button("1x") then C.game_speed = 1.0; pcall(cfg_save) end; imgui.same_line()
        if imgui.button("2x") then C.game_speed = 2.0; pcall(cfg_save) end; imgui.same_line()
        if imgui.button("3x") then C.game_speed = 3.0; pcall(cfg_save) end
    end
end

local function world_clear_points()
    section("Clear Points (CP)", CLR.CAT)
    imgui.set_next_item_width(scaled(200))
    local cp_ch, cp_v = imgui.drag_int("##cp_value", C.cp_value, 1000, 0, 99999999, "%d CP")
    if cp_ch then C.cp_value = cp_v; pcall(cfg_save) end
    imgui.same_line()
    if imgui.button("Apply CP##btn_apply_cp") then
        if T.apply_cp then pcall(T.apply_cp) end
    end
    if imgui.is_item_hovered() then imgui.set_tooltip("Set your Clear Points to the specified value") end
end

local function world_playtime()
    section("Playtime Modifier", CLR.CAT)
    tog("Freeze Playtime", "playtime_freeze", nil, nil, "Lock elapsed time at the configured value each frame")
    local pt_ch_h, pt_h = imgui.slider_int("Hours##pt_h", C.playtime_hours, 0, 99)
    if pt_ch_h then C.playtime_hours = pt_h; pcall(cfg_save) end
    local pt_ch_m, pt_m = imgui.slider_int("Minutes##pt_m", C.playtime_minutes, 0, 59)
    if pt_ch_m then C.playtime_minutes = pt_m; pcall(cfg_save) end
    local pt_ch_s, pt_s = imgui.slider_int("Seconds##pt_s", C.playtime_seconds, 0, 59)
    if pt_ch_s then C.playtime_seconds = pt_s; pcall(cfg_save) end
    local pt_total = C.playtime_hours * 3600 + C.playtime_minutes * 60 + C.playtime_seconds
    imgui.text_colored("  Target: " .. (T.format_time and T.format_time(pt_total) or "--:--:--"), CLR.ON)
    if imgui.button("Apply Playtime##btn_apply_pt") then
        if T.apply_playtime then pcall(T.apply_playtime) end
    end
    if imgui.is_item_hovered() then imgui.set_tooltip("Set the game clock to the configured time now") end
    if T.get_game_timers then
        local timers = cached("timers", 0.5, T.get_game_timers)
        if #timers > 0 then
            imgui.spacing()
            imgui.text_colored("  Live Timers:", CLR.MUTED)
            for _, t in ipairs(timers) do
                if t.index <= 2 then
                    imgui.text_colored(string.format("    [%d] %s: %s", t.index, t.name,
                        T.format_time and T.format_time(t.elapsed_secs) or "?"), CLR.ON)
                end
            end
        end
    end
end

local function world_camera()
    section("Camera Pan / Offset", CLR.CAT)
    tog("Enable Camera Pan", "camera_pan_enabled", function() if T.cam_apply then pcall(T.cam_apply) end end,
        nil, "Apply custom pan/offset to third-person camera")
    if C.camera_pan_enabled then
        local cam_ch_x, cam_x = imgui.drag_float("Pan X##cam_px", C.camera_pan_x, 0.01, -3.0, 3.0, "%.2f")
        if cam_ch_x then C.camera_pan_x = cam_x; if T.cam_apply then pcall(T.cam_apply) end; pcall(cfg_save) end
        local cam_ch_y, cam_y = imgui.drag_float("Pan Y##cam_py", C.camera_pan_y, 0.01, -3.0, 3.0, "%.2f")
        if cam_ch_y then C.camera_pan_y = cam_y; if T.cam_apply then pcall(T.cam_apply) end; pcall(cfg_save) end
        local cam_ch_z, cam_z = imgui.drag_float("Offset Z##cam_oz", C.camera_offset_z, 0.01, -3.0, 3.0, "%.2f")
        if cam_ch_z then C.camera_offset_z = cam_z; if T.cam_apply then pcall(T.cam_apply) end; pcall(cfg_save) end
        if imgui.button("Reset Pan/Offset##cam_reset") then
            if T.cam_reset then pcall(T.cam_reset) end; pcall(cfg_save)
        end
        if T._cam_state and T._cam_state.native_offset then
            local nat = T._cam_state.native_offset
            imgui.text_colored(string.format("  Native: X %.3f  Y %.3f  Z %.3f", nat.x, nat.y, nat.z), CLR.MUTED)
        elseif C.camera_pan_enabled then
            imgui.text_colored("  Waiting for TPS camera init... move in third person", CLR.MUTED)
        end
    end
end

local function world_bonus()
    section("Unlocks & Bonus", CLR.CAT)
    if imgui.button("Unlock All Special Content##btn_unlock") then R._do_unlock = true end
    imgui.same_line()
    imgui.push_style_color(21, 0xFF4444FF)
    imgui.push_style_color(22, 0xFF6666FF)
    imgui.push_style_color(23, 0xFF8888FF)
    if imgui.button("Reset All##btn_rbns") then R._do_reset_bonus = true end
    imgui.pop_style_color(3)

    local function bonus_set_all(unlock)
        local ok, err = pcall(function()
            local total = 0
            local exshop = mgr("app.EXShopManager")
            if exshop then local dic = exshop:get_field("_ItemDataDic")
                if dic then local inner = dic:get_field("_Dict"); if inner then
                    local entries = inner:get_field("_entries"); local count = inner:get_field("_count") or 0
                    if entries then for i = 0, count - 1 do pcall(function()
                        local e = entries:get_element(i)
                        if not e or not e.hashCode or e.hashCode < 0 then return end
                        local v = e.value; if not v then return end
                        local actual = v:get_field("_Value"); if not actual then return end
                        pcall(actual.set_field, actual, "_PurchaseUnlocked", unlock)
                        pcall(actual.set_field, actual, "_AcquisitionUnlocked", unlock)
                        pcall(actual.set_field, actual, "_Received", unlock)
                        total = total + 1
                    end) end end
                end end
            end
            local bonus = mgr("app.BonusManager")
            if bonus then local cdc = bonus:get_field("_ContentsContextDic")
                if cdc then local inner = cdc:get_field("_Dict"); if inner then
                    local entries = inner:get_field("_entries"); local count = inner:get_field("_count") or 0
                    if entries then for i = 0, count - 1 do pcall(function()
                        local e = entries:get_element(i)
                        if not e or not e.hashCode or e.hashCode < 0 then return end
                        local v = e.value; if not v then return end
                        local actual = v:get_field("_Value"); if not actual then return end
                        pcall(actual.set_field, actual, "_Completed", unlock)
                        pcall(actual.set_field, actual, "_Unlocked", unlock)
                        total = total + 1
                    end) end end
                end end
                if unlock then
                    pcall(function() bonus:call("tryUnlockContentsList") end)
                    for i = 0, 50 do pcall(function() bonus:call("tryUnlockSpecialContent", i) end) end
                end
            end
            if unlock then
                toast("Unlocked " .. total .. " items", 0xFF44FF88)
            else
                toast("Reset " .. total .. " items to locked", 0xFFFF6666)
            end
        end)
        if not ok then toast("Error: " .. tostring(err), 0xFFFF6666) end
    end

    if R._do_unlock then R._do_unlock = nil; bonus_set_all(true) end
    if R._do_challenges then
        R._do_challenges = nil
        if T.unlock_challenges then pcall(T.unlock_challenges, 1) else toast("Challenges module not loaded", 0xFFFF6666) end
    end
    if R._do_reset_bonus then R._do_reset_bonus = nil; bonus_set_all(false) end
    if R._do_reset_chal then
        R._do_reset_chal = nil
        if T.unlock_challenges then pcall(T.unlock_challenges, 2) else toast("Challenges module not loaded", 0xFFFF6666) end
    end
end

local function world_re8_unlock_all()
    section("Unlock Everything", CLR.CAT)
    imgui.push_style_color(21, 0xFF2E8B57)
    if imgui.button("Unlock Everything##btn_re8_unlock_all") then
        if T.re8_unlock_all then pcall(T.re8_unlock_all) else toast("Unlock module not loaded", 0xFFFF6666) end
    end
    imgui.pop_style_color(1)
    if imgui.is_item_hovered() then
        imgui.set_tooltip("Village of Shadows, every Extra Content Shop item (Special Weapons included)\n"
            .. "and every Mercenaries stage at rank SSS. Use it on the title screen; the\n"
            .. "Mercenaries part is applied and saved while The Mercenaries is open.")
    end
end

local function world_challenges()
    section("Challenges", CLR.CAT)
    if T.get_challenges_info then
        local ci = cached("challenges", 1.0, T.get_challenges_info)
        if ci.total > 0 then
            imgui.text_colored(string.format("  Total: %d  |  Done: %d  |  Active: %d",
                ci.total, ci.done, ci.active), CLR.ON)
            imgui.spacing()
            imgui.push_style_color(0, 0xFF44FF88)
            if imgui.button("Complete All##chal_all") then pcall(T.unlock_challenges, 1) end
            imgui.pop_style_color(1)
            imgui.same_line()
            imgui.push_style_color(0, 0xFFFF8844)
            if imgui.button("Reset All##chal_wipe") then pcall(T.unlock_challenges, 2) end
            imgui.pop_style_color(1)
            imgui.spacing()
            if imgui.tree_node("Individual Challenges##chal_list") then
                for _, e in ipairs(ci.entries) do
                    local status_text = e.completed and "[DONE]" or (e.progress > 0 and string.format("[%d]", e.progress) or "[-]")
                    local status_color = e.completed and CLR.ON or (e.progress > 0 and 0xFFFFAA44 or CLR.MUTED)
                    imgui.text_colored(status_text .. " " .. e.name, status_color)
                    imgui.same_line()
                    if imgui.button((e.completed and "Revert" or "Finish") .. "##ch" .. e.index) then
                        pcall(T.unlock_challenges, 3, e.index)
                    end
                end
                imgui.tree_pop()
            end
        else
            imgui.text_colored("  No challenges found (load a game first)", CLR.MUTED)
        end
    else
        imgui.text_colored("  Challenges module not loaded", CLR.MUTED)
    end
end

local function restore_film_grain()
    pcall(T.set_film_grain, true)
end

local function world_game_options()
    section("Game Options", CLR.CAT)
    if feature("map_reveal") then
        if IS_RE7 then
            tog("Reveal Full Map", "map_reveal", nil, nil, "Open every room of the map without picking the maps up")
        else
            tog("Show All Items on Map", "map_reveal", nil, nil, "Reveal all undiscovered items on map")
        end
    end
    if feature("highlight_items") then
        if IS_RE7 then
            tog("Highlight Items", "highlight_items", nil, nil, "Keep the Psychostimulant item markers on")
        else
            tog("Highlight Items & Interactables", "highlight_items", nil, nil, "Show interact icons at any distance")
        end
    end
    if feature("film_grain") then
        tog("Disable Film Grain", "disable_film_grain", restore_film_grain, nil, "Remove the film grain post-processing effect")
    end
    if feature("skip_cutscenes") then
        tog("Auto-Skip Cutscenes", "skip_cutscenes", T.cutscene_release, "hk_skip",
            "Jumps cutscenes to their end and cancels story movies.\nLoops that wait for input and pause screens are left alone.\nA seed with Skip Cutscenes does this itself")
        if C.skip_cutscenes and R.cutscene_fast_forward then
            imgui.same_line()
            imgui.text_colored("fast-forwarding", CLR.ON)
        end
    end
end

local function ui_world()
    if feature("game_speed") then world_game_speed() end
    if feature("difficulty") then world_difficulty() end
    if feature("map_reveal") or feature("highlight_items") or feature("film_grain") or feature("skip_cutscenes") then
        world_game_options()
    end
    if feature("clear_points") then world_clear_points() end
    if feature("playtime") then world_playtime() end
    if feature("camera_pan") then world_camera() end
    if feature("bonus_unlocks") then world_bonus() end
    if feature("re8_unlock_all") then world_re8_unlock_all() end
    if feature("challenges") then world_challenges() end
end

-- == Export ==

T.ui_player = ui_player
T.ui_combat = ui_combat
T.ui_inventory = ui_inventory
T.ui_overlays = ui_overlays
T.ui_saves = ui_saves
T.ui_settings = ui_settings
T.ui_world = ui_world
T.ui_dev = ui_dev
T.hk_scanner = hk_scanner
end

-- == FRAME LOOP ==

function T.refresh_screen_size()
    local view = sdk.call_native_func(_sm_singleton, _sm_td, "get_MainView")
    if not view then return end
    local w = view:call("get_WindowWidth")
    local h = view:call("get_WindowHeight")
    if w and w > 0 then R.screen_w = w end
    if h and h > 0 then R.screen_h = h end
end

function T.lock_player_hp()
    if is_supported("set_player_hp") then
        BACKEND.set_player_hp(C.hp_lock_val)
    elseif IS_RE9 then
        local h = php()
        if h then h:call("set_CurrentHitPoint", C.hp_lock_val) end
    end
end

function T.set_film_grain(enabled)
    if is_supported("set_film_grain") then return BACKEND.set_film_grain(enabled) end
    local rm = mgr("app.RenderingManager")
    if rm and rm:call("get__IsFilmGrainCustomFilterEnable") ~= enabled then
        rm:call("set__IsFilmGrainCustomFilterEnable", enabled)
    end
end

function T.refresh_rank_data()
    R.rank_data = fetch_rank_data()
end

re.on_frame(function()
    R.tick = R.tick + 1
    local tick = R.tick
    if not R.hooks_ok and T.install_hooks then pcall(T.install_hooks) end
    if T.re8_unlock_tick and tick % 30 == 0 then pcall(T.re8_unlock_tick) end
    if not T.update_game_active() then return end

    if tick % 60 == 1 then pcall(T.refresh_screen_size) end
    if tick % 120 == 0 then pcall(cfg_flush) end
    if IS_RE8 and tick % 300 == 1 then RE8.expire_enemy_cores() end

    if C.god_mode and T.god_on then pcall(T.god_on) end
    if C.hp_lock then pcall(T.lock_player_hp) end
    if tick % 4 == 0 and (C.inf_ammo or C.inf_melee or C.inf_durability) and T.arsenal_tick then pcall(T.arsenal_tick) end
    if (C.game_speed_on or R.game_speed_applied) and tick % 15 == 0 then pcall(T.game_speed_tick) end
    if (C.skip_cutscenes or R.cutscene_fast_forward) and is_supported("cutscene_tick") then pcall(BACKEND.cutscene_tick) end

    local enemy_list_shown = tick - (R.enemy_list_shown_tick or -1000) < 60
    local spawn_markers_shown = IS_RE7 and C.show_spawns
    local tracks_enemies = C.motion_freeze or C.enemy_panel or C.ohk or enemy_list_shown or spawn_markers_shown
    if not tracks_enemies then
        if #R.enemies > 0 then R.enemies = {} end
    elseif tick % 30 == 0 then
        local scanned, found = pcall(scan_enemies)
        if scanned then R.enemies = found end
        if C.enemy_panel and (C.show_rank or C.show_da) and T.feature("enemy_rank") then pcall(T.refresh_rank_data) end
    elseif tick % 2 == 0 and #R.enemies > 0 and (C.enemy_panel or enemy_list_shown or spawn_markers_shown) then
        pcall(update_enemy_positions)
    end
    if (C.motion_freeze or R.freeze_active) and tick % 10 == 0 then pcall(T.freeze_enemies) end
    if (C.stealth or R.stealth_applied) and tick % 10 == 0 and T.stealth_tick then pcall(T.stealth_tick) end
    if C.ohk and T.ohk_tick then pcall(T.ohk_tick) end
    if C.enemy_speed_on and tick % 15 == 0 and not IS_RE7 then pcall(T.enemy_speed_tick) end

    if C.disable_film_grain and tick % 60 == 0 then pcall(T.set_film_grain, false) end
    if tick % 30 == 15 and is_supported("world_tick") then pcall(BACKEND.world_tick) end
    if C.show_area and tick % 120 == 0 and T.scan_area_name then pcall(T.scan_area_name) end
    if C.show_items then
        if T.scan_indicator_items then pcall(T.scan_indicator_items) end
        if T.render_item_indicators then pcall(T.render_item_indicators) end
    end
    if C.show_damage then
        if T.install_dmg_hooks then pcall(T.install_dmg_hooks) end
        if T.dmg_flush_coalesce then pcall(T.dmg_flush_coalesce) end
        if not T.has_d2d and T.has_draw and T.render_damage_numbers then pcall(T.render_damage_numbers, false) end
    end

    if T.noclip_tick then pcall(T.noclip_tick) end
    if C.freeze_x or C.freeze_y or C.freeze_z then
        if T.pos_freeze then pcall(T.pos_freeze) end
    elseif R.frozen_pos then
        R.frozen_pos = nil
    end
    if T.hotkeys then pcall(T.hotkeys) end
    if C.playtime_freeze and T.freeze_playtime_tick then pcall(T.freeze_playtime_tick) end
    if R._load_pending and T.load_scene_jump_tick then pcall(T.load_scene_jump_tick) end
    if T.save_op_tick then pcall(T.save_op_tick) end
    if T.process_jump_continuation then pcall(T.process_jump_continuation) end
    if tick % 120 == 10 and T.scan_chapter and (C.show_dev_overlay or not IS_RE8) then pcall(T.scan_chapter) end
    if not T.has_d2d and T.has_draw and T.draw_enemy_panel then pcall(T.draw_enemy_panel) end
end)

-- == CLEANUP ==

re.on_script_reset(function()
    if C.god_mode and T.god_off then pcall(T.god_off) end
    if (C.inf_ammo or C.inf_melee) and T.arsenal_off then pcall(T.arsenal_off) end
    if T.game_speed_revert then pcall(T.game_speed_revert) end
    if T.reset_speed then pcall(T.reset_speed) end
    if C.noclip and T.noclip_off then pcall(T.noclip_off) end
    C.motion_freeze = false
    if T.freeze_enemies then pcall(T.freeze_enemies) end
    if C.ohk and T.ohk_off then pcall(T.ohk_off) end
    if C.disable_film_grain then pcall(T.set_film_grain, true) end
    if is_supported("world_restore") then pcall(BACKEND.world_restore) end
    pcall(T.cutscene_release)
end)

re.on_config_save(cfg_save)

if re.on_pre_application_quit then
    re.on_pre_application_quit(function()
        R.in_game = false
        pcall(T.clear_game_refs)
    end)
end

-- == MAIN UI - Floating Window + Tab Bar ==

do
    local trainer_visible = true

    local TABS = {
        { name = "Player",    draw = "ui_player" },
        { name = "Combat",    draw = "ui_combat" },
        { name = "Inventory", draw = "ui_inventory" },
        { name = "Overlays",  draw = "ui_overlays" },
        { name = "Saves",     draw = "ui_saves", requires = "save_slots" },
        { name = "World",     draw = "ui_world" },
        { name = "Settings",  draw = "ui_settings" },
        { name = "Dev",       draw = "ui_dev" },
    }

    local CHEATS = {
        "god_mode", "hp_lock", "stealth", "ohk", "no_recoil", "no_sway", "inf_ammo", "inf_melee", "inf_durability",
        "inf_grenades", "inf_injector", "noclip", "motion_freeze", "game_speed_on", "skip_cutscenes", "player_speed_on",
        "enemy_speed_on",
        "unlock_recipes", "unlimited_saves", "map_reveal", "highlight_items", "free_craft", "remote_storage",
        "playtime_freeze", "freeze_x", "freeze_y", "freeze_z",
    }

    local SELECTED_TAB_COLORS = { 0xFF44FF88, 0xFF44FF88, 0xFF44FF88, 0xFF1A1A2E }
    local IDLE_TAB_COLORS = { 0xFF333344, 0xFF444466, 0xFF555577, 0xFFAAAAAA }

    local visible_tabs = nil

    local function tabs_for_this_game()
        if visible_tabs then return visible_tabs end
        visible_tabs = {}
        for _, tab in ipairs(TABS) do
            if T[tab.draw] and (not tab.requires or T.feature(tab.requires)) then
                visible_tabs[#visible_tabs + 1] = tab
            end
        end
        return visible_tabs
    end

    local function active_cheat_count()
        local active = 0
        for _, key in ipairs(CHEATS) do
            if C[key] then active = active + 1 end
        end
        return active
    end

    local function turn_all_cheats_off()
        if C.god_mode and T.god_off then pcall(T.god_off) end
        if (C.inf_ammo or C.inf_melee) and T.arsenal_off then pcall(T.arsenal_off) end
        if C.ohk and T.ohk_off then pcall(T.ohk_off) end
        if C.noclip and T.noclip_off then pcall(T.noclip_off) end
        for _, key in ipairs(CHEATS) do C[key] = false end
        if T.freeze_enemies then pcall(T.freeze_enemies) end
        if T.game_speed_revert then pcall(T.game_speed_revert) end
        pcall(T.cutscene_release)
        if T.reset_speed then pcall(T.reset_speed) end
        pcall(cfg_save)
        toast("All cheats off", 0xFFFF6666)
    end

    local function draw_status()
        local cur, max = hp_vals()
        if cur and max and max > 0 then
            local ratio = math.max(0, math.min(1, cur / max))
            local color = ratio > 0.6 and 0xFF44FF88 or (ratio > 0.3 and 0xFF44DDFF or 0xFF4444FF)
            imgui.text_colored(("HP %d/%d"):format(math.ceil(cur), math.ceil(max)), color)
            imgui.same_line()
        end
        local active = active_cheat_count()
        if active > 0 then
            imgui.text_colored(("%d active"):format(active), 0xFF44FF88)
            imgui.same_line()
            if imgui.small_button("Turn all off") then turn_all_cheats_off() end
        else
            imgui.text_colored("no cheats active", 0xFF777777)
        end
        if #R.enemies > 0 then
            imgui.same_line()
            imgui.text_colored(("%d enemies"):format(#R.enemies), 0xFFFFAA44)
        end
        if R.area_name and R.area_name ~= "" then
            imgui.same_line()
            imgui.text_colored(R.area_name, 0xFF777777)
        end
    end

    local function draw_tab_buttons(tabs)
        for i, tab in ipairs(tabs) do
            if i > 1 then imgui.same_line() end
            local colors = (C.ui_tab == i) and SELECTED_TAB_COLORS or IDLE_TAB_COLORS
            imgui.push_style_color(21, colors[1])
            imgui.push_style_color(22, colors[2])
            imgui.push_style_color(23, colors[3])
            imgui.push_style_color(0, colors[4])
            local clicked = imgui.button(tab.name .. "##tab" .. i)
            imgui.pop_style_color(4)
            if clicked and C.ui_tab ~= i then
                C.ui_tab = i
                T.cfg_touch()
            end
        end
    end

    local function draw_trainer()
        draw_status()
        imgui.separator()
        if T.hk_scanner then pcall(T.hk_scanner) end
        local tabs = tabs_for_this_game()
        if not tabs[C.ui_tab or 0] then C.ui_tab = 1 end
        draw_tab_buttons(tabs)
        imgui.separator()
        local ok, err = pcall(T[tabs[C.ui_tab].draw])
        if not ok then imgui.text_colored("Tab failed to draw: " .. tostring(err), 0xFF6666FF) end
    end

    re.on_draw_ui(function()
        local _, show = imgui.checkbox(TITLE, trainer_visible)
        trainer_visible = show
        if not trainer_visible then return end

        imgui.set_next_window_size(Vector2f.new(640, 720), 4)
        local visible, still_open = imgui.begin_window(TITLE .. "###trainer_main", true, 0)
        if visible then
            local ok, err = pcall(draw_trainer)
            if not ok and log then log.warn("[Trainer] UI error: " .. tostring(err)) end
        end
        imgui.end_window()
        if still_open == false then trainer_visible = false end
    end)
end

log.info(("[Trainer] %s loaded"):format(TITLE))
