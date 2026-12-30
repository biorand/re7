-- BioRand dev tools for REFramework: object explorer, overlays and the
-- RE8 enemy-placement capture tool. Supports RE9, RE8, RE7, RE3, Onimusha.

---@diagnostic disable: lowercase-global

local GAME = reframework:get_game_name()
local IS_RE7 = (GAME == "re7")
local IS_RE8 = (GAME == "re8")
local IS_RE9 = (GAME == "re9")
-- Global, not local: the main chunk is at Lua's 200-local limit.
IS_ONIMUSHA = (GAME == "onimusha_wots")
IS_RE3 = (GAME == "re3")
BIORAND_D2D_CONFIRMED = false

local LOG_PREFIX = "[BioRandObjectExplorer] "
local CFG_FILE = "biorand_object_explorer.json"
local component_cache = {}

local cfg = {
    cfg_version = 2,
    show_dev_window = false,
    dev_active_tab = "capture",
    show_objects = true,
    show_player_status_overlay = false,
    show_levelflow_overlay = false,
    show_enemy_spawn_zone_overlay = false,
    show_enemy_spawn_overlay = false,
    show_chapter_overlay = false,
    show_enemy_esp = false,
    graphing_item_capture = false,
    enemy_esp_range = 50.0,
    show_object_overlay = false,
    object_overlay_range = 100.0,
    show_enemy_spawn_points = false,
    enemy_spawn_points_range = 100.0,
    show_spawn_capture_overlay = true,
    spawn_capture_key = 0x42,
    spawn_capture_range = 60.0,
    spawn_capture_autosave = false,
    spawn_capture_deselect_trigger_key = 0x60,
    auto_refresh = true,
    recursive = true,
    include_meshes = false,
    show_all_objects = false,
    hide_static_objects = true,
    precise_mode = false,
    filter = "",
    required_component = "",
    max_distance = 25.0,
    max_results = 40,
    scan_interval = 0.75,
    evlog_enabled = true,
    evlog_pickups = true,
    evlog_flow = true,
    evlog_save_load = true,
    evlog_area_zones = true,
    evlog_combat = true,
    evlog_filter = "",
}

local PERSIST_KEYS = {}
for key, _ in pairs(cfg) do
    PERSIST_KEYS[#PERSIST_KEYS + 1] = key
end

local state = {
    items = {},
    levelflows = {},
    enemy_spawn_zones = {},
    levelflow_state_history = {},
    selected = nil,
    selected_key = nil,
    deferred = {},
    key_down = {},
    spawn_index = 0,
    spawned_objects = {},
    pinned_addresses = {},
    force_refresh = true,
    last_scan = 0,
    last_error = nil,
    levelflow_last_scan = 0,
    levelflow_force_refresh = true,
    levelflow_scene_address = 0,
    enemy_spawn_entries = {},
    enemy_spawn_standalone = {},
    enemy_spawn_metrics = nil,
    enemy_spawn_recent_despawns = {},
    enemy_spawn_active_by_guid = {},
    enemy_spawn_last_scan = 0,
    enemy_spawn_force_refresh = true,
    enemy_spawn_scene_address = 0,
    enemy_spawn_summary_log = nil,

    enemy_spawn_profile = {},
    status_message = nil,
    status_message_until = 0,
    last_spawned_address = nil,

    player_status = nil,
    player_status_last_scan = 0,
    player_status_force_refresh = true,
    player_status_area_text = nil,
    spawn_template = nil,
    warned_gizmo = false,
    scene_address = 0,


    walk_active = false,
    walk_stack = nil,
    walk_seen_transforms = nil,
    walk_seen_objects = nil,
    walk_items = nil,
    walk_observer_position = nil,
    walk_walked = 0,

    evlog = {
        seq = 0,
        pickup_seq = 0,
        file = nil,
        log_path = "biorand_event_log.log",
        ring = {},
        max_ring = 300,
        hooks_installed = {},
        session_start = nil,
        rebaseline_inventory = true,
        pending_load_slot = nil,
        inventory_baseline = nil,
        inventory_baselined = false,
        inventory_last = 0,
        inv_rebaseline_until = 0,
        inv_last_player_addr = nil,
        inv_accessor = nil,
        cached_inventory = nil,
        recent_actions = {},
        item_names = nil,
        money_last = nil,
        money_unavailable = nil,
        money_accessor = nil,
        save_baseline = nil,
        save_last = 0,
        save_td = nil,
        save_count_m = nil,
        save_get_m = nil,
        saves_baselined = false,
        transition_running = nil,
        transition_last = 0,
        enemy_map = {},
        enemy_last = 0,
        enemies_baselined = false,
        scene_addr = nil,
        flow_baselined = false,
        zone_baseline = nil,
        last_chapter = nil,
        last_area = nil,
        last_hp = nil,
        hp_baselined = false,
        hp_player_addr = nil,
        hp_regen_from = nil,
        hp_regen_until = 0,
        player_dead_reported = false,
        heartbeat_last = 0,
        write_retry_after = 0,
    },
}

-- == Onimusha data layer ==
if IS_ONIMUSHA then

local OT_PLAYER = 0
local OT_ENEMY = 1
local OT_NPC = 2
local OT_GIMMICK = 3
local OT_ITEM = 4
local OT_SPAWNER = 7
local OT_ENUM_T = "app.cContextIDInfo.OBJECT_TYPE"

local function omcall(obj, sig, ...)
    if not obj then return nil end
    local ok, r = pcall(obj.call, obj, sig, ...)
    if ok then return r end
    return nil
end

local function om_singleton(tn)
    local inst = nil
    pcall(function()
        local td = sdk.find_type_definition(tn)
        local m = td and td:get_method("get_Instance")
        if m then inst = m:call(nil) end
    end)
    if not inst then pcall(function() inst = sdk.get_managed_singleton(tn) end) end
    return inst
end

local function om_go_name(go)
    local n = omcall(go, "get_Name")
    return n ~= nil and tostring(n) or "?"
end
local function om_pos_of(go)
    local xf = omcall(go, "get_Transform")
    return xf and omcall(xf, "get_Position") or nil
end
local function om_kind_label(ot)
    if ot == OT_ENEMY then return "Enemy"
    elseif ot == OT_NPC then return "Npc"
    elseif ot == OT_GIMMICK then return "Gimmick"
    elseif ot == OT_ITEM then return "Item"
    elseif ot == OT_SPAWNER then return "Spawner"
    elseif ot == OT_PLAYER then return "Player" end
    return "Object"
end
local function om_dist(a, b)
    if not a or not b or not a.x or not b.x then return 0 end
    local dx, dy, dz = a.x - b.x, a.y - b.y, a.z - b.z
    return math.sqrt(dx * dx + dy * dy + dz * dz)
end

local om_enum_cache = {}
local function om_enum_name(tn, value)
    if value == nil then return nil end
    local map = om_enum_cache[tn]
    if not map then
        map = {}
        pcall(function()
            local td = sdk.find_type_definition(tn)
            if not td then return end
            for _, f in ipairs(td:get_fields()) do
                if f:is_static() then
                    local ok, v = pcall(function() return f:get_data(nil) end)
                    if ok and v ~= nil then map[tostring(v)] = f:get_name() end
                end
            end
        end)
        om_enum_cache[tn] = map
    end
    return map[tostring(value)] or tostring(value)
end

local om_env_methods = nil
local function om_area_stage()
    if not om_env_methods then
        om_env_methods = {}
        pcall(function()
            local td = sdk.find_type_definition("app.EnvironmentUtil")
            if not td then return end
            for _, m in ipairs(td:get_methods()) do
                local n = m:get_name()
                if n == "getPLArea" or n == "getPLStage" then om_env_methods[n] = m end
            end
        end)
    end
    local a, s
    local ga, gs = om_env_methods.getPLArea, om_env_methods.getPLStage
    if ga then pcall(function() a = ga:call(nil) end) end
    if gs then pcall(function() s = gs:call(nil) end) end
    return a, s
end

-- == Wrapper cache ==
local om_cache = {
    map = {}, player = nil, dirty = true, player_dirty = true,
    map_built_at = nil, live_count = 0, area = nil, stage = nil,
}
local function om_holder_addr(holder)
    local ok, a = pcall(holder.get_address, holder)
    return ok and a or nil
end
local function om_player_info()
    local pm = om_singleton("app.PlayerManager")
    return pm and omcall(pm, "getControllingPlayerInfo") or nil
end
local function om_wc_rebuild_player()
    om_cache.player_dirty = false
    local info = om_player_info()
    if not info then om_cache.player = nil return end
    local obj = omcall(info, "get_Object")
    local ctx = omcall(info, "get_Context")
    local chara = ctx and omcall(ctx, "get_Chara")
    local hm = chara and omcall(chara, "get_HealthManager")
    om_cache.player = { info = info, obj = obj, chara = chara, hm = hm }
end
local function om_wc_rebuild()
    local sm = om_singleton("app.SetManager")
    local map = {}
    local live_count = 0
    if sm then
        for _, ot in ipairs({ OT_ENEMY, OT_NPC, OT_GIMMICK, OT_ITEM, OT_SPAWNER }) do
            local list = omcall(sm, "getContextHolders(" .. OT_ENUM_T .. ")", ot)
            local c = list and omcall(list, "get_Count") or 0
            for i = 0, c - 1 do
                local holder = omcall(list, "get_Item", i)
                local addr = holder and om_holder_addr(holder)
                if addr and not map[addr] then
                    local kind = om_kind_label(ot)
                    local body = omcall(holder, "get_Body")
                    local xf, chara, hm, em, emid
                    if ot == OT_ENEMY then
                        em = omcall(holder, "get_Em")
                        emid = em and omcall(em, "get_EnemyID")
                    end
                    if body then
                        live_count = live_count + 1
                        xf = omcall(body, "get_Transform")
                        if ot == OT_ENEMY then
                            chara = omcall(holder, "get_Chara")
                            hm = chara and omcall(chara, "get_HealthManager")
                        end
                    end
                    local info = omcall(holder, "get_Info")
                    local area = info and omcall(info, "get_AreaID")
                    local stage = info and omcall(info, "get_StageID")
                    local grid = info and omcall(info, "get_GridIndex")

                    local name
                    if body then
                        name = om_go_name(body)
                    elseif emid ~= nil then
                        name = om_enum_name("app.EnemyDef.EnemyID_Fixed", emid) or ("EM?" .. tostring(emid))
                    else
                        name = string.format("%s A%s/S%s #%s", kind,
                            tostring(area or "?"), tostring(stage or "?"), tostring(grid or "?"))
                    end
                    local label = emid ~= nil
                        and (om_enum_name("app.EnemyDef.EnemyID_Fixed", emid) or name)
                        or name

                    map[addr] = {
                        ot = ot, kind = kind, holder = holder, info = info,
                        body = body, xf = xf, chara = chara, hm = hm, em = em,
                        emid = emid, area = area, stage = stage, grid = grid,
                        live = body ~= nil, name = name, label = label,
                    }
                end
            end
        end
    end
    om_cache.map = map
    om_cache.live_count = live_count
    om_cache.dirty = false
    om_cache.map_built_at = os.clock()
    om_cache.area, om_cache.stage = om_area_stage()
    om_wc_rebuild_player()
    return map
end

local function om_cache_ensure(force)
    local now = os.clock()
    if force or not om_cache.map_built_at then
        om_wc_rebuild()
        return
    end
    local a, s = om_area_stage()
    if a ~= om_cache.area or s ~= om_cache.stage then
        om_wc_rebuild()
        return
    end
    if om_cache.live_count == 0 and (now - om_cache.map_built_at) >= 2.0 then
        om_wc_rebuild()
    end
end

local function om_observer_pos()
    local pl = om_cache.player
    return pl and pl.obj and om_pos_of(pl.obj) or nil
end

-- == Objects tab: produce state.items ==
local function om_refresh_objects()
    om_cache_ensure(true)
    local observer = om_observer_pos()
    local show_all = cfg.show_all_objects
    local items = {}
    for addr, e in pairs(om_cache.map) do
      if show_all or e.live then
        local p = e.xf and omcall(e.xf, "get_Position")
        local dist = (p and observer) and om_dist(p, observer) or nil
        items[#items + 1] = {
            key = string.format("%X", addr),
            address = addr,
            game_object = e.body,
            transform = e.xf,
            name = e.name,
            kind = e.kind,
            source = e.live and "Scene" or "Placement",
            guid = om_holder_guid(e.info) or "",
            x = p and p.x, y = p and p.y, z = p and p.z,
            has_pos = p ~= nil,
            distance = dist,
            components = {},
            _holder = e.holder, _body = e.body, _chara = e.chara,
            _hm = e.hm, _em = e.em, _xf = e.xf, _ot = e.ot, _grid = e.grid,
        }
      end
    end
    table.sort(items, function(a, b)
        local da, db = a.distance, b.distance
        if da and db then
            if da ~= db then return da < db end
        elseif da then return true
        elseif db then return false
        end
        return tostring(a.name) < tostring(b.name)
    end)
    state.items = items
    state.obj_counts = { Enemy = 0, Npc = 0, Gimmick = 0, Item = 0, Spawner = 0 }
    for _, it in ipairs(items) do
        if state.obj_counts[it.kind] ~= nil then
            state.obj_counts[it.kind] = state.obj_counts[it.kind] + 1
        end
    end
    state.t_objects_ms = 0
end

-- == Holder identity ==
local function om_guid_text(g)
    if not g then return nil end
    local ok, s = pcall(function() return g:call("ToString()") end)
    if not ok or s == nil then return nil end
    s = tostring(s)
    if s == "" or s == "00000000-0000-0000-0000-000000000000" then return nil end
    return s
end
local function om_holder_guid(info)
    local oid = info and omcall(info, "get_ObjectID")
    if not oid then return nil end
    local main = om_guid_text(omcall(oid, "get_MainID"))
    if not main then return nil end
    local dyn = omcall(oid, "get_DynamicID")
    if dyn and dyn ~= 0 then return main .. "#" .. tostring(dyn) end
    return main
end
local function om_enemy_identity(e)
    local g = om_holder_guid(e.info)
    if g then return g end
    local syn = string.format("A%s/S%s/G%s",
        tostring(e.area or "?"), tostring(e.stage or "?"), tostring(e.grid or "?"))
    if e.emid ~= nil then syn = syn .. "/" .. tostring(e.emid) end
    return syn
end

-- == Enemy spawn overlay ==
local function om_refresh_enemy_spawn_overlay()
    om_cache_ensure(false)
    local observer = om_observer_pos()
    local items = {}
    for _, e in pairs(om_cache.map) do
        if e.ot == OT_ENEMY then
            local p = e.xf and omcall(e.xf, "get_Position")
            local hp, max_hp
            if e.hm then
                hp = omcall(e.hm, "get_Health")
                max_hp = omcall(e.hm, "get_MaxHealth")
            end
            local is_dead = e.chara and omcall(e.chara, "isDead") or false
            local ident = om_enemy_identity(e)
            items[#items + 1] = {
                guid = ident,
                spawn_param_guid = ident,
                spawn_name = e.name,
                raw_kind = e.name,
                enemy_label = tostring(e.label),
                position = p, spawn_position = p,
                distance = (p and observer) and om_dist(p, observer) or nil,
                hp = hp, max_hp = max_hp,
                pool_name = (not e.live) and e.label or nil,
                active = e.live and not is_dead,
                recently_despawned = false,
                is_dead = is_dead,
                is_dying = false, is_attacking = false, is_damaged = false,
                is_moving_run = false, is_moving_walk = false, is_idle = false,
                initial_spawn_permitted = false, has_permitted_spawn = false,
                has_rejected_resume = false, has_completed_spawn = true,
                dead_count = 0, fall_dead_count = 0,
                requested_spawn = false, waiting_cutscene_reset = false,
                chapter_init_requested = false, invalidate_after_suspend = false,
                requested_dead_body_suspend = false, requested_dead_body_resume = false,
            }
        end
    end
    table.sort(items, function(a, b)
        local da, db = a.distance, b.distance
        if da and db then
            if da ~= db then return da < db end
        elseif da then return true
        elseif db then return false
        end
        return tostring(a.spawn_name) < tostring(b.spawn_name)
    end)
    local live = 0
    for _, it in ipairs(items) do if it.active then live = live + 1 end end
    state.enemy_spawn_entries = items
    state.enemy_spawn_standalone = {}
    state.enemy_spawn_metrics = {
        total_spawns = #items, active_spawns = live, inactive_spawns = #items - live,
        recent_despawns = 0, rejected_resume = 0, requested = 0, completed = #items,
        permitted = 0, waiting_cutscene = 0,
        pool = { total = 0, used = 0, spare = 0, reserved = 0, orphaned = 0 },
    }
    state.enemy_spawn_last_scan = os.clock()
end

-- == Player status overlay: produce state.player_status ==
local function om_refresh_player_status()
    local now = os.clock()
    if not (om_cache.player and om_cache.player.obj)
        or now >= (om_cache.player_next_redirty or 0) then
        om_cache.player_dirty = true
        om_cache.player_next_redirty = now + 2.0
    end
    if om_cache.player_dirty then om_wc_rebuild_player() end
    local p = om_cache.player
    local ps = { player_name = "?", hp = nil, max_hp = nil, position = nil,
        area_text = "?", chapter_name = "?", layer_text = "" }
    if p and p.obj then
        ps.player_name = om_go_name(p.obj)
        local pp = om_pos_of(p.obj)
        if pp then ps.position = { x = pp.x, y = pp.y, z = pp.z } end
        if p.hm then
            ps.hp = omcall(p.hm, "get_Health")
            ps.max_hp = omcall(p.hm, "get_MaxHealth")
        end
    end
    local area_id, stage_id = om_area_stage()
    ps.area_text = om_enum_name("app.EnvDef.AreaID", area_id) or "?"
    ps.chapter_name = om_enum_name("app.EnvDef.StageID", stage_id) or "?"
    state.player_status = ps
end

-- == Window size via imgui.get_display_size ==
local function om_get_window_size()
    local ok, s = pcall(function() return imgui.get_display_size() end)
    if ok and s and s.x and s.x > 0 then
        return { w = s.x, h = s.y }
    end
    return nil
end

om_refresh_objects_fn = om_refresh_objects
om_refresh_enemy_spawn_overlay_fn = om_refresh_enemy_spawn_overlay
om_get_window_size_fn = om_get_window_size
om_refresh_player_status_fn = om_refresh_player_status

end

-- == RE3 data layer ==
if IS_RE3 then

local function r3_to_int(v)
    if v == nil then return nil end
    if type(v) == "number" then return math.tointeger(v) or v end
    local n = tonumber(v)
    if n then return math.tointeger(n) or n end
    local ok, s = pcall(tostring, v)
    if ok then n = tonumber(s); if n then return math.tointeger(n) or n end end
    return nil
end

local function r3_guid(go)
    if not go then return nil end
    local g = nil
    pcall(function()
        local ts = go:call("ToString()")
        if ts then g = tostring(ts):match("@([%x%-]+)%]$") end
    end)
    return g
end

local function r3_dist(a, b)
    if not a or not b then return 0 end
    local dx, dy, dz = a.x - b.x, a.y - b.y, a.z - b.z
    return math.sqrt(dx * dx + dy * dy + dz * dz)
end

local function r3_scene()
    local scene = nil
    pcall(function()
        local sm = sdk.get_native_singleton("via.SceneManager")
        local td = sdk.find_type_definition("via.SceneManager")
        if sm and td then scene = sdk.call_native_func(sm, td, "get_CurrentScene") end
    end)
    return scene
end

local function r3_xf_pos(xf)
    if not xf then return nil end
    local p = nil
    pcall(function() p = xf:call("get_Position") end)
    return p
end

local R3_KIND_NAMES = { [4] = "Zombie", [5] = "Zombie Dog", [6] = "Licker", [7] = "Hunter", [18] = "Nemesis" }

state.get_r3_player = function()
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
    if not go then return nil, nil end
    local xf = nil
    pcall(function() xf = go:call("get_Transform") end)
    if not xf then return nil, nil end
    return go, xf
end

local function r3_hp_ctrl(go)
    if not go then return nil end
    local rt = sdk.typeof("offline.HitPointController")
    if not rt then return nil end
    local hpc = nil
    pcall(function() hpc = go:call("getComponent(System.Type)", rt) end)
    return hpc
end

local function r3_hp(go)
    local hpc = r3_hp_ctrl(go)
    if not hpc then return nil, nil end
    local cur = nil
    pcall(function() cur = hpc:get_field("CurrentHitPoint") end)
    if cur == nil then pcall(function() cur = hpc:call("get_CurrentHitPoint") end) end
    local mx = nil
    pcall(function() mx = hpc:get_field("MaximumHitPoint") end)
    if mx == nil then pcall(function() mx = hpc:call("get_MaximumHitPoint") end) end
    return r3_to_int(cur), r3_to_int(mx)
end

local function r3_player_name(go)
    if not go then return "?" end
    local n = ""
    pcall(function() n = tostring(go:call("get_Name") or "") end)
    if n:find("pl0000") or n:find("Jill") then return "Jill" end
    if n:find("pl2000") or n:find("Carlos") then return "Carlos" end
    return (n ~= "" and n) or "?"
end

local r3_esc_pfx = "offline.escape.enemy."
local r3_enemy_pfx = "offline.enemy."
local function r3_context_type(go)
    if not go then return nil end
    local result = nil
    pcall(function()
        local comps = go:call("get_Components")
        local n = comps and comps:call("get_Count") or 0
        for i = 0, n - 1 do
            if result then break end
            pcall(function()
                local c = comps:call("get_Item", i)
                local td = c and c:get_type_definition()
                if not td then return end
                local fname = td:get_full_name() or ""
                local s, matched = fname, false
                if fname:sub(1, #r3_esc_pfx) == r3_esc_pfx then
                    s = fname:sub(#r3_esc_pfx + 1); matched = true
                elseif fname:sub(1, #r3_enemy_pfx) == r3_enemy_pfx then
                    s = fname:sub(#r3_enemy_pfx + 1); matched = true
                end
                if matched and s:sub(-7) == "Context" then result = s:sub(1, -8) end
            end)
        end
    end)
    return result
end

local function r3_bt_state(go)
    if not go then return nil end
    local bt = nil
    pcall(function()
        local rt = sdk.typeof("via.behaviortree.BehaviorTree")
        if rt then bt = go:call("getComponent(System.Type)", rt) end
    end)
    if not bt then return nil end
    local s = nil
    pcall(function() s = bt:call("getCurrentNodeName", 0) end)
    if s == nil then return nil end
    local t = tostring(s)
    if t == "" or t == "nil" then return nil end
    return t
end

local function r3_observer()
    local _, xf = state.get_r3_player()
    local p = r3_xf_pos(xf)
    if p then return { x = p.x, y = p.y, z = p.z } end
    return nil
end

-- == Player status HUD producer ==
r3_refresh_player_status_fn = function()
    local go, xf = state.get_r3_player()
    local ps = { player_name = "?", hp = nil, max_hp = nil, position = nil,
        area_text = "-", chapter_name = "-", layer_text = "" }
    if go then
        ps.player_name = r3_player_name(go)
        local p = r3_xf_pos(xf)
        if p then ps.position = { x = p.x, y = p.y, z = p.z } end
        local hp, mx = r3_hp(go)
        ps.hp = hp; ps.max_hp = mx
    end
    local scene = r3_scene()
    local scene_name = "?"
    if scene then pcall(function() scene_name = tostring(scene:call("get_Name") or "?") end) end
    ps.chapter_name = scene_name
    state.player_status = ps
end

-- == Enemy spawn overlay producer (live offline.EnemyController entities) ==
r3_refresh_enemy_spawn_overlay_fn = function()
    local now = os.clock()
    local observer = r3_observer()
    local items = {}
    local active_n = 0
    local scene = r3_scene()
    if scene then
        local rt = sdk.typeof("offline.EnemyController")
        if rt then
            local comps = nil
            pcall(function() comps = scene:call("findComponents(System.Type)", rt) end)
            local n = comps and comps:call("get_Count") or 0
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
                    local p = r3_xf_pos(xf)
                    if not p then return end
                    local position = { x = p.x, y = p.y, z = p.z }
                    local kind_id = nil
                    pcall(function() kind_id = r3_to_int(comp:call("get_KindID")) end)
                    local label = (kind_id ~= nil)
                        and (R3_KIND_NAMES[kind_id] or ("Kind:" .. tostring(kind_id))) or "Enemy"
                    local name = "?"
                    pcall(function() name = tostring(go:call("get_Name") or "?") end)
                    local hp, mx = r3_hp(go)
                    local is_dead = (hp ~= nil and hp <= 0)
                    if not is_dead then active_n = active_n + 1 end
                    local guid = r3_guid(go) or string.format("%X", addr or 0)
                    local ctype = r3_context_type(go) or label
                    items[#items + 1] = {
                        guid = guid, spawn_param_guid = guid,
                        spawn_name = name, raw_kind = name, enemy_label = ctype,
                        position = position, spawn_position = position,
                        distance = r3_dist(position, observer),
                        hp = hp, max_hp = mx, pool_name = nil,
                        active = not is_dead, recently_despawned = is_dead, is_dead = is_dead,
                        is_dying = false, is_attacking = false, is_damaged = false,
                        is_moving_run = false, is_moving_walk = false, is_idle = false,
                        initial_spawn_permitted = false, has_permitted_spawn = false,
                        has_rejected_resume = false, has_completed_spawn = true,
                        dead_count = 0, fall_dead_count = 0, requested_spawn = false,
                        waiting_cutscene_reset = false, chapter_init_requested = false,
                        invalidate_after_suspend = false,
                        requested_dead_body_suspend = false, requested_dead_body_resume = false,
                    }
                end)
            end
        end
    end
    table.sort(items, function(a, b)
        if a.distance == b.distance then
            return tostring(a.spawn_name) < tostring(b.spawn_name)
        end
        return a.distance < b.distance
    end)
    state.enemy_spawn_entries = items
    state.enemy_spawn_standalone = {}
    state.enemy_spawn_metrics = {
        total_spawns = #items, active_spawns = active_n,
        inactive_spawns = #items - active_n, recent_despawns = 0,
        rejected_resume = 0, requested = 0, completed = #items,
        permitted = 0, waiting_cutscene = 0,
        pool = { total = 0, used = 0, spare = 0, reserved = 0, orphaned = 0 },
    }
    state.enemy_spawn_last_scan = now
end

-- == Level flow producer (ScenarioSequenceManager = RE3R's flow equivalent) ==
r3_refresh_level_flows_fn = function()
    local now = os.clock()
    local items = {}
    pcall(function()
        local ssm = sdk.get_managed_singleton("offline.gamemastering.ScenarioSequenceManager")
        if not ssm then return end
        local list = nil
        pcall(function() list = ssm:get_field("_ScenarioControllerList") end)
        if not list then return end
        local n = list:call("get_Count") or 0
        for i = 0, math.min(n - 1, 64) do
            pcall(function()
                local ctrl = list:call("get_Item", i)
                local go = ctrl and ctrl:call("get_GameObject")
                if not go then return end
                local nm = tostring(go:call("get_Name") or "?")
                local st = r3_bt_state(go)
                items[#items + 1] = { name = nm, state_text = st or "-", changed_at = 0 }
            end)
        end
    end)
    table.sort(items, function(a, b) return tostring(a.name) < tostring(b.name) end)
    state.levelflows = items
    state.levelflow_last_scan = now
end

end

local transform_td = sdk.find_type_definition("via.Transform")
local game_object_td = sdk.find_type_definition("via.GameObject")
local game_object_create_method = game_object_td and game_object_td:get_method("create(System.String)")
local set_position_method = transform_td and transform_td:get_method("set_Position")
local set_rotation_method = transform_td and transform_td:get_method("set_Rotation")
local set_local_position_method = transform_td and transform_td:get_method("set_LocalPosition")
local set_local_euler_method = transform_td and transform_td:get_method("set_LocalEulerAngle")
local scene_manager = sdk.get_native_singleton("via.SceneManager")
local scene_manager_td = sdk.find_type_definition("via.SceneManager")
local scene_td = sdk.find_type_definition("via.Scene")
local mesh_rt = sdk.typeof("via.render.Mesh")
local rigidbody_set_rt = sdk.typeof("via.dynamics.RigidBodySet")
local colliders_rt = sdk.typeof("via.physics.Colliders")
local character_controller_rt = sdk.typeof("via.physics.CharacterController")
local gimmick_dynamic_prefab_controller_rt = sdk.typeof("app.GimmickDynamicPrefabController")
local dynamics_prop_object_rt = sdk.typeof("app.DynamicsPropObject")
local level_flow_controller_td = sdk.find_type_definition("app.LevelFlowController")
local level_flow_controller_rt = level_flow_controller_td and level_flow_controller_td:get_runtime_type()
local behavior_tree_rt = sdk.typeof("via.behaviortree.BehaviorTree")
local message_td = sdk.find_type_definition("via.gui.message")
local message_get_method = message_td and message_td:get_method("get")
local LEVELFLOW_SCAN_INTERVAL = 0.25
local LEVELFLOW_HIGHLIGHT_WINDOW = 5.0
local LEVELFLOW_NAME_MAX_CHARS = 36
local ENEMY_SPAWN_SCAN_INTERVAL = 0.25
local ENEMY_SPAWN_RECENT_DESPAWN_WINDOW = 30.0
local ENEMY_SPAWN_OVERLAY_LIMIT = 10
local ENEMY_POOL_NAME_MAX_CHARS = 24
local ENEMY_LABEL_MAX_CHARS = 22

local ENEMY_NAMES = {
    cp_B000 = "Zombie",
    cp_B001 = "Nurse",
    cp_B002 = "Chef",
    cp_B003 = "Singers",
    cp_B004 = "Cleaner",
    cp_B006 = "Silent",
    cp_B007 = "Lighter",
    cp_B050 = "Ghoul",
    cp_B051 = "Chainsaw Man",
    cp_B052 = "Blister",
    cp_B053 = "Harpon",
    cp_B060 = "Zombie",
    cp_B070 = "Zombie",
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

local ENEMY_NAMES_RE8 = {
    em0320 = "Base Lycan",
    em1000 = "Lady Dimitrescu",
    em1001 = "Lady Dimitrescu",
    em1030 = "Soldat Eins",
    em1031 = "Soldat Panzer",
    em1032 = "Soldat Jet",
    em1040 = "Sturm",
    em1060 = "Urias",
    em1061 = "Urias",
    em1062 = "Urias Strajer",
    em1110 = "Heisenberg",
    em1120 = "Donna",
    em1121 = "Donna",
    em1150 = "Chris Redfield",
    em1230 = "Lady Dimitrescu (Dragon)",
    em1240 = "Lycan",
    em1250 = "Moroaica",
    em1251 = "Hauler",
    em1260 = "Bela",
    em1261 = "Cassandra",
    em1262 = "Daniela",
    em1270 = "Samca",
    em1280 = "Varcolac",
    em1281 = "Varcolac",
    em1300 = "Moreau",
    em1301 = "Moreau",
    em1302 = "Moreau",
    em1303 = "Moreau",
    em1310 = "Heisenberg (Mutated)",
    em1320 = "Mother Miranda",
    em1330 = "Mother Miranda",
    em1360 = "Leonardo",
    em1370 = "Angie",
    em1371 = "Angie",
    em1372 = "Doll",
    em1373 = "Doll",
    em1374 = "Doll",
    em1375 = "Doll",
    em1380 = "The Baby",
    em3000 = "Crow",
    em3001 = "Crow",
    em3020 = "Pig",
    em3021 = "Pig",
    em3040 = "Mice",
    em3050 = "Horse",
    em3070 = "Chicken",
    em3071 = "Chicken",
    em3080 = "Goat",
    em3090 = "Salmon",
    em3091 = "Fish",
    em3100 = "Catfish",
    em4000 = "Mia Winters",
    em4001 = "Mia Winters",
    em4050 = "Grigori",
    em4070 = "Duke",
    em4091 = "Convoy Soldier",
    em4100 = "Anton",
    em4101 = "Sebastian",
    em4102 = "Roxana",
    em4103 = "Elena",
    em4104 = "Luiza",
    em4105 = "Leonard",
    em4107 = "Iulian",
    em4110 = "Prophetess",
    em4120 = "Hound Wolf Squad",
    em4121 = "Hound Wolf Squad",
    em4122 = "Hound Wolf Squad",
    em4123 = "Hound Wolf Squad",
    em4124 = "Hound Wolf Squad",
    em4140 = "Chris Redfield",
    em4150 = "Ethan Winters",
    em4160 = "BSAA Soldier",
    em4400 = "Adult Rose",
    em4410 = "Woman On The Bus",
    em4420 = "Child On The Bus",
    em4430 = "Agent",
    em5000 = "Baby Rose",
}

local apply_position
local apply_local_euler
local destroy_game_object
local overlay_font_regular
local overlay_font_bold

local function log_info(message)
    if log and log.info then
        log.info(LOG_PREFIX .. message)
    end
end

local function log_warn(message)
    if log and log.warn then
        log.warn(LOG_PREFIX .. message)
    end
end

local function log_debug(message)
    if log and log.debug then
        log.debug(LOG_PREFIX .. message)
    end
end

local function log_error(message)
    if log and log.error then
        log.error(LOG_PREFIX .. message)
    end
    state.last_error = tostring(message)
end

local function show_status_message(message)
    state.status_message = tostring(message)
    state.status_message_until = os.clock() + 3.0
end

local function cfg_load()
    if not json then
        return
    end

    local data = nil
    local ok, err = pcall(function()
        data = json.load_file(CFG_FILE)
    end)
    if not ok then
        log_warn("Config load failed: " .. tostring(err))
        return
    end
    if type(data) ~= "table" then
        return
    end

    for _, key in ipairs(PERSIST_KEYS) do
        if data[key] ~= nil and type(data[key]) == type(cfg[key]) then
            cfg[key] = data[key]
        end
    end

    if (tonumber(data.cfg_version) or 1) < 2 then
        cfg.show_player_status_overlay = false
        cfg.show_levelflow_overlay = false
        cfg.show_enemy_spawn_zone_overlay = false
        cfg.show_enemy_spawn_overlay = false
        cfg.show_chapter_overlay = false
        cfg.cfg_version = 2
        state.cfg_needs_save = true
    end
end

local function cfg_save()
    if not json then
        return
    end

    local data = {}
    for _, key in ipairs(PERSIST_KEYS) do
        data[key] = cfg[key]
    end

    local ok, err = pcall(json.dump_file, CFG_FILE, data)
    if not ok then
        log_warn("Config save failed: " .. tostring(err))
    end
end

local function defer(callback)
    state.deferred[#state.deferred + 1] = callback
end

local function process_deferred()
    if #state.deferred == 0 then
        return
    end

    local queue = state.deferred
    state.deferred = {}
    for _, callback in ipairs(queue) do
        local ok, err = pcall(callback)
        if not ok then
            log_warn("Deferred update failed: " .. tostring(err))
        end
    end
end

local function is_key_down(vk)
    if not vk or vk == 0 then
        return false
    end

    local ok, down = pcall(function()
        return reframework:is_key_down(vk)
    end)
    return ok and down
end

local function key_just_pressed(name, vk)
    local down = is_key_down(vk)
    local was_down = state.key_down[name] == true
    state.key_down[name] = down
    return down and not was_down
end

local function any_key_just_pressed(name, keys)
    local down = false
    for _, vk in ipairs(keys) do
        if is_key_down(vk) then
            down = true
            break
        end
    end

    local was_down = state.key_down[name] == true
    state.key_down[name] = down
    return down and not was_down
end

local function vec_add(a, b)
    return Vector3f.new(a.x + b.x, a.y + b.y, a.z + b.z)
end

local function vec_scale(v, scalar)
    return Vector3f.new(v.x * scalar, v.y * scalar, v.z * scalar)
end

local function vec_normalize_flat(v, fallback)
    if not v then
        return fallback
    end

    local x = v.x or 0
    local z = v.z or 0
    local magnitude = math.sqrt(x * x + z * z)
    if magnitude < 0.0001 then
        return fallback
    end
    return Vector3f.new(x / magnitude, 0, z / magnitude)
end

local function normalize_display_number(value, epsilon)
    local n = tonumber(value) or 0
    local limit = epsilon or 0.005
    if math.abs(n) < limit then
        return 0
    end
    return n
end

local function format_triplet(x, y, z)
    return string.format(
        "%.2f, %.2f, %.2f",
        normalize_display_number(x),
        normalize_display_number(y),
        normalize_display_number(z))
end

local function is_main_levelflow_name(name)
    return name == "Main" or (name and name:find("_Main", 1, true) ~= nil)
end

local function clamp_overlay_name(name)
    local text = tostring(name or "?")
    if #text <= LEVELFLOW_NAME_MAX_CHARS then
        return text
    end
    return text:sub(1, LEVELFLOW_NAME_MAX_CHARS - 3) .. "..."
end

local function clamp_text(text, max_chars)
    local value = tostring(text or "")
    local limit = math.max(4, tonumber(max_chars) or 4)
    if #value <= limit then
        return value
    end
    return value:sub(1, limit - 3) .. "..."
end

local function get_level_flow_state_text(game_object)
    if not game_object or not behavior_tree_rt then
        return nil
    end

    local behavior_tree = nil
    pcall(function()
        behavior_tree = game_object:call("getComponent(System.Type)", behavior_tree_rt)
    end)
    if not behavior_tree then
        return nil
    end

    local state_value = nil
    pcall(function()
        state_value = behavior_tree:call("getCurrentNodeName", 0)
    end)
    if state_value == nil then
        return nil
    end

    local text = tostring(state_value)
    if text == "" then
        return nil
    end
    return text
end

local function round_to_step(value, step)
    local n = tonumber(value) or 0
    local s = math.abs(tonumber(step) or 0)
    if s < 0.000001 then
        return n
    end
    if n >= 0 then
        return math.floor((n / s) + 0.5) * s
    end
    return math.ceil((n / s) - 0.5) * s
end

local function get_overlay_font(size, bold)
    if not d2d then
        return nil
    end
    if IS_RE3 and not BIORAND_D2D_CONFIRMED then
        return nil
    end

    if bold then
        if not overlay_font_bold then
            pcall(function()
                overlay_font_bold = d2d.Font.new("Consolas", size, true)
            end)
        end
        return overlay_font_bold
    end

    if not overlay_font_regular then
        pcall(function()
            overlay_font_regular = d2d.Font.new("Consolas", size, false)
        end)
    end
    return overlay_font_regular
end

local function calculate_yaw_towards(from_position, to_position)
    if not from_position or not to_position then
        return 0
    end

    local dx = (to_position.x or 0) - (from_position.x or 0)
    local dz = (to_position.z or 0) - (from_position.z or 0)
    return math.deg(math.atan(dx, dz))
end

local function is_biorand_name(name)
    return name and name:lower():find("biorand", 1, true) ~= nil
end

state.is_tool_placed_name = function(name)
    return name and name:find("^BioRand_PlacedMesh_") ~= nil
end

local function get_scene()
    if not scene_manager or not scene_manager_td then
        return nil
    end

    local scene = nil
    pcall(function()
        scene = sdk.call_native_func(scene_manager, scene_manager_td, "get_CurrentScene")
    end)
    return scene
end

local re8_player_go = nil

state.re8_player_hook_installed = false
state.re8_player_hook_next_try = 0
state.re8_install_player_hook = function()
    if not IS_RE8 or state.re8_player_hook_installed or os.clock() < state.re8_player_hook_next_try then
        return
    end
    state.re8_player_hook_next_try = os.clock() + 2
    local hit_controller_td = sdk.find_type_definition("app.HitController")
    local hit_controller_update = hit_controller_td and hit_controller_td:get_method("update")
    if hit_controller_update then
        state.re8_player_hook_installed = true
        sdk.hook(hit_controller_update, function(args)
            if re8_player_go then
                return
            end
            pcall(function()
                local this = sdk.to_managed_object(args[2])
                if not this then
                    return
                end
                local go = this:call("get_GameObject")
                if not go then
                    return
                end
                local name = tostring(go:call("get_Name") or "")
                if name:match("^pl%d+$") then
                    re8_player_go = go
                end
            end)
        end, function(retval) return retval end)
    end
end

state.re8_install_player_hook()

local function get_re8_player()
    state.re8_install_player_hook()
    if re8_player_go and not sdk.is_managed_object(re8_player_go) then
        re8_player_go = nil
    end
    if not re8_player_go then
        return nil, nil
    end

    local xf = nil
    local ok = pcall(function()
        xf = re8_player_go:call("get_Transform")
    end)
    if not ok or not xf then
        re8_player_go = nil
        return nil, nil
    end
    return re8_player_go, xf
end

state.get_re7_player = function()
    local om = sdk.get_managed_singleton("app.ObjectManager")
    local go = om and om:get_field("PlayerObj") or nil
    if not go then return nil, nil end
    local xf = nil
    local ok = pcall(function() xf = go:call("get_Transform") end)
    if not ok or not xf then return nil, nil end
    return go, xf
end

local function get_window_size()
    if IS_ONIMUSHA then
        return om_get_window_size_fn()
    end
    if not scene_manager or not scene_manager_td then
        return nil
    end

    local main_view = nil
    pcall(function()
        main_view = sdk.call_native_func(scene_manager, scene_manager_td, "get_MainView")
    end)
    if not main_view then
        return nil
    end

    local size = nil
    pcall(function()
        size = main_view:call("get_WindowSize")
    end)
    return size
end

local function get_transform_position(xf)
    if not xf then
        return nil
    end

    local position = nil
    pcall(function()
        position = xf:call("get_Position")
    end)
    return position
end

local function get_observer_position()
    local position = nil

    if IS_RE8 then
        pcall(function()
            local _, xf = get_re8_player()
            if xf then
                position = get_transform_position(xf)
            end
        end)
    elseif IS_RE7 then
        pcall(function()
            local _, xf = state.get_re7_player()
            if xf then
                position = get_transform_position(xf)
            end
        end)
    elseif IS_RE3 then
        pcall(function()
            local _, xf = state.get_r3_player()
            if xf then
                position = get_transform_position(xf)
            end
        end)
    else
        pcall(function()
            local character_manager = sdk.get_managed_singleton("app.CharacterManager")
            if not character_manager then
                return
            end

            local player_context = character_manager:call("getPlayerContextRef")
            if not player_context then
                player_context = character_manager:call("get_PlayerContextFast")
            end
            if not player_context then
                return
            end

            local game_object = player_context:call("get_GameObject")
            if not game_object then
                return
            end

            local xf = game_object:call("get_Transform")
            position = get_transform_position(xf)
        end)
    end

    if position then
        return position
    end

    pcall(function()
        local camera = sdk.get_primary_camera()
        if not camera then
            return
        end

        local game_object = camera:call("get_GameObject")
        if not game_object then
            return
        end

        local xf = game_object:call("get_Transform")
        position = get_transform_position(xf)
    end)

    return position
end

local function get_camera_position()
    local position = nil

    pcall(function()
        local camera = sdk.get_primary_camera()
        if not camera then
            return
        end

        local camera_object = camera:call("get_GameObject")
        if not camera_object then
            return
        end

        local xf = camera_object:call("get_Transform")
        position = get_transform_position(xf)
    end)

    return position
end

local function get_camera_basis()
    local right = nil
    local up = nil
    local forward = nil

    pcall(function()
        local camera = sdk.get_primary_camera()
        if not camera then
            return
        end

        local matrix = camera:call("get_WorldMatrix")
        if not matrix then
            return
        end

        local row0 = matrix[0]
        local row1 = matrix[1]
        local row2 = matrix[2]
        if row0 then
            right = Vector3f.new(row0.x, row0.y, row0.z)
        end
        if row1 then
            up = Vector3f.new(row1.x, row1.y, row1.z)
        end
        if row2 then
            forward = Vector3f.new(-row2.x, -row2.y, -row2.z)
        end
    end)

    return right, up, forward
end

local function get_default_placement_position()
    local observer_position = get_camera_position() or get_observer_position() or Vector3f.new(0, 0, 0)
    local _, _, forward = get_camera_basis()
    forward = forward or Vector3f.new(0, 0, 1)
    local spawn_position = vec_add(observer_position, vec_scale(forward, 1.25))
    spawn_position = Vector3f.new(spawn_position.x, spawn_position.y - 0.25, spawn_position.z)
    return observer_position, spawn_position
end

local function snap_placement_position(position)
    if not position then
        return Vector3f.new(0, 0, 0)
    end
    return Vector3f.new(
        normalize_display_number(round_to_step(position.x, 0.1)),
        normalize_display_number(round_to_step(position.y, 0.1)),
        normalize_display_number(round_to_step(position.z, 0.1)))
end

local function snap_placement_yaw(yaw_deg)
    return normalize_display_number(round_to_step(yaw_deg, 22.5))
end

local function distance(a, b)
    if not a or not b then
        return nil
    end

    local dx = a.x - b.x
    local dy = a.y - b.y
    local dz = a.z - b.z
    return math.sqrt(dx * dx + dy * dy + dz * dz)
end

local function refresh_selected_entry()
    local entry = state.selected
    if not entry or not entry.transform or not sdk.is_managed_object(entry.transform) then
        return
    end

    local position = get_transform_position(entry.transform)
    if position then
        entry.x = position.x
        entry.y = position.y
        entry.z = position.z
        entry.distance = distance(position, get_observer_position()) or 0
    end
end

local function managed_call(obj, method_name, ...)
    if not obj or not method_name then
        return nil
    end

    local ok, result = pcall(obj.call, obj, method_name, ...)
    if ok then
        return result
    end
    return nil
end

local function managed_field(obj, field_name)
    if not obj or not field_name then
        return nil
    end

    local ok, result = pcall(obj.get_field, obj, field_name)
    if ok then
        return result
    end
    return nil
end

local function value_to_text(value)
    if value == nil then
        return nil
    end
    local value_type = type(value)
    if value_type == "string" or value_type == "number" or value_type == "boolean" then
        return tostring(value)
    end

    local text = managed_call(value, "ToString()")
    if text ~= nil then
        return tostring(text)
    end
    return tostring(value)
end

local function context_id_to_guid_text(context_id)
    if not context_id then
        return nil
    end

    local text = value_to_text(context_id)
    if text and text ~= "" then
        return text
    end
    local raw_id = managed_call(context_id, "get_RawID") or managed_field(context_id, "_RawID")
    return value_to_text(raw_id)
end

local function get_game_object_name(game_object, fallback)
    local name = managed_call(game_object, "get_Name")
    if name ~= nil then
        return tostring(name)
    end
    return fallback or "?"
end

local function get_game_object_position(game_object)
    if not game_object then
        return nil
    end

    local xf = managed_call(game_object, "get_Transform")
    if not xf then
        return nil
    end
    return get_transform_position(xf)
end

local function friendly_enemy_name(raw_kind)
    if not raw_kind or raw_kind == "" then
        return "Enemy"
    end
    return ENEMY_NAMES[raw_kind] or raw_kind
end

local function friendly_enemy_name_re8(name)
    if not name or name == "" then
        return "Enemy"
    end
    local key = name:match("^(em%d%d%d%d)")
    if key and ENEMY_NAMES_RE8[key] then
        return ENEMY_NAMES_RE8[key]
    end
    return name
end

local function should_include_enemy_spawn(raw_kind, spawn_name)
    if spawn_name and tostring(spawn_name):find("SpawnLevelPlayerCreateController", 1, true) then
        return false
    end
    if not raw_kind or raw_kind == "" then
        return false
    end
    if raw_kind:sub(1, 3) ~= "cp_" then
        return false
    end
    return raw_kind:sub(4, 4) ~= "A"
end

local function format_spawn_hp(entry)
    if entry.hp ~= nil and entry.max_hp ~= nil then
        return string.format("%d/%d", math.ceil(entry.hp), math.ceil(entry.max_hp))
    end
    return "-"
end

local function format_spawn_position(position)
    if not position then
        return "-, -, -"
    end
    return format_triplet(position.x, position.y, position.z)
end

local function read_spawn_control_flags(spawn_control)
    return {
        initial_spawn_permitted = managed_call(spawn_control, "get_InitialSpawnPermitted")
            or managed_field(spawn_control, "_InitialSpawnPermitted") == true,
        has_permitted_spawn = managed_call(spawn_control, "get_HasPermittedSpawn")
            or managed_field(spawn_control, "<HasPermittedSpawn>k__BackingField") == true,
        has_rejected_resume = managed_call(spawn_control, "get_HasRejectedResumeRequest")
            or managed_field(spawn_control, "<HasRejectedResumeRequest>k__BackingField") == true,
        has_completed_spawn = managed_call(spawn_control, "get_HasCompletedSpawn")
            or managed_field(spawn_control, "<HasCompletedSpawn>k__BackingField") == true,
        dead_count = tonumber(managed_call(spawn_control, "get_DeadCount")
            or managed_field(spawn_control, "<DeadCount>k__BackingField")) or 0,
        fall_dead_count = tonumber(managed_call(spawn_control, "get_FallDeadCount")
            or managed_field(spawn_control, "<FallDeadCount>k__BackingField")) or 0,
        requested_spawn = managed_field(spawn_control, "_RequestedSpawn") == true,
        waiting_cutscene_reset = managed_field(spawn_control, "_IsWaitingSpawnForCutSceneReset") == true,
        chapter_init_requested = managed_field(spawn_control, "_IsChapterInitSpawnRequested") == true,
        invalidate_after_suspend = managed_field(spawn_control, "_InvalidateAfterSuspend") == true,
        requested_dead_body_suspend = managed_field(spawn_control, "_RequestedDeadBodySuspend") == true,
        requested_dead_body_resume = managed_field(spawn_control, "_RequestedDeadBodyResume") == true,
    }
end

local function get_enemy_label(raw_kind)
    local friendly_name
    if IS_RE8 then
        friendly_name = friendly_enemy_name_re8(raw_kind)
    elseif IS_RE7 then
        friendly_name = raw_kind or "Enemy"
        local key = raw_kind and raw_kind:match("^[Ee]m(%d%d%d%d)")
        if key then
            local m = ({
                ["4000"] = "Molded", ["4100"] = "Four-Legged Molded", ["4200"] = "Fat Molded",
                ["3000"] = "Jack Baker", ["3001"] = "Jack (Boss)", ["3002"] = "Jack (Final)",
                ["3100"] = "Marguerite", ["3600"] = "Eveline", ["2000"] = "Mia",
                ["5400"] = "Molded (DLC)", ["5510"] = "Bug", ["5520"] = "Swarm Bug",
                ["8000"] = "Jack (Swamp)", ["8100"] = "Lucas",
            })[key]
            if m then friendly_name = m end
        end
    else
        friendly_name = friendly_enemy_name(raw_kind)
    end
    if not raw_kind or raw_kind == friendly_name then
        return friendly_name
    end
    return string.format("%s [%s]", friendly_name, raw_kind)
end

local build_spawn_state_summary
do
local function build_spawn_state_summary_re8(entry)
    if entry.is_dead then
        return "dead"
    end
    local parts = {}
    if entry.is_dying then
        parts[#parts + 1] = "dying"
    end
    if entry.is_attacking then
        parts[#parts + 1] = "attacking"
    end
    if entry.is_damaged then
        parts[#parts + 1] = "damaged"
    end
    if entry.is_moving_run then
        parts[#parts + 1] = "running"
    elseif entry.is_moving_walk then
        parts[#parts + 1] = "walking"
    end
    if entry.is_idle then
        parts[#parts + 1] = "idle"
    end
    if #parts == 0 then
        return "active"
    end
    return table.concat(parts, ", ")
end

build_spawn_state_summary = function(entry)
    if IS_RE8 then
        return build_spawn_state_summary_re8(entry)
    end

    local parts = {}
    if entry.active then
        parts[#parts + 1] = "active"
    elseif entry.recently_despawned then
        parts[#parts + 1] = "despawned"
    end
    if entry.has_rejected_resume then
        parts[#parts + 1] = "resume-rejected"
    end
    if entry.waiting_cutscene_reset then
        parts[#parts + 1] = "cutscene-reset"
    end
    if entry.requested_spawn and not entry.has_completed_spawn then
        parts[#parts + 1] = "requested"
    end
    if entry.has_completed_spawn and not entry.active then
        parts[#parts + 1] = "completed"
    end
    if entry.has_permitted_spawn and not entry.active and not entry.has_completed_spawn then
        parts[#parts + 1] = "permitted"
    end
    if entry.initial_spawn_permitted then
        parts[#parts + 1] = "initial"
    end
    if entry.invalidate_after_suspend then
        parts[#parts + 1] = "invalidate-on-suspend"
    end
    if entry.chapter_init_requested then
        parts[#parts + 1] = "chapter-init"
    end
    if entry.requested_dead_body_suspend then
        parts[#parts + 1] = "dead-body-suspend"
    end
    if entry.requested_dead_body_resume then
        parts[#parts + 1] = "dead-body-resume"
    end
    if entry.dead_count > 0 then
        parts[#parts + 1] = string.format("dead=%d", entry.dead_count)
    end
    if entry.fall_dead_count > 0 then
        parts[#parts + 1] = string.format("fall-dead=%d", entry.fall_dead_count)
    end
    if #parts == 0 then
        return "idle"
    end
    return table.concat(parts, ", ")
end
end

local function build_active_spawn_lookup(character_manager)
    local result = {}
    local active_contexts = managed_call(character_manager, "getSpawnedEnemyContextRefList")
    if not active_contexts then
        active_contexts = managed_call(character_manager, "get_EnemyContextList")
    end
    if not active_contexts then
        return result
    end

    local count = tonumber(managed_call(active_contexts, "get_Count")) or 0
    for index = 0, count - 1 do
        local context = managed_call(active_contexts, "get_Item", index)
        local game_object = context and managed_call(context, "get_GameObject") or nil
        if context and game_object then
            local spawn_data = managed_call(context, "get_SpawnData")
            local spawn_control = spawn_data and managed_call(spawn_data, "get_SpawnControl") or nil
            local spawn_guid = context_id_to_guid_text(managed_call(context, "get_ID"))
                or context_id_to_guid_text(spawn_data and managed_call(spawn_data, "get_ContextID"))
            if spawn_guid then
                local hp_object = managed_call(context, "get_HitPoint")
                local position = managed_call(context, "get_Position") or get_game_object_position(game_object)
                result[spawn_guid] = {
                    guid = spawn_guid,
                    context = context,
                    spawn_data = spawn_data,
                    spawn_control = spawn_control,
                    position = position,
                    hp = tonumber(hp_object and managed_call(hp_object, "get_CurrentHitPoint")) or nil,
                    max_hp = tonumber(hp_object and managed_call(hp_object, "get_CurrentMaximumHitPoint")) or nil,
                    pool_name = get_game_object_name(game_object),
                    raw_kind = value_to_text(managed_call(context, "get_KindID"))
                        or value_to_text(spawn_data and managed_call(spawn_data, "get_KindID")),
                }
            end
        end
    end

    return result
end

local function collect_spawn_data_entries(character_manager)
    local results = {}
    local spawn_db = managed_call(character_manager, "get_CharacterSpawnDataDB")
    if not spawn_db then
        return results
    end

    local entry_array = managed_field(spawn_db, "_entries")
    if not entry_array then
        return results
    end

    local length = tonumber(managed_call(entry_array, "get_Length")) or 0
    for index = 0, length - 1 do
        local slot = managed_call(entry_array, "GetValue", index)
        if slot then
            local spawn_data = managed_field(slot, "value")
            local slot_key = managed_field(slot, "key")
            if spawn_data and slot_key then
                results[#results + 1] = {
                    spawn_data = spawn_data,
                    context_id = slot_key,
                }
            end
        end
    end

    return results
end

local function collect_enemy_pool_metrics(character_manager)
    local metrics = {
        total = 0,
        used = 0,
        spare = 0,
        reserved = 0,
        orphaned = 0,
    }

    local character_pool = managed_call(character_manager, "get_CharacterPool")
    if not character_pool then
        return metrics
    end

    local count = tonumber(managed_call(character_pool, "get_Count")) or 0
    for index = 0, count - 1 do
        local pool_info = managed_call(character_pool, "get_Item", index)
        local updater = pool_info and managed_call(pool_info, "get_Updater") or nil
        local updater_type = updater and updater:get_type_definition() and updater:get_type_definition():get_full_name() or
            ""
        if updater_type ~= "app.Cp_A000Updater" then
            local used = managed_call(pool_info, "get_Used") == true
            local reserved = managed_call(pool_info, "get_Reserved") == true
            local context = updater and managed_call(updater, "get_Context") or nil
            local game_object = context and managed_call(context, "get_GameObject") or nil

            metrics.total = metrics.total + 1
            if used then
                metrics.used = metrics.used + 1
                if not context or not game_object then
                    metrics.orphaned = metrics.orphaned + 1
                end
            elseif reserved then
                metrics.reserved = metrics.reserved + 1
            else
                metrics.spare = metrics.spare + 1
            end
        end
    end

    return metrics
end

local function extract_guid(go)
    if not go then
        return ""
    end

    local guid = ""
    pcall(function()
        local text = go:call("ToString()")
        if text then
            guid = tostring(text):match("@([%x%-]+)%]$") or ""
        end
    end)
    return guid
end

local function build_enemy_spawn_entry(spawn_data, context_id, active_lookup, observer_position, despawn_cache, now)
    local spawn_control = managed_call(spawn_data, "get_SpawnControl")
    local spawn_guid = context_id_to_guid_text(context_id or managed_call(spawn_data, "get_ContextID"))
    if not spawn_guid then
        return nil
    end

    local active_entry = active_lookup[spawn_guid]
    local recent_entry = despawn_cache[spawn_guid]
    local spawn_object = spawn_control and managed_call(spawn_control, "get_GameObject") or nil
    local spawn_object_guid = extract_guid(spawn_object)
    local spawn_name = get_game_object_name(spawn_object, nil)
    local spawn_position = get_game_object_position(spawn_object) or managed_call(spawn_data, "get_Position")
    local flags = read_spawn_control_flags(spawn_control)
    local raw_kind = value_to_text(managed_call(spawn_data, "get_KindID"))
        or value_to_text(active_entry and active_entry.raw_kind)
    if not should_include_enemy_spawn(raw_kind, spawn_name) then
        return nil
    end
    local position = active_entry and active_entry.position or spawn_position
    local hp = active_entry and active_entry.hp or nil
    local max_hp = active_entry and active_entry.max_hp or nil
    local pool_name = active_entry and active_entry.pool_name or nil
    local recently_despawned = false

    if recent_entry and (now - recent_entry.despawned_at) <= ENEMY_SPAWN_RECENT_DESPAWN_WINDOW then
        recently_despawned = true
        if not active_entry then
            position = recent_entry.position or position
            hp = recent_entry.hp or hp
            max_hp = recent_entry.max_hp or max_hp
            pool_name = recent_entry.pool_name or pool_name
        end
    end

    return {
        guid = spawn_guid,
        spawn_param_guid = spawn_object_guid,
        spawn_name = spawn_name or raw_kind or "Spawn",
        raw_kind = raw_kind,
        enemy_label = get_enemy_label(raw_kind),
        position = position,
        spawn_position = spawn_position,
        distance = distance(position or spawn_position, observer_position) or 0,
        hp = hp,
        max_hp = max_hp,
        pool_name = pool_name,
        active = active_entry ~= nil,
        recently_despawned = recently_despawned,
        initial_spawn_permitted = flags.initial_spawn_permitted,
        has_permitted_spawn = flags.has_permitted_spawn,
        has_rejected_resume = flags.has_rejected_resume,
        has_completed_spawn = flags.has_completed_spawn,
        dead_count = flags.dead_count,
        fall_dead_count = flags.fall_dead_count,
        requested_spawn = flags.requested_spawn,
        waiting_cutscene_reset = flags.waiting_cutscene_reset,
        chapter_init_requested = flags.chapter_init_requested,
        invalidate_after_suspend = flags.invalidate_after_suspend,
        requested_dead_body_suspend = flags.requested_dead_body_suspend,
        requested_dead_body_resume = flags.requested_dead_body_resume,
    }
end

local get_enemy_hp_re8
local find_pool_folder_name_re8
do
    local enemy_core_by_owner_addr = {}
    local enemy_core_td = sdk.find_type_definition("app.EnemyCore")
    local enemy_core_update_method = enemy_core_td and enemy_core_td:get_method("update")
    local enemy_core_get_owner_method = enemy_core_td and enemy_core_td:get_method("get_owner")
    local enemy_core_damage_controller_field = enemy_core_td and enemy_core_td:get_field("DamageController")
    local enemy_core_character_status_field = enemy_core_td and enemy_core_td:get_field("CharacterStatus")

    if IS_RE8 and enemy_core_update_method and enemy_core_get_owner_method then
        sdk.hook(enemy_core_update_method, function(args)
            pcall(function()
                local this = sdk.to_managed_object(args[2])
                if not this then
                    return
                end
                local owner = enemy_core_get_owner_method:call(this)
                if not owner then
                    return
                end
                enemy_core_by_owner_addr[owner:get_address()] = this
            end)
        end, function(retval)
            return retval
        end)
    end

    get_enemy_hp_re8 = function(go)
        local hp, max_hp, flags = nil, nil, nil
        pcall(function()
            local core = enemy_core_by_owner_addr[go:get_address()]
            if not core or not sdk.is_managed_object(core) then
                return
            end
            local damage_controller = enemy_core_damage_controller_field
                and enemy_core_damage_controller_field:get_data(core)
            if damage_controller then
                hp = damage_controller:call("get_health")
                max_hp = damage_controller:call("get_maxHealth")
            end
            local status = enemy_core_character_status_field
                and enemy_core_character_status_field:get_data(core)
            if status then
                flags = {
                    is_dead = status:get_field("<isDead>k__BackingField") == true,
                    is_dying = status:get_field("<isDeadAction>k__BackingField") == true,
                    is_attacking = status:get_field("<isAttack>k__BackingField") == true,
                    is_damaged = status:get_field("<isDamage>k__BackingField") == true,
                    is_moving_run = status:get_field("<isMoveRun>k__BackingField") == true,
                    is_moving_walk = status:get_field("<isMoveWalk>k__BackingField") == true,
                    is_idle = status:get_field("<isIdle>k__BackingField") == true,
                }
            end
        end)
        return hp, max_hp, flags
    end

    find_pool_folder_name_re8 = function(go)
        if not go then
            return nil
        end
        local folder = nil
        pcall(function()
            folder = go:call("get_Folder")
        end)
        local depth = 0
        while folder and depth < 12 do
            local nm = nil
            pcall(function()
                nm = folder:call("get_Name")
            end)
            if nm then
                if nm:find("EnemySet") or nm:find("AnimalSet") or nm:match("^em%d%d%d%dPool") then
                    return nm
                end
                if nm == "Chapter" then
                    break
                end
            end
            local parent = nil
            pcall(function()
                parent = folder:call("get_Parent")
            end)
            folder = parent
            depth = depth + 1
        end
        return nil
    end
end

local function refresh_enemy_spawn_overlay_re8()
    local now = os.clock()
    local enemy_manager = sdk.get_managed_singleton("app.EnemyManager")
    if not enemy_manager then
        state.enemy_spawn_entries = {}
        state.enemy_spawn_standalone = {}
        state.enemy_spawn_metrics = nil
        state.enemy_spawn_last_scan = now
        return
    end

    local observer_position = get_observer_position()
    local list = nil
    pcall(function()
        list = enemy_manager:call("getActiveEnemy")
    end)
    local count = 0
    pcall(function()
        count = (list and list:call("get_Count")) or 0
    end)

    local items = {}
    local standalone = {}
    for i = 0, count - 1 do
        pcall(function()
            local item = list:call("get_Item", i)
            local go = item and item:call("get_GameObject")
            if not go then
                return
            end

            local name = tostring(go:call("get_Name") or "?")
            local xf = go:call("get_Transform")
            local position = xf and get_transform_position(xf)
            local hp, max_hp, behavior = get_enemy_hp_re8(go)
            local addr = 0
            pcall(function()
                addr = go:get_address()
            end)
            local owner = state.re8_enemy_owner_of(go:get_address())
            local guid = (owner and owner.guid ~= "" and owner.guid) or extract_guid(go)
            if guid == "" then
                guid = string.format("%X", go:get_address())
            end
            local pool_name = find_pool_folder_name_re8(go)
            local enemy_label = get_enemy_label(name)
            if not pool_name then
                standalone[#standalone + 1] = {
                    name = enemy_label,
                    state_text = "Standalone",
                    changed_at = 0,
                }
            end

            items[#items + 1] = {
                addr = addr,
                go = go,
                guid = guid,
                spawn_param_guid = guid,
                spawn_name = name,
                raw_kind = name,
                enemy_label = enemy_label,
                position = position,
                spawn_position = position,
                distance = distance(position, observer_position) or 0,
                hp = hp,
                max_hp = max_hp,
                pool_name = pool_name,
                active = not (behavior and behavior.is_dead),
                recently_despawned = (behavior and behavior.is_dead) or false,
                is_dead = (behavior and behavior.is_dead) or false,
                is_dying = (behavior and behavior.is_dying) or false,
                is_attacking = (behavior and behavior.is_attacking) or false,
                is_damaged = (behavior and behavior.is_damaged) or false,
                is_moving_run = (behavior and behavior.is_moving_run) or false,
                is_moving_walk = (behavior and behavior.is_moving_walk) or false,
                is_idle = (behavior and behavior.is_idle) or false,
                initial_spawn_permitted = false,
                has_permitted_spawn = false,
                has_rejected_resume = false,
                has_completed_spawn = true,
                dead_count = 0,
                fall_dead_count = 0,
                requested_spawn = false,
                waiting_cutscene_reset = false,
                chapter_init_requested = false,
                invalidate_after_suspend = false,
                requested_dead_body_suspend = false,
                requested_dead_body_resume = false,
            }
        end)
    end

    table.sort(items, function(a, b)
        if a.distance == b.distance then
            return tostring(a.spawn_name or "") < tostring(b.spawn_name or "")
        end
        return a.distance < b.distance
    end)

    table.sort(standalone, function(a, b)
        return tostring(a.name or "") < tostring(b.name or "")
    end)

    state.enemy_spawn_entries = items
    state.enemy_spawn_standalone = standalone
    state.enemy_spawn_metrics = {
        total_spawns = #items,
        active_spawns = #items,
        inactive_spawns = 0,
        recent_despawns = 0,
        rejected_resume = 0,
        requested = 0,
        completed = #items,
        permitted = 0,
        waiting_cutscene = 0,
        pool = { total = 0, used = 0, spare = 0, reserved = 0, orphaned = 0 },
    }
    if cfg.evlog_enabled and cfg.evlog_combat then
        pcall(state.evlog.note_enemies_snapshot, items, #items)
    end
    state.enemy_spawn_last_scan = now
end

state.refresh_enemy_spawn_overlay_re7 = function()
    local now = os.clock()
    local observer_position = get_observer_position()
    local om = sdk.get_managed_singleton("app.ObjectManager")
    local mo = om and om:get_field("ManagedObjects")

    local eac_td = sdk.find_type_definition("app.EnemyActionController")
    local eac_rt = eac_td and eac_td:get_runtime_type()

    local dc_rt = sdk.typeof("app.DamageController")
    local function read_hp(eac, go)
        local hp, mhp
        local mdc = nil
        pcall(function() mdc = eac and eac:get_field("MyDamageController") end)
        if not mdc and dc_rt then
            pcall(function() mdc = go:call("getComponent(System.Type)", dc_rt) end)
        end
        if mdc then
            pcall(function()
                local hi = mdc:get_field("HealthInfo") or mdc:call("get_HealthInfo")
                if hi then
                    hp  = hi:get_field("Health")    or hi:call("get_Health")
                    mhp = hi:get_field("MaxHealth") or hi:call("get_MaxHealth")
                end
            end)
        end
        return hp, mhp
    end

    local items, seen = {}, {}
    local active_n = 0
    local dbg = { buckets = 0, gos = 0, eac = 0, emname = 0, added = 0, origin_skip = 0, nopos = 0 }
    local function add_enemy(go, eac)
        if not go then return end
        dbg.gos = dbg.gos + 1
        local addr
        pcall(function() addr = go:get_address() end)
        if addr and seen[addr] then return end
        local name = tostring(go:call("get_Name") or "?")
        local is_em_name = (name:match("^[Ee]m%d%d%d%d$") or name:match("^[Ee]m%d%d%d%d_%d+$")) ~= nil
        eac = eac or (eac_rt and go:call("getComponent(System.Type)", eac_rt))
        if eac then dbg.eac = dbg.eac + 1 end
        if is_em_name then dbg.emname = dbg.emname + 1 end
        if not eac and not is_em_name then return end
        local xf = go:call("get_Transform")
        local position = xf and get_transform_position(xf)
        if not position then dbg.nopos = dbg.nopos + 1; return end
        if position.x == 0 and position.y == 0 and position.z == 0 and not eac then
            dbg.origin_skip = dbg.origin_skip + 1; return
        end
        if addr then seen[addr] = true end
        dbg.added = dbg.added + 1
        local hp, mhp = read_hp(eac, go)
        local hp_known = (mhp and mhp > 0)
        local is_dead = hp_known and (hp <= 0) or false
        if not is_dead then active_n = active_n + 1 end
        local guid = extract_guid(go)
        if not guid or guid == "" then guid = string.format("%X", addr or 0) end
        items[#items + 1] = {
            guid = guid, spawn_param_guid = guid,
            spawn_name = name, raw_kind = name, enemy_label = get_enemy_label(name),
            position = position, spawn_position = position,
            distance = distance(position, observer_position) or 0,
            hp = hp, max_hp = mhp, pool_name = nil,
            active = not is_dead, recently_despawned = is_dead, is_dead = is_dead,
            is_dying = false, is_attacking = false, is_damaged = false,
            is_moving_run = false, is_moving_walk = false, is_idle = false,
            initial_spawn_permitted = false, has_permitted_spawn = false,
            has_rejected_resume = false, has_completed_spawn = true,
            dead_count = 0, fall_dead_count = 0, requested_spawn = false,
            waiting_cutscene_reset = false, chapter_init_requested = false,
            invalidate_after_suspend = false,
            requested_dead_body_suspend = false, requested_dead_body_resume = false,
        }
    end

    local s1_err = nil
    local ok1 = pcall(function()
        if not mo then error("no ManagedObjects") end
        local nbuckets = mo:call("get_Count") or 0
        dbg.buckets = nbuckets
        for b = 0, nbuckets - 1 do
            pcall(function()
                local bucket = mo:call("get_Item", b)
                local count = bucket and bucket:call("get_Count") or 0
                for i = 0, count - 1 do pcall(function() add_enemy(bucket:call("get_Item", i)) end) end
            end)
        end
    end)
    if not ok1 then s1_err = "src1 failed" end
    pcall(function()
        local scene = get_scene()
        if not scene or not eac_rt then return end
        local comps = scene:call("findComponents(System.Type)", eac_rt)
        local count = comps and comps:call("get_Count") or 0
        for i = 0, count - 1 do
            pcall(function()
                local eac = comps:call("get_Item", i)
                add_enemy(eac and eac:call("get_GameObject"), eac)
            end)
        end
    end)

    local spawn_points = {}
    pcall(function()
        local bucket = mo and mo:call("get_Item", 5)
        local count = bucket and bucket:call("get_Count") or 0
        for i = 0, count - 1 do
            pcall(function()
                local go = bucket:call("get_Item", i)
                local nm = go and tostring(go:call("get_Name") or "")
                if not nm or not nm:match("^[Ee]m%d") then return end
                local xf = go:call("get_Transform")
                local pos = xf and get_transform_position(xf)
                if not pos then return end
                spawn_points[#spawn_points + 1] = {
                    name = get_enemy_label(nm) .. "  [" .. nm .. "]",
                    state_text = string.format("spawn point  %.0fm", distance(pos, observer_position) or 0),
                    changed_at = 0,
                }
            end)
        end
    end)
    table.sort(spawn_points, function(a, b) return tostring(a.name) < tostring(b.name) end)

    table.sort(items, function(a, b)
        if a.distance == b.distance then
            return tostring(a.spawn_name or "") < tostring(b.spawn_name or "")
        end
        return a.distance < b.distance
    end)

    dbg.err = s1_err
    dbg.spawn_points = #spawn_points
    state.re7_espawn_dbg = dbg
    state.enemy_spawn_entries = items
    state.enemy_spawn_standalone = spawn_points
    state.enemy_spawn_metrics = {
        total_spawns = #items, active_spawns = active_n,
        inactive_spawns = #items - active_n, recent_despawns = 0,
        rejected_resume = 0, requested = 0, completed = #items,
        permitted = 0, waiting_cutscene = 0,
        spawn_points = #spawn_points,
        pool = { total = 0, used = 0, spare = 0, reserved = 0, orphaned = 0 },
    }
    state.enemy_spawn_last_scan = now
end

state.refresh_level_flows_re7 = function()
    local now = os.clock()
    state.re7_flow_history = state.re7_flow_history or {}
    local items = {}
    pcall(function()
        local gf = sdk.get_managed_singleton("app.GameFlowFsmManager")
        if not gf then return end
        local flow_id = gf:get_field("<CurrentMainGameFlow>k__BackingField") or 0
        local names = gf:get_field("GameFlowName")
        local cur_name = ""
        if names then
            pcall(function() cur_name = tostring(names:call("get_Item", flow_id) or "") end)
        end
        if cur_name == "nil" then cur_name = "" end

        local battle_ended, event_ended
        pcall(function() battle_ended = gf:call("isBattleEnded") end)
        pcall(function() event_ended = gf:call("isEventEnded") end)

        if cur_name ~= "" and state.re7_flow_last_name ~= cur_name then
            table.insert(state.re7_flow_history, 1, { name = cur_name, at = now })
            while #state.re7_flow_history > 6 do table.remove(state.re7_flow_history) end
            state.re7_flow_last_name = cur_name
            state.re7_flow_changed_at = now
        end

        local tags = {}
        if battle_ended == false then tags[#tags + 1] = "in battle" end
        if event_ended == false then tags[#tags + 1] = "in event" end
        items[#items + 1] = {
            name = "Main GameFlow",
            state_text = string.format("#%d  %s%s", flow_id,
                cur_name ~= "" and cur_name or "(unnamed)",
                #tags > 0 and ("  ·  " .. table.concat(tags, ", ")) or ""),
            changed_at = state.re7_flow_changed_at or 0,
        }
        for idx, h in ipairs(state.re7_flow_history) do
            if idx > 1 then
                items[#items + 1] = {
                    name = string.format("  prev -%d", idx - 1),
                    state_text = h.name,
                    changed_at = h.at or 0,
                }
            end
        end
    end)
    state.levelflows = items
    state.levelflow_last_scan = now
end

state.refresh_chapter_re7 = function()
    local now = os.clock()
    local info = { chapter_no = nil, chapter_name = "", area = "", difficulty = nil,
                   rank = nil, da = nil, play_time = nil }
    pcall(function()
        local gm = sdk.get_managed_singleton("app.GameManager")
        if not gm then return end
        pcall(function() info.chapter_no = gm:get_field("_CurrentChapter") end)
        pcall(function() info.chapter_name = tostring(gm:call("getChapterName", info.chapter_no) or "") end)
        pcall(function() info.da = gm:get_field("RankPoint") end)
        pcall(function() info.rank = gm:call("getGameRank") end)
        pcall(function() info.difficulty = gm:get_field("GameDifficulty") end)
        pcall(function() info.play_time = gm:get_field("ChapterPlayTime") end)
    end)
    if (not info.chapter_name or info.chapter_name == "" or info.chapter_name == "nil") then
        pcall(function()
            local hu = sdk.get_managed_singleton("app.HarawataUtil")
            if hu then info.chapter_name = tostring(hu:call("getCurrentChapterName") or "") end
        end)
    end
    pcall(function()
        local mm = sdk.get_managed_singleton("app.MapManager")
        if mm then info.area = tostring(mm:call("getAreaName") or "") end
    end)

    state.re7_chapter_history = state.re7_chapter_history or {}
    local key = tostring(info.chapter_no) .. "|" .. tostring(info.chapter_name)
    if state.re7_chapter_last_key ~= key and (info.chapter_no ~= nil or info.chapter_name ~= "") then
        table.insert(state.re7_chapter_history, 1, {
            label = (info.chapter_name ~= "" and info.chapter_name)
                or ("Chapter " .. tostring(info.chapter_no or "?")),
            at = now,
        })
        while #state.re7_chapter_history > 8 do table.remove(state.re7_chapter_history) end
        state.re7_chapter_last_key = key
    end
    state.re7_chapter = info
end

state.draw_chapter_overlay_re7 = function()
    if not IS_RE7 or not cfg.show_chapter_overlay then return end
    local info = state.re7_chapter
    if not info then return end
    local diff_names = { [0] = "Easy", [1] = "Normal", [2] = "Madhouse", [3] = "Easy" }

    local lines = {}
    lines[#lines + 1] = "Chapter"
    local title = (info.chapter_name ~= "" and info.chapter_name)
        or ("Chapter " .. tostring(info.chapter_no or "?"))
    lines[#lines + 1] = string.format("%s%s", title,
        info.chapter_no ~= nil and ("   (#" .. tostring(info.chapter_no) .. ")") or "")
    if info.area ~= "" then lines[#lines + 1] = "Area: " .. info.area end
    lines[#lines + 1] = string.format("Difficulty: %s    Rank: %s    DA: %s",
        info.difficulty ~= nil and (diff_names[info.difficulty] or tostring(info.difficulty)) or "?",
        info.rank ~= nil and tostring(info.rank) .. "/9" or "?",
        info.da ~= nil and tostring(math.floor(info.da)) or "?")
    if info.play_time then
        local t = tonumber(info.play_time) or 0
        lines[#lines + 1] = string.format("Chapter time: %d:%02d", math.floor(t / 60), math.floor(t % 60))
    end
    local hist = state.re7_chapter_history or {}
    for idx = 2, math.min(#hist, 5) do
        lines[#lines + 1] = string.format("  was: %s", hist[idx].label)
    end

    local width = 4
    for _, l in ipairs(lines) do if #l > width then width = #l end end
    local row_h = 22
    local h = 20 + #lines * row_h + 10
    local x, y = state.re7_stack_take(h)
    state.re7_stack_fit(lines)
    local w = state.re7_stack.w

    local fill = d2d and d2d.fill_rect or (draw and draw.filled_rect)
    local text = nil
    if d2d then
        local hf = get_overlay_font(18, true)
        local vf = get_overlay_font(18, false)
        text = function(s, tx, ty, col, bold) d2d.text(bold and hf or vf, s, tx, ty, col) end
    elseif draw then
        text = function(s, tx, ty, col) draw.text(s, tx, ty, col) end
    end
    if not fill or not text then return end
    pcall(fill, x, y, w, h, 0xCC000000)
    pcall(fill, x, y, 4, h, 0xFFFFAA33)
    for i, l in ipairs(lines) do
        local col = (i == 1) and 0xFFFFCC66 or (l:match("^  was:") and 0xFF9999AA or 0xFFFFFFFF)
        pcall(text, l, x + 14, y + 6 + (i - 1) * row_h, col, i == 1)
    end
end

local function refresh_enemy_spawn_overlay()
    if IS_RE8 then
        refresh_enemy_spawn_overlay_re8()
        return
    end
    if IS_RE7 then
        state.refresh_enemy_spawn_overlay_re7()
        return
    end
    if IS_ONIMUSHA then
        om_refresh_enemy_spawn_overlay_fn()
        return
    end
    if IS_RE3 then
        r3_refresh_enemy_spawn_overlay_fn()
        return
    end

    local now = os.clock()
    local scene = get_scene()
    if not scene then
        state.enemy_spawn_entries = {}
        state.enemy_spawn_metrics = nil
        state.enemy_spawn_recent_despawns = {}
        state.enemy_spawn_active_by_guid = {}
        state.enemy_spawn_last_scan = now
        return
    end

    local scene_address = 0
    pcall(function()
        scene_address = scene:get_address()
    end)
    if state.enemy_spawn_scene_address ~= scene_address then
        state.enemy_spawn_scene_address = scene_address
        state.enemy_spawn_recent_despawns = {}
        state.enemy_spawn_active_by_guid = {}
        log_debug("Enemy spawn overlay scene changed; cleared cached spawn state.")
    end

    local character_manager = sdk.get_managed_singleton("app.CharacterManager")
    if not character_manager then
        state.enemy_spawn_entries = {}
        state.enemy_spawn_metrics = nil
        state.enemy_spawn_last_scan = now
        return
    end

    local observer_position = get_observer_position()
    local active_lookup = build_active_spawn_lookup(character_manager)
    local previous_active = state.enemy_spawn_active_by_guid or {}
    local despawn_cache = state.enemy_spawn_recent_despawns or {}

    for guid, entry in pairs(previous_active) do
        if not active_lookup[guid] then
            despawn_cache[guid] = {
                despawned_at = now,
                position = entry.position,
                hp = entry.hp,
                max_hp = entry.max_hp,
                pool_name = entry.pool_name,
            }
        end
    end

    for guid, _ in pairs(active_lookup) do
        despawn_cache[guid] = nil
    end

    for guid, entry in pairs(despawn_cache) do
        if not entry or (now - entry.despawned_at) > ENEMY_SPAWN_RECENT_DESPAWN_WINDOW then
            despawn_cache[guid] = nil
        end
    end

    local items = {}
    local seen_guids = {}
    for _, spawn_entry in ipairs(collect_spawn_data_entries(character_manager)) do
        local item = build_enemy_spawn_entry(
            spawn_entry.spawn_data,
            spawn_entry.context_id,
            active_lookup,
            observer_position,
            despawn_cache,
            now)
        if item then
            seen_guids[item.guid] = true
            items[#items + 1] = item
        end
    end

    for guid, active_entry in pairs(active_lookup) do
        if not seen_guids[guid] and active_entry.spawn_data then
            local item = build_enemy_spawn_entry(
                active_entry.spawn_data,
                managed_call(active_entry.spawn_data, "get_ContextID"),
                active_lookup,
                observer_position,
                despawn_cache,
                now)
            if item then
                items[#items + 1] = item
            end
        end
    end

    table.sort(items, function(a, b)
        if a.distance == b.distance then
            return tostring(a.spawn_name or "") < tostring(b.spawn_name or "")
        end
        return a.distance < b.distance
    end)

    local metrics = {
        total_spawns = #items,
        active_spawns = 0,
        inactive_spawns = 0,
        recent_despawns = 0,
        rejected_resume = 0,
        requested = 0,
        completed = 0,
        permitted = 0,
        waiting_cutscene = 0,
        pool = collect_enemy_pool_metrics(character_manager),
    }

    for _, item in ipairs(items) do
        if item.active then
            metrics.active_spawns = metrics.active_spawns + 1
        else
            metrics.inactive_spawns = metrics.inactive_spawns + 1
        end
        if item.recently_despawned then
            metrics.recent_despawns = metrics.recent_despawns + 1
        end
        if item.has_rejected_resume then
            metrics.rejected_resume = metrics.rejected_resume + 1
        end
        if item.requested_spawn then
            metrics.requested = metrics.requested + 1
        end
        if item.has_completed_spawn then
            metrics.completed = metrics.completed + 1
        end
        if item.has_permitted_spawn then
            metrics.permitted = metrics.permitted + 1
        end
        if item.waiting_cutscene_reset then
            metrics.waiting_cutscene = metrics.waiting_cutscene + 1
        end
    end

    local summary_log = string.format(
        "Enemy spawn overlay: spawns=%d active=%d inactive=%d pool_spare=%d pool_used=%d pool_orphaned=%d rejected=%d requested=%d completed=%d",
        metrics.total_spawns,
        metrics.active_spawns,
        metrics.inactive_spawns,
        metrics.pool.spare,
        metrics.pool.used,
        metrics.pool.orphaned,
        metrics.rejected_resume,
        metrics.requested,
        metrics.completed)
    if state.enemy_spawn_summary_log ~= summary_log then
        state.enemy_spawn_summary_log = summary_log
        log_debug(summary_log)
    end

    state.enemy_spawn_entries = items
    state.enemy_spawn_metrics = metrics
    state.enemy_spawn_recent_despawns = despawn_cache
    state.enemy_spawn_active_by_guid = active_lookup
    state.enemy_spawn_last_scan = now
end

local function maybe_refresh_enemy_spawn_overlay()
    if not cfg.show_enemy_spawn_overlay and not cfg.show_enemy_esp then
        return
    end

    if state.enemy_spawn_force_refresh then
        state.enemy_spawn_force_refresh = false
        local ok, err = pcall(refresh_enemy_spawn_overlay)
        if not ok then state.re7_espawn_dbg = { err = tostring(err) }; state.enemy_spawn_last_scan = os.clock() end
        return
    end

    if (os.clock() - state.enemy_spawn_last_scan) >= ENEMY_SPAWN_SCAN_INTERVAL then
        local ok, err = pcall(refresh_enemy_spawn_overlay)
        if not ok then state.re7_espawn_dbg = { err = tostring(err) }; state.enemy_spawn_last_scan = os.clock() end
    end
end

local function copy_to_clipboard(text)
    if not text or text == "" then
        return false
    end

    local copied = false
    pcall(function()
        if sdk and sdk.copy_to_clipboard then
            sdk.copy_to_clipboard(text)
            copied = true
        end
    end)
    if copied then
        return true
    end

    pcall(function()
        if imgui and imgui.set_clipboard then
            imgui.set_clipboard(text)
            copied = true
        end
    end)
    return copied
end

local function get_component_names(go)
    local address = 0
    pcall(function()
        address = go:get_address()
    end)
    if address ~= 0 and component_cache[address] then
        return component_cache[address]
    end

    local names = {}
    local seen = {}

    pcall(function()
        local components = go:call("get_Components")
        if not components then
            return
        end

        local elements = components:get_elements()
        if not elements then
            return
        end

        for _, component in ipairs(elements) do
            if not component then
                goto continue
            end

            local td = component:get_type_definition()
            if not td then
                goto continue
            end

            local name = td:get_full_name()
            if name and not seen[name] then
                seen[name] = true
                names[#names + 1] = name
            end

            ::continue::
        end
    end)

    if #names == 0 then
        local count = 0
        pcall(function()
            count = go:call("get_ComponentCount") or 0
        end)

        for i = 0, math.min(count - 1, 31) do
            pcall(function()
                local component = go:call("getComponent(System.Int32)", i)
                if not component then
                    return
                end

                local td = component:get_type_definition()
                if not td then
                    return
                end

                local name = td:get_full_name()
                if name and not seen[name] then
                    seen[name] = true
                    names[#names + 1] = name
                end
            end)
        end
    end

    if address ~= 0 then
        component_cache[address] = names
    end
    return names
end

local function get_component(go, component_type)
    if not go or not component_type then
        return nil
    end

    local component = nil
    pcall(function()
        component = go:call("getComponent(System.Type)", component_type)
    end)
    return component
end

local EXCLUDED_GIMMICK_COMPONENTS = {
    ["app.GmGlobalFlagSwitcher"] = true,
    ["app.GmMotionV2"] = true,
    ["app.GmSituationInteractable"] = true,
    ["app.GmStructureDataInteractable"] = true,
    ["app.GmStructureDataSwitcher"] = true,
}

local function is_static_object_name(name)
    if not name or name == "" then
        return true
    end
    if name:match("^sm%d+_") then
        return true
    end
    if name:match("^x%d+.*z%d+") then
        return true
    end
    if name:match("^StayRequester") or name:match("^Collider_") then
        return true
    end
    return false
end

local function classify_object(name, component_names)
    local include = false
    local kind = nil

    for _, component_name in ipairs(component_names) do
        if IS_RE3 then
            if component_name == "offline.gimmick.action.SetItem"
                or component_name == "offline.HandHeldItem" then
                include = true
                kind = kind or "Item"
            elseif component_name == "offline.EnemyController" then
                include = true
                kind = kind or "Enemy"
            elseif component_name == "offline.EnemySpawnController" then
                include = true
                kind = kind or "EnemySpawn"
            elseif component_name == "offline.ScenarioController" then
                include = true
                kind = kind or "Scenario"
            elseif component_name == "app.InteractDoor" or component_name == "app.DoorBehavior" then
                include = true
                kind = kind or "Door"
            elseif component_name:match("^app%.Interact") then
                include = true
                kind = kind or "Interact"
            end
        elseif IS_RE8 then
            if component_name == "app.ItemGetConfigure" or component_name == "app.InteractItemGet" then
                include = true
                kind = kind or "Item"
            elseif component_name == "app.InteractDoor" or component_name == "app.DoorBehavior" then
                include = true
                kind = kind or "Door"
            elseif component_name:match("^app%.Interact") then
                include = true
                kind = kind or "Interact"
            elseif component_name == "app.PropsConfigure" then
                include = true
                kind = kind or "Gimmick"
            elseif component_name == "app.SpawnZone" or component_name == "app.ConditionSpawnZone" then
                include = true
                kind = kind or "TriggerSpawn"
            elseif component_name == "app.KillZone" then
                include = true
                kind = kind or "TriggerKill"
            elseif component_name == "app.AwakeGenerateZone" then
                include = true
                kind = kind or "TriggerAwake"
            end
        else
            if component_name == "app.ItemCore" then
                include = true
                kind = kind or "Item"
            elseif component_name == "app.ItemSpawner" then
                include = true
                kind = kind or "Spawner"
            elseif component_name == "app.GimmickCore" then
                include = true
                if not kind or kind == "Gimmick" then
                    kind = "Gimmick"
                end
            elseif component_name:match("^app%.Gm") then
                include = true
                if not EXCLUDED_GIMMICK_COMPONENTS[component_name] then
                    kind = component_name:gsub("^app%.", "")
                else
                    if not kind or kind == "Gimmick" then
                        kind = "Gimmick"
                    end
                end
            end
        end

        if cfg.include_meshes and component_name == "via.render.Mesh" then
            include = true
            kind = kind or "Mesh"
        elseif cfg.include_meshes and component_name == "via.render.Light" then
            include = true
            kind = kind or "Light"
        elseif cfg.include_meshes and component_name == "via.Camera" then
            include = true
            kind = kind or "Camera"
        end
    end

    if not include and name and name:sub(1, 2) == "Gm" then
        include = true
        if not kind or kind == "Gimmick" then
            kind = "Gimmick"
        end
    end

    if not include and IS_RE8 and name and name:match("^em%d%d%d%d_?SpawnInfo") then
        include = true
        kind = "EnemySpawn"
    end

    if not include and is_biorand_name(name) then
        include = true
    end

    if not include and cfg.show_all_objects then
        if not (cfg.hide_static_objects and is_static_object_name(name)) then
            include = true
        end
    end

    return include, kind or "Object"
end

local function matches_filter(entry)
    local filter = cfg.filter
    if not filter or filter == "" then
        return true
    end

    local query = filter:lower()
    return entry.name:lower():find(query, 1, true)
        or entry.kind:lower():find(query, 1, true)
        or entry.guid:lower():find(query, 1, true)
        or entry.components:lower():find(query, 1, true)
end

local function matches_required_component(entry)
    local required_component = cfg.required_component
    if not required_component or required_component == "" then
        return true
    end

    return entry.components:lower():find(required_component:lower(), 1, true)
end

local function build_entry(go, xf, observer_position, options)
    options = options or {}
    if not go or not xf then
        return nil
    end

    local address = 0
    pcall(function()
        address = go:get_address()
    end)
    if address == 0 then
        return nil
    end

    local position = get_transform_position(xf)
    if not position then
        return nil
    end

    local object_name = "?"
    pcall(function()
        object_name = tostring(go:call("get_Name") or "?")
    end)

    local component_names = get_component_names(go)
    for _, hint in ipairs(options.component_hints or {}) do
        component_names[#component_names + 1] = hint
    end
    local include, kind = classify_object(object_name, component_names)
    local component_blob = table.concat(component_names, " ")
    if cfg.required_component ~= "" and component_blob:lower():find(cfg.required_component:lower(), 1, true) then
        include = true
    end
    if options.force_include then
        include = true
    end
    if not include then
        return nil
    end

    if options.kind then
        kind = options.kind
    end

    local spawn_owner = IS_RE8 and state.re8_spawn_owners and state.re8_spawn_owners[address] or nil
    if options.display_name and options.display_name ~= "" then
        object_name = options.display_name .. " (" .. object_name .. ")"
    elseif spawn_owner then
        object_name = spawn_owner.name .. " (" .. object_name .. ")"
    end

    local object_distance = distance(position, observer_position) or 0
    if not options.ignore_distance and cfg.max_distance > 0 and object_distance > cfg.max_distance then
        return nil
    end

    local entry = {
        key = string.format("%X", address),
        address = address,
        game_object = go,
        transform = xf,
        name = object_name,
        kind = kind,
        source = options.source or "Scene",
        guid = (spawn_owner and spawn_owner.guid ~= "" and spawn_owner.guid) or extract_guid(go),
        x = position.x,
        y = position.y,
        z = position.z,
        distance = object_distance,
        components = component_blob,
    }

    if not matches_filter(entry) then
        return nil
    end
    if not matches_required_component(entry) then
        return nil
    end

    return entry
end

local function append_item_entries(items, seen, observer_position)
    if IS_RE8 or IS_RE7 then
        return
    end

    local item_manager = sdk.get_managed_singleton("app.ItemManager")
    if not item_manager then
        return
    end

    local validate_items = item_manager:get_field("_ValidateCheckItems")
    if not validate_items then
        return
    end

    local count = 0
    pcall(function()
        count = validate_items:call("get_Count") or 0
    end)

    for i = 0, math.min(count - 1, 500) do
        pcall(function()
            local item = validate_items:call("get_Item", i)
            if not item then
                return
            end

            local go = item:call("get_GameObject")
            if not go then
                return
            end

            local address = go:get_address()
            if seen[address] then
                return
            end

            local xf = go:call("get_Transform")
            if not xf then
                return
            end

            local display_name = nil
            pcall(function()
                local item_id = item:call("get_ItemID")
                if not item_id then
                    return
                end

                local catalog = item_manager:get_field("_ItemCatalog")
                if not catalog then
                    return
                end

                local detail = catalog:call("getValue", item_id, nil)
                if not detail then
                    return
                end

                local message_id = detail:get_field("_NameMessageId")
                if not message_id or not message_get_method then
                    return
                end

                local text = message_get_method:call(nil, message_id)
                if text then
                    display_name = tostring(text):gsub("<[^>]+>", "")
                end
            end)

            local entry = build_entry(go, xf, observer_position, {
                force_include = true,
                kind = "Item",
                display_name = display_name,
                component_hints = { "app.ItemCore" },
                source = "ItemManager",
            })
            if entry then
                seen[address] = true
                items[#items + 1] = entry
            end
        end)
    end
end

state.re8_spawn_owner_types = {
    { type_name = "app.Spawn.EnemySpawnInfo", guid = "game_object" },
    { type_name = "app.Spawn.ItemSpawnInfo", guid = "my_guid" },
    { type_name = "app.Spawn.PropsSpawnInfo", guid = "game_object" },
}

state.re8_spawn_sheet_guid = function(spawn, spawn_go, guid_kind)
    local text = ""
    if guid_kind == "my_guid" then
        local my_guid = spawn:call("get_myGUID")
        text = my_guid and my_guid:call("ToString()") or ""
    else
        text = extract_guid(spawn_go)
    end
    text = text and tostring(text) or ""
    if text == "00000000-0000-0000-0000-000000000000" then
        return ""
    end
    return text
end

state.collect_re8_spawn_owners = function(owner_types)
    local owners = {}
    local scene = get_scene()
    if not scene then
        return owners
    end
    for _, owner_type in ipairs(owner_types or state.re8_spawn_owner_types) do
        pcall(function()
            local comps = scene:call("findComponents(System.Type)", sdk.typeof(owner_type.type_name))
            for i = 0, comps:call("get_Count") - 1 do
                pcall(function()
                    local spawn = comps:call("get_Item", i)
                    local instance = spawn:call("get_spawnInstance")
                    if instance then
                        local spawn_go = spawn:call("get_GameObject")
                        owners[instance:get_address()] = {
                            spawn = spawn,
                            is_enemy = owner_type.type_name == "app.Spawn.EnemySpawnInfo",
                            name = tostring(spawn_go:call("get_Name")),
                            guid = state.re8_spawn_sheet_guid(spawn, spawn_go, owner_type.guid),
                        }
                    end
                end)
            end
        end)
    end
    return owners
end

state.re8_spawn_owner_is_current = function(owner, address)
    local ok, current = pcall(function()
        local instance = owner.spawn:call("get_spawnInstance")
        return instance and instance:get_address() == address
    end)
    return ok and current
end

state.re8_enemy_owner_types = { state.re8_spawn_owner_types[1] }
state.re8_enemy_owner_of = function(address)
    local now = os.clock()
    local owners = state.re8_enemy_owners or {}
    local misses = state.re8_enemy_owner_misses or {}
    local owner = owners[address]
    local stale
    if owner then
        stale = not state.re8_spawn_owner_is_current(owner, address)
    else
        stale = now - (misses[address] or -math.huge) >= 5.0
    end
    if stale and now - (state.re8_enemy_owners_at or 0) >= 1.0 then
        owners = state.collect_re8_spawn_owners(state.re8_enemy_owner_types)
        state.re8_enemy_owners = owners
        state.re8_enemy_owners_at = now
        owner = owners[address]
        if not owner then
            misses[address] = now
            state.re8_enemy_owner_misses = misses
        end
        return owner
    end
    if stale then
        return nil
    end
    return owner
end

local function append_gimmick_entries(items, seen, observer_position)
    if IS_RE8 then
        state.re8_spawn_owners = state.collect_re8_spawn_owners()
    end
    if IS_RE8 or IS_RE7 then
        return
    end

    local gimmick_manager = sdk.get_managed_singleton("app.GimmickManager")
    if not gimmick_manager then
        return
    end

    local gimmick_db = gimmick_manager:get_field("_GimmickCoreDB")
    if not gimmick_db then
        return
    end

    local entries = gimmick_db:get_field("_entries")
    if not entries then
        return
    end

    local size = 0
    pcall(function()
        size = entries:call("get_size") or 0
    end)

    for i = 0, math.min(size - 1, 500) do
        pcall(function()
            local entry_data = entries:call("get_element", i)
            if not entry_data then
                return
            end

            local core = entry_data:get_field("value")
            if not core then
                return
            end

            local go = core:call("get_GameObject")
            if not go then
                return
            end

            local address = go:get_address()
            if seen[address] then
                return
            end

            local xf = go:call("get_Transform")
            if not xf then
                return
            end

            local entry = build_entry(go, xf, observer_position, {
                force_include = true,
                component_hints = { "app.GimmickCore" },
                source = "GimmickManager",
            })
            if entry then
                local is_done = nil
                pcall(function()
                    is_done = core:get_field("_IsDone")
                end)
                if is_done then
                    entry.name = entry.name .. " [DONE]"
                end
                seen[address] = true
                items[#items + 1] = entry
            end
        end)
    end
end

local function append_spawned_entries(items, seen, observer_position)
    for address, spawned in pairs(state.spawned_objects) do
        local go = spawned.game_object
        if not go or not sdk.is_managed_object(go) then
            state.spawned_objects[address] = nil
            state.pinned_addresses[address] = nil
            if state.last_spawned_address == address then
                state.last_spawned_address = nil
            end
        else
            local xf = nil
            pcall(function()
                xf = go:call("get_Transform")
            end)
            if not xf then
                state.spawned_objects[address] = nil
                state.pinned_addresses[address] = nil
                if state.last_spawned_address == address then
                    state.last_spawned_address = nil
                end
            elseif not seen[address] then
                local entry = build_entry(go, xf, observer_position, {
                    source = spawned.source or "Spawned",
                    display_name = spawned.display_name or "Placed Mesh",
                })
                if entry then
                    seen[address] = true
                    items[#items + 1] = entry
                end
            end
        end
    end
end

local refresh_objects
local maybe_refresh
do
    local WALK_NODES_PER_FRAME = 800

local function start_object_walk()
    local scene = get_scene()
    if not scene then
        state.items = {}
        state.selected = nil
        state.last_error = "No active scene."
        state.walk_active = false
        return
    end

    local observer_position = get_observer_position()
    if not observer_position then
        pcall(function()
            local cam = sdk.get_primary_camera()
            local go = cam and cam:call("get_GameObject")
            local xf = go and go:call("get_Transform")
            if xf then observer_position = xf:call("get_Position") end
        end)
    end
    local items = {}
    local seen = {}
    local scene_address = 0

    pcall(function()
        scene_address = scene:get_address()
    end)
    if state.scene_address ~= scene_address then
        component_cache = {}
        state.scene_address = scene_address
        state.spawn_template = nil
    end

    append_item_entries(items, seen, observer_position)
    append_gimmick_entries(items, seen, observer_position)
    append_spawned_entries(items, seen, observer_position)

    local stack = {}
    pcall(function()
        local first_xf = scene:call("get_FirstTransform")
        if first_xf then
            stack[#stack + 1] = first_xf
        end
    end)

    state.walk_active = true
    state.walk_stack = stack
    state.walk_seen_transforms = {}
    state.walk_seen_objects = seen
    state.walk_items = items
    state.walk_observer_position = observer_position
    state.walk_walked = 0
end

local function finish_object_walk()
    local items = state.walk_items

    table.sort(items, function(a, b)
        if a.distance == b.distance then
            return a.name < b.name
        end
        return a.distance < b.distance
    end)

    if #items > cfg.max_results then
        local trimmed = {}
        for i = 1, cfg.max_results do
            trimmed[#trimmed + 1] = items[i]
        end
        items = trimmed
    end

    state.items = items
    state.last_scan = os.clock()
    state.last_error = nil

    local selected = nil
    if state.selected_key then
        for _, item in ipairs(items) do
            if item.key == state.selected_key then
                selected = item
                break
            end
        end
    end
    if not selected then
        state.selected_key = nil
    end
    state.selected = selected

    state.walk_active = false
    state.walk_stack = nil
    state.walk_seen_transforms = nil
    state.walk_seen_objects = nil
    state.walk_items = nil
    state.walk_observer_position = nil
end

local function continue_object_walk(budget)
    if not state.walk_active then
        return
    end

    local stack = state.walk_stack
    local seen_transforms = state.walk_seen_transforms
    local seen = state.walk_seen_objects
    local items = state.walk_items
    local observer_position = state.walk_observer_position
    local max_walked = 50000

    while #stack > 0 and budget > 0 and state.walk_walked < max_walked do
        local current = stack[#stack]
        stack[#stack] = nil

        local current_address = 0
        pcall(function()
            current_address = current:get_address()
        end)

        if current_address ~= 0 and not seen_transforms[current_address] then
            seen_transforms[current_address] = true
            state.walk_walked = state.walk_walked + 1
            budget = budget - 1

            pcall(function()
                local go = current:call("get_GameObject")
                if not go then
                    return
                end

                local address = go:get_address()
                if seen[address] then
                    return
                end
                seen[address] = true

                local entry = build_entry(go, current, observer_position)
                if entry then
                    if state.is_tool_placed_name(entry.name) then
                        state.spawned_objects[address] = {
                            game_object = go,
                            kind = entry.kind,
                            source = "Scene",
                            display_name = entry.name,
                        }
                        state.pinned_addresses[address] = true
                    end
                    items[#items + 1] = entry
                end
            end)

            local next_transform = nil
            pcall(function()
                next_transform = current:call("get_Next")
            end)
            if next_transform and sdk.is_managed_object(next_transform) then
                stack[#stack + 1] = next_transform
            end

            if cfg.recursive then
                local child_transform = nil
                pcall(function()
                    child_transform = current:call("get_Child")
                end)
                if child_transform and sdk.is_managed_object(child_transform) then
                    stack[#stack + 1] = child_transform
                end
            end
        end
    end

    if #stack == 0 or state.walk_walked >= max_walked then
        finish_object_walk()
    end
end

refresh_objects = function()
    if IS_ONIMUSHA then
        om_refresh_objects_fn()
        return
    end
    start_object_walk()
    continue_object_walk(math.huge)
end

maybe_refresh = function()
    if IS_ONIMUSHA then
        if state.force_refresh then
            state.force_refresh = false
            om_refresh_objects_fn()
        end
        return
    end
    if not (cfg.show_objects or cfg.show_object_overlay or cfg.show_enemy_spawn_points) then
        return
    end

    if state.walk_active then
        continue_object_walk(WALK_NODES_PER_FRAME)
        return
    end

    if state.force_refresh then
        state.force_refresh = false
        refresh_objects()
        return
    end

    if not cfg.auto_refresh then
        return
    end

    if (os.clock() - state.last_scan) >= cfg.scan_interval then
        start_object_walk()
    end
end
end

local function refresh_level_flows_re8()
    local now = os.clock()
    local folder_td = sdk.find_type_definition("via.Folder")
    local scene = get_scene()
    if not scene or not folder_td or not scene_td then
        state.levelflows = {}
        state.enemy_spawn_zones = {}
        state.levelflow_last_scan = now
        return
    end

    if cfg.evlog_enabled then
        pcall(state.evlog.note_scene, scene)
    end

    local get_next = folder_td:get_method("get_Next")
    local get_child = folder_td:get_method("get_Child")
    local get_name = folder_td:get_method("get_Name")
    local get_active = folder_td:get_method("get_Active")
    local get_first_folder = scene_td:get_method("get_FirstFolder")
    if not (get_next and get_child and get_name and get_active and get_first_folder) then
        state.levelflows = {}
        state.enemy_spawn_zones = {}
        state.levelflow_last_scan = now
        return
    end

    local history = state.levelflow_state_history or {}
    local items = {}
    local flow_events = {}

    if level_flow_controller_rt then
        local components = nil
        pcall(function()
            components = scene:call("findComponents(System.Type)", level_flow_controller_rt)
        end)
        if components then
            local count = 0
            pcall(function()
                count = components:call("get_Count") or 0
            end)
            for i = 0, count - 1 do
                pcall(function()
                    local controller = components:call("get_Item", i)
                    if not controller then
                        return
                    end
                    local game_object = controller:call("get_GameObject")
                    if not game_object then
                        return
                    end
                    local name = tostring(game_object:call("get_Name") or "?")
                    local address = 0
                    pcall(function()
                        address = game_object:get_address()
                    end)
                    local state_text = get_level_flow_state_text(game_object)
                    local previous = history[address]
                    local same_name_previous = (previous and previous.name == name) and previous or nil
                    local changed_at = same_name_previous and same_name_previous.changed_at or now
                    if same_name_previous and same_name_previous.state_text ~= state_text then
                        changed_at = now
                    end
                    history[address] = { name = name, state_text = state_text, changed_at = changed_at }
                    items[#items + 1] = { name = name, state_text = state_text or "-", changed_at = changed_at }
                    if cfg.evlog_enabled and cfg.evlog_flow
                        and state_text ~= nil and state_text ~= "-" then
                        flow_events[#flow_events + 1] = {
                            name = name, state_text = state_text, previous = same_name_previous,
                        }
                    end
                end)
            end
        end
    end

    local node = nil
    pcall(function()
        node = get_first_folder:call(scene)
    end)
    local chapter = nil
    while node do
        local ok, nm = pcall(function()
            return get_name:call(node)
        end)
        if ok and nm == "Chapter" then
            chapter = node
            break
        end
        local ok2, nxt = pcall(function()
            return get_next:call(node)
        end)
        node = ok2 and nxt or nil
    end

    local zone_items = {}

    if chapter then
        local child = nil
        pcall(function()
            child = get_child:call(chapter)
        end)
        local active_chapter = nil
        while child do
            local ok, active = pcall(function()
                return get_active:call(child)
            end)
            if ok and active then
                active_chapter = child
            end
            local ok2, nxt = pcall(function()
                return get_next:call(child)
            end)
            child = ok2 and nxt or nil
        end

        if active_chapter then
            local chapter_name = nil
            pcall(function()
                chapter_name = get_name:call(active_chapter)
            end)
            chapter_name = tostring(chapter_name or "?")
            local prev = history[chapter_name]
            local changed_at = (prev and prev.state_text == "Active") and prev.changed_at or now
            history[chapter_name] = { state_text = "Active", changed_at = changed_at }
            items[#items + 1] = { name = chapter_name, state_text = "Active", changed_at = changed_at }

            local function walk(folder, depth)
                if depth > 8 then
                    return
                end
                local c = nil
                pcall(function()
                    c = get_child:call(folder)
                end)
                while c do
                    local ok, nm = pcall(function()
                        return get_name:call(c)
                    end)
                    if ok and nm and nm:match("_%d+$") then
                        local ok2, active = pcall(function()
                            return get_active:call(c)
                        end)
                        if ok2 and active and (nm:find("EnemySet") or nm:find("AnimalSet") or nm:match("^em%d%d%d%dPool")) then
                            local prev_entry = history[nm]
                            local flow_changed_at = (prev_entry and prev_entry.state_text == "Active")
                                and prev_entry.changed_at or now
                            history[nm] = { state_text = "Active", changed_at = flow_changed_at }
                            zone_items[#zone_items + 1] = { name = nm, state_text = "Active", changed_at = flow_changed_at }
                        end
                    end
                    walk(c, depth + 1)
                    local ok3, nxt = pcall(function()
                        return get_next:call(c)
                    end)
                    c = ok3 and nxt or nil
                end
            end
            walk(active_chapter, 0)

            if json and #zone_items > 0
                and (cfg.show_levelflow_overlay or cfg.show_enemy_spawn_zone_overlay) then
                local recorded = state.enemy_spawn_profile[chapter_name] or {}
                local seen = {}
                for _, nm in ipairs(recorded) do
                    seen[nm] = true
                end
                local changed = false
                for _, zi in ipairs(zone_items) do
                    if not seen[zi.name] then
                        seen[zi.name] = true
                        recorded[#recorded + 1] = zi.name
                        changed = true
                    end
                end
                if changed then
                    table.sort(recorded)
                    state.enemy_spawn_profile[chapter_name] = recorded
                    pcall(json.dump_file, "biorand_enemy_spawn_set_profile.json", state.enemy_spawn_profile)
                end
            end
        end
    end

    table.sort(items, function(a, b)
        local a_main = is_main_levelflow_name(a.name)
        local b_main = is_main_levelflow_name(b.name)
        if a_main ~= b_main then
            return a_main
        end
        return tostring(a.name or ""):lower() < tostring(b.name or ""):lower()
    end)
    table.sort(zone_items, function(a, b)
        return tostring(a.name or ""):lower() < tostring(b.name or ""):lower()
    end)

    state.levelflows = items
    state.enemy_spawn_zones = zone_items
    state.levelflow_state_history = history
    state.levelflow_last_scan = now

    if #flow_events > 0 then
        local snapshot = state.evlog.active_flows_text(items)
        for _, ev in ipairs(flow_events) do
            pcall(state.evlog.note_flow, ev.name, ev.state_text, ev.previous, snapshot)
        end
    end
    if cfg.evlog_enabled and cfg.evlog_area_zones then
        pcall(state.evlog.note_zones, zone_items)
    end
    if cfg.evlog_enabled then
        state.evlog.flow_baselined = true
    end
end

local function refresh_level_flows()
    if IS_RE8 then
        refresh_level_flows_re8()
        return
    end
    if IS_RE7 then
        state.refresh_level_flows_re7()
        return
    end
    if IS_RE3 then
        r3_refresh_level_flows_fn()
        return
    end

    local now = os.clock()
    local scene = get_scene()
    if not scene then
        state.levelflows = {}
        state.levelflow_state_history = {}
        state.levelflow_last_scan = now
        return
    end

    local scene_address = 0
    pcall(function()
        scene_address = scene:get_address()
    end)
    if state.levelflow_scene_address ~= scene_address then
        state.levelflow_scene_address = scene_address
        state.levelflow_state_history = {}
        log_debug("Level flow overlay scene changed; cleared cached states.")
    end

    if not level_flow_controller_rt then
        state.levelflows = {}
        state.levelflow_last_scan = now
        return
    end

    local components = nil
    pcall(function()
        components = scene:call("findComponents(System.Type)", level_flow_controller_rt)
    end)
    if not components then
        state.levelflows = {}
        state.levelflow_last_scan = now
        return
    end

    local count = 0
    pcall(function()
        count = components:call("get_Count") or 0
    end)

    local items = {}
    local history = {}
    for i = 0, count - 1 do
        pcall(function()
            local controller = components:call("get_Item", i)
            if not controller then
                return
            end

            local game_object = controller:call("get_GameObject")
            if not game_object then
                return
            end

            local name = tostring(game_object:call("get_Name") or "?")
            local address = 0
            pcall(function()
                address = game_object:get_address()
            end)

            local state_text = get_level_flow_state_text(game_object)
            local previous = state.levelflow_state_history[address]
            local changed_at = previous and previous.changed_at or 0
            if previous and previous.state_text ~= state_text then
                changed_at = now
                log_debug(string.format(
                    "Level flow state changed: %s (%s -> %s)",
                    name,
                    tostring(previous.state_text or "-"),
                    tostring(state_text or "-")))
            end

            history[address] = {
                state_text = state_text,
                changed_at = changed_at,
            }
            items[#items + 1] = {
                name = name,
                state_text = state_text or "-",
                changed_at = changed_at,
            }
        end)
    end

    table.sort(items, function(a, b)
        local a_main = is_main_levelflow_name(a.name)
        local b_main = is_main_levelflow_name(b.name)
        if a_main ~= b_main then
            return a_main
        end
        local a_name = tostring(a.name or ""):lower()
        local b_name = tostring(b.name or ""):lower()
        if a_name == b_name then
            return tostring(a.state_text or "") < tostring(b.state_text or "")
        end
        return a_name < b_name
    end)

    state.levelflows = items
    state.levelflow_state_history = history
    state.levelflow_last_scan = now
end

local function maybe_refresh_level_flows()
    if IS_ONIMUSHA then
        return
    end
    local evlog_wants_flow = IS_RE8 and cfg.evlog_enabled and (cfg.evlog_flow or cfg.evlog_area_zones)
    local overlays_want_flow = cfg.show_levelflow_overlay or cfg.show_enemy_spawn_zone_overlay
    if not (overlays_want_flow or evlog_wants_flow) then
        return
    end

    if state.levelflow_force_refresh then
        state.levelflow_force_refresh = false
        refresh_level_flows()
        return
    end

    local interval = LEVELFLOW_SCAN_INTERVAL
    if (not overlays_want_flow) and evlog_wants_flow then
        interval = 1.0
    end
    if (os.clock() - state.levelflow_last_scan) >= interval then
        refresh_level_flows()
    end
end

local function call_transform_method(xf, method_name, method, value)
    if method then
        local ok, err = pcall(method.call, method, xf, value)
        if ok then
            return true
        end
        log_warn(method_name .. " failed: " .. tostring(err))
    end

    if transform_td then
        local ok, err = pcall(sdk.call_native_func, xf, transform_td, method_name, value)
        if ok then
            return true
        end
        log_warn(method_name .. " native call failed: " .. tostring(err))
    end

    return false
end

local function force_mesh_on_go(go)
    local mesh = get_component(go, mesh_rt)
    if not mesh then
        return
    end

    pcall(function() mesh:call("set_ForceWarp", true) end)
    pcall(function() mesh:call("set_ForceDynamicMesh", true) end)
    pcall(function() mesh:call("set_StaticMesh", false) end)
end

local function prepare_game_object_for_move(go)
    if not go then
        return
    end

    force_mesh_on_go(go)

    local rigidbody_set = get_component(go, rigidbody_set_rt)
    if rigidbody_set then
        pcall(function() rigidbody_set:call("set_Enabled", false) end)
    end

    local gimmick_controller = get_component(go, gimmick_dynamic_prefab_controller_rt)
    if gimmick_controller then
        pcall(function() gimmick_controller:call("set_Enabled", false) end)
    end

    local dynamics_prop = get_component(go, dynamics_prop_object_rt)
    if dynamics_prop then
        pcall(function() dynamics_prop:call("set_Enabled", false) end)
    end

    local colliders = get_component(go, colliders_rt)
    if colliders then
        pcall(function() colliders:call("set_Static", false) end)
        pcall(function() colliders:call("updatePose") end)
    end

    local character_controller = get_component(go, character_controller_rt)
    if character_controller then
        pcall(function() character_controller:call("warp") end)
    end
end

local function prepare_transform_tree_for_move(xf, depth)
    if not xf or depth > 5 then
        return
    end

    local child = nil
    pcall(function()
        child = xf:call("get_Child")
    end)

    local count = 0
    while child and count < 50 do
        count = count + 1

        pcall(function()
            local child_go = child:call("get_GameObject")
            if child_go then
                prepare_game_object_for_move(child_go)
            end
        end)

        prepare_transform_tree_for_move(child, depth + 1)

        local next_child = nil
        pcall(function()
            next_child = child:call("get_Next")
        end)
        child = next_child
    end
end

local function refresh_child_transforms(xf, depth)
    if not xf or depth > 5 then
        return
    end

    local child = nil
    pcall(function()
        child = xf:call("get_Child")
    end)

    local count = 0
    while child and count < 50 do
        count = count + 1

        pcall(function()
            local local_position = child:call("get_LocalPosition")
            if local_position then
                call_transform_method(child, "set_LocalPosition", set_local_position_method, local_position)
            end
        end)

        refresh_child_transforms(child, depth + 1)

        local next_child = nil
        pcall(function()
            next_child = child:call("get_Next")
        end)
        child = next_child
    end
end

local function move_direct_children_by_delta(xf, dx, dy, dz)
    if not xf then
        return
    end

    local child = nil
    pcall(function()
        child = xf:call("get_Child")
    end)

    local count = 0
    while child and count < 50 do
        count = count + 1

        pcall(function()
            local child_position = child:call("get_Position")
            if child_position then
                call_transform_method(
                    child,
                    "set_Position",
                    set_position_method,
                    Vector3f.new(child_position.x + dx, child_position.y + dy, child_position.z + dz))
            end

            local local_position = child:call("get_LocalPosition")
            if local_position then
                call_transform_method(child, "set_LocalPosition", set_local_position_method, local_position)
            end
        end)

        local next_child = nil
        pcall(function()
            next_child = child:call("get_Next")
        end)
        child = next_child
    end
end

local function collect_mesh_descendants(xf, depth, out)
    if not xf or depth > 5 then
        return
    end

    local child = nil
    pcall(function()
        child = xf:call("get_Child")
    end)

    local count = 0
    while child and count < 100 do
        count = count + 1

        pcall(function()
            local child_go = child:call("get_GameObject")
            if child_go and get_component(child_go, mesh_rt) then
                local child_position = get_transform_position(child)
                if child_position then
                    out[#out + 1] = {
                        xf = child,
                        go = child_go,
                        x = child_position.x,
                        y = child_position.y,
                        z = child_position.z,
                    }
                end
            end
        end)

        collect_mesh_descendants(child, depth + 1, out)

        local next_child = nil
        pcall(function()
            next_child = child:call("get_Next")
        end)
        child = next_child
    end
end

local function collect_mesh_child_entries(xf, depth, out)
    if not xf or depth > 20 or #out >= 256 then
        return
    end

    local child = nil
    pcall(function()
        child = xf:call("get_Child")
    end)

    local count = 0
    while child and count < 100 and #out < 256 do
        count = count + 1

        pcall(function()
            local child_go = child:call("get_GameObject")
            local child_mesh = child_go and get_component(child_go, mesh_rt) or nil
            if child_go and child_mesh then
                local child_name = "?"
                pcall(function()
                    child_name = tostring(child_go:call("get_Name") or "?")
                end)
                out[#out + 1] = {
                    go = child_go,
                    xf = child,
                    mesh = child_mesh,
                    name = child_name,
                    depth = depth + 1,
                }
            end
        end)

        collect_mesh_child_entries(child, depth + 1, out)

        local next_child = nil
        pcall(function()
            next_child = child:call("get_Next")
        end)
        child = next_child
    end
end

local function copy_component_fields(template_component, target_component)
    if not template_component or not target_component then
        return false
    end

    local ok_tdef, tdef = pcall(function()
        return template_component:get_type_definition()
    end)
    if not ok_tdef or not tdef then
        return false
    end

    local ok_fields, fields = pcall(function()
        return tdef:get_fields()
    end)
    if not ok_fields or not fields then
        return false
    end

    local copied = false
    for _, field in ipairs(fields) do
        pcall(function()
            if not field:is_static() then
                local field_name = field:get_name()
                local value = template_component:get_field(field_name)
                if value ~= nil then
                    target_component:set_field(field_name, value)
                    copied = true
                end
            end
        end)
    end

    return copied
end

local function find_mesh_template_in_object(go, xf)
    if not go or not xf then
        return nil, nil, nil
    end

    local direct_mesh = get_component(go, mesh_rt)
    if direct_mesh then
        return go, xf, direct_mesh
    end

    local mesh_children = {}
    collect_mesh_child_entries(xf, 0, mesh_children)
    if #mesh_children == 0 then
        return nil, nil, nil
    end

    return mesh_children[1].go, mesh_children[1].xf, mesh_children[1].mesh
end

local function get_active_spawn_template()
    local template = state.spawn_template
    if template and template.scene_address == state.scene_address then
        local template_go = template.game_object
        local template_xf = template.transform
        local template_mesh = template.mesh_component
        if sdk.is_managed_object(template_go) and sdk.is_managed_object(template_xf) and sdk.is_managed_object(template_mesh) then
            return template_go, template_xf, template_mesh
        end
        state.spawn_template = nil
    end

    return nil, nil, nil
end

local function set_spawn_template_from_selected()
    local entry = state.selected
    if not entry or not entry.game_object or not entry.transform then
        log_warn("Spawn template ignored: no selected object")
        return false
    end

    local template_go, template_xf, template_mesh = find_mesh_template_in_object(entry.game_object, entry.transform)
    if not template_mesh then
        log_warn("Spawn template ignored: selected object has no mesh descendants")
        return false
    end

    local mesh_name = "?"
    pcall(function()
        mesh_name = tostring(template_go:call("get_Name") or "?")
    end)
    state.spawn_template = {
        scene_address = state.scene_address,
        game_object = template_go,
        transform = template_xf,
        mesh_component = template_mesh,
        source_name = entry.name,
        mesh_name = mesh_name,
    }
    log_info("Spawn template set from " .. tostring(entry.name) .. " using mesh " .. tostring(mesh_name))
    show_status_message("Copied Gimmick Mesh")
    return true
end

local function format_transform_csv(xf)
    if not xf then
        return nil
    end

    local position = nil
    local euler = nil

    pcall(function()
        position = xf:call("get_Position")
    end)
    pcall(function()
        euler = xf:call("get_LocalEulerAngle")
    end)

    if not position or not euler then
        return nil
    end

    return string.format(
        "%.2f\t%.2f\t%.2f\t%.2f\t%.2f\t%.2f",
        normalize_display_number(position.x),
        normalize_display_number(position.y),
        normalize_display_number(position.z),
        normalize_display_number(math.deg(euler.x or 0)),
        normalize_display_number(math.deg(euler.y or 0)),
        normalize_display_number(math.deg(euler.z or 0))
    )
end

local function copy_selected_transform(entry)
    if not entry or not entry.transform then
        return false
    end

    if IS_RE8 and state.re8_is_drawer_item(entry) then
        show_status_message("Copy the chest or case, not the item inside it")
        return false
    end

    local text = format_transform_csv(state.re8_sheet_transform(entry))
    if not text then
        return false
    end

    if copy_to_clipboard(text) then
        log_info("Copied placement CSV for " .. tostring(entry.name))
        show_status_message("Copied CSV to clipboard")
        return true
    end
    return false
end

local function copy_player_transform()
    local position = nil
    local euler = nil

    if IS_RE8 then
        pcall(function()
            local _, xf = state.capture_find_player()
            if not xf then
                return
            end
            position = xf:call("get_Position")
            euler = xf:call("get_LocalEulerAngle")
        end)
    elseif IS_RE7 then
        pcall(function()
            local _, xf = state.get_re7_player()
            if not xf then
                return
            end
            position = xf:call("get_Position")
            euler = xf:call("get_LocalEulerAngle")
        end)
    elseif IS_RE3 then
        pcall(function()
            local _, xf = state.get_r3_player()
            if not xf then
                return
            end
            position = xf:call("get_Position")
            euler = xf:call("get_LocalEulerAngle")
        end)
    else
        pcall(function()
            local character_manager = sdk.get_managed_singleton("app.CharacterManager")
            if not character_manager then
                return
            end

            local player_context = character_manager:call("getPlayerContextRef")
            if not player_context then
                player_context = character_manager:call("get_PlayerContextFast")
            end
            if not player_context then
                return
            end

            local game_object = player_context:call("get_GameObject")
            if not game_object then
                return
            end

            local xf = game_object:call("get_Transform")
            if not xf then
                return
            end

            position = xf:call("get_Position")
            euler = xf:call("get_LocalEulerAngle")
        end)
    end

    if not position or not euler then
        log_warn("Copy ignored: player transform not found")
        show_status_message("Player position not found")
        return false
    end

    local x = normalize_display_number(math.floor(position.x * 100 + 0.5) / 100)
    local y = normalize_display_number(math.floor(position.y * 100 + 0.5) / 100)
    local z = normalize_display_number(math.floor(position.z * 100 + 0.5) / 100)
    local yaw = normalize_display_number(math.floor(math.deg(euler.y or 0) * 100 + 0.5) / 100)

    local text = IS_RE8
        and string.format("%.2f\t%.2f\t%.2f\t%.2f", x, y, z, yaw)
        or string.format("%.2f\t%.2f\t%.2f\t0.00\t%.2f\t0.00", x, y, z, yaw)
    if copy_to_clipboard(text) then
        log_info("Copied player position CSV: " .. text)
        show_status_message("Copied player position to clipboard")
        return true
    end
    return false
end

local function safe_field_string(obj, field_name)
    local value = nil
    local ok = pcall(function()
        value = obj:get_field(field_name)
    end)
    if not ok then
        return "<error>"
    end
    if value == nil then
        return "nil"
    end
    return tostring(value)
end


local function log_mesh_debug(label, go, mesh_component)
    if not go then
        log_info(label .. " go=nil")
        return
    end

    local name = "?"
    local position = nil
    pcall(function()
        name = tostring(go:call("get_Name") or "?")
    end)
    pcall(function()
        local xf = go:call("get_Transform")
        if xf then
            position = xf:call("get_Position")
        end
    end)

    local parts = {
        "name=" .. name,
        "components=" .. table.concat(get_component_names(go), ","),
    }

    if position then
        parts[#parts + 1] = string.format("pos=%.3f,%.3f,%.3f", position.x or 0, position.y or 0, position.z or 0)
    end

    if mesh_component then
        parts[#parts + 1] = "mesh_component=" .. tostring(mesh_component)
        parts[#parts + 1] = "Enabled=" .. safe_field_string(mesh_component, "Enabled")
        parts[#parts + 1] = "Mesh=" .. safe_field_string(mesh_component, "Mesh")
        parts[#parts + 1] = "Material=" .. safe_field_string(mesh_component, "Material")
        parts[#parts + 1] = "StaticMesh=" .. safe_field_string(mesh_component, "StaticMesh")
        parts[#parts + 1] = "SharedSkeleton=" .. safe_field_string(mesh_component, "SharedSkeleton")
        parts[#parts + 1] = "SharedSkeletonGameObject=" .. safe_field_string(mesh_component, "SharedSkeletonGameObject")
        parts[#parts + 1] = "DrawDefault=" .. safe_field_string(mesh_component, "DrawDefault")
        parts[#parts + 1] = "DrawShadowCast=" .. safe_field_string(mesh_component, "DrawShadowCast")
        local ok_mat_num, mat_num = pcall(function()
            return mesh_component:call("get_MaterialNum")
        end)
        if ok_mat_num then
            parts[#parts + 1] = "MaterialNum=" .. tostring(mat_num)
        end
    else
        parts[#parts + 1] = "mesh_component=nil"
    end

    log_info(label .. " " .. table.concat(parts, " | "))
end

local function copy_property_via_methods(source, target, property_name)
    local ok_get, value = pcall(function()
        return source:call("get_" .. property_name)
    end)
    if not ok_get or value == nil then
        return false
    end

    local ok_set = pcall(function()
        target:call("set_" .. property_name, value)
    end)
    return ok_set
end

local function copy_property_via_named_methods(source, target, getter_name, setter_name)
    local ok_get, value = pcall(function()
        return source:call(getter_name)
    end)
    if not ok_get or value == nil then
        return false
    end

    local ok_set = pcall(function()
        target:call(setter_name, value)
    end)
    return ok_set
end

local function copy_mesh_material_slots(source, target)
    local ok_count, count = pcall(function()
        return source:call("get_MaterialNum")
    end)
    if not ok_count or not count then
        return 0, 0
    end

    local copied = 0
    pcall(function()
        target:call("set_MaterialNum", count)
    end)

    for i = 0, count - 1 do
        local ok_mat, material = pcall(function()
            return source:call("getMaterial", i)
        end)
        if ok_mat and material then
            local ok_set = pcall(function()
                target:call("setMaterial", i, material)
            end)
            if ok_set then
                copied = copied + 1
            end
        end

        local ok_name, material_name = pcall(function()
            return source:call("getMaterialName", i)
        end)
        if ok_name and material_name then
            pcall(function()
                target:call("setMaterialName", i, material_name)
            end)
        end
    end

    return copied, count
end

local function copy_mesh_component(source, target)
    copy_component_fields(source, target)

    local copied_properties = {}
    for _, property_name in ipairs({
        "Mesh",
        "Material",
        "Enabled",
        "StaticMesh",
        "SharedSkeleton",
        "DrawDefault",
        "DrawShadowCast",
        "LodLevel",
    }) do
        if copy_property_via_methods(source, target, property_name) then
            copied_properties[#copied_properties + 1] = property_name
        end
    end

    if copy_property_via_named_methods(source, target, "getMesh", "setMesh") then
        copied_properties[#copied_properties + 1] = "Mesh(getMesh/setMesh)"
    end
    if copy_property_via_named_methods(source, target, "getMaterial", "setMaterial") then
        copied_properties[#copied_properties + 1] = "Material(getMaterial/setMaterial)"
    end

    local copied_materials, total_materials = copy_mesh_material_slots(source, target)
    local updated = pcall(function()
        target:call("update")
    end)

    log_info(string.format(
        "Spawn mesh method copy: props=%s materials=%d/%d update=%s",
        (#copied_properties > 0 and table.concat(copied_properties, ",") or "<none>"),
        copied_materials,
        total_materials,
        tostring(updated)
    ))
end

local function get_parent_name(xf)
    local parent = nil
    pcall(function()
        parent = xf:call("get_Parent")
    end)
    if not parent then
        return nil
    end

    local name = "?"
    pcall(function()
        local parent_go = parent:call("get_GameObject")
        if parent_go then
            name = tostring(parent_go:call("get_Name") or "?")
        end
    end)
    return name
end

local function detach_transform_from_parent(xf)
    if not xf then
        return
    end

    local parent_before = get_parent_name(xf)
    if parent_before then
        log_info("Spawn parent before detach: " .. tostring(parent_before))
    else
        log_info("Spawn parent before detach: <nil>")
    end

    pcall(function()
        xf:call("set_Parent", nil)
    end)

    local parent_after = get_parent_name(xf)
    if parent_after then
        log_info("Spawn parent after detach: " .. tostring(parent_after))
    else
        log_info("Spawn parent after detach: <nil>")
    end
end

local function create_game_object(name, component_type_names)
    if not game_object_create_method then
        log_error("Spawn failed: via.GameObject.create(System.String) not found")
        return nil, nil
    end

    local game_object = nil
    local transform = nil

    pcall(function()
        game_object = game_object_create_method:call(nil, name)
        if not game_object then
            log_error("Spawn failed: via.GameObject.create(System.String) returned nil")
            return
        end

        pcall(function()
            game_object:add_ref()
        end)

        game_object:call(".ctor")
        transform = game_object:call("get_Transform")

        for _, component_type_name in ipairs(component_type_names or {}) do
            local component_td = sdk.find_type_definition(component_type_name)
            if component_td then
                local component = game_object:call("createComponent(System.Type)", component_td:get_runtime_type())
                if component then
                    pcall(function()
                        component:add_ref()
                    end)
                    component:call(".ctor()")
                else
                    log_warn("Spawn warning: createComponent returned nil for " .. component_type_name)
                end
            else
                log_warn("Spawn warning: type definition not found for " .. component_type_name)
            end
        end
    end)

    return game_object, transform
end

destroy_game_object = function(go)
    if not go or not sdk.is_managed_object(go) then
        return false
    end

    local ok = pcall(function()
        go:call("destroy", go)
    end)
    return ok
end

local function destroy_all_biorand_objects()
    local targets = {}
    local seen = {}

    for address, spawned in pairs(state.spawned_objects) do
        local go = spawned.game_object
        if go and sdk.is_managed_object(go) and not seen[address] then
            seen[address] = true
            targets[#targets + 1] = {
                address = address,
                game_object = go,
            }
        end
    end

    local scene = get_scene()
    if scene then
        local stack = {}
        local walked = 0
        local max_walked = 50000
        local seen_transforms = {}

        pcall(function()
            local first_xf = scene:call("get_FirstTransform")
            if first_xf then
                stack[#stack + 1] = first_xf
            end
        end)

        while #stack > 0 and walked < max_walked do
            local current = stack[#stack]
            stack[#stack] = nil

            local current_address = 0
            pcall(function()
                current_address = current:get_address()
            end)

            if current_address ~= 0 and not seen_transforms[current_address] then
                seen_transforms[current_address] = true
                walked = walked + 1

                pcall(function()
                    local go = current:call("get_GameObject")
                    if not go then
                        return
                    end

                    local address = go:get_address()
                    local name = tostring(go:call("get_Name") or "")
                    if address ~= 0 and not seen[address] and state.is_tool_placed_name(name) then
                        seen[address] = true
                        targets[#targets + 1] = {
                            address = address,
                            game_object = go,
                        }
                    end
                end)

                local next_transform = nil
                pcall(function()
                    next_transform = current:call("get_Next")
                end)
                if next_transform and sdk.is_managed_object(next_transform) then
                    stack[#stack + 1] = next_transform
                end

                local child_transform = nil
                pcall(function()
                    child_transform = current:call("get_Child")
                end)
                if child_transform and sdk.is_managed_object(child_transform) then
                    stack[#stack + 1] = child_transform
                end
            end
        end
    end

    local removed = 0
    for _, target in ipairs(targets) do
        local ok = pcall(function()
            target.game_object:call("destroy", target.game_object)
        end)
        if ok then
            removed = removed + 1
        end
        if state.last_spawned_address == target.address then
            state.last_spawned_address = nil
        end
        state.spawned_objects[target.address] = nil
        state.pinned_addresses[target.address] = nil
    end

    state.selected = nil
    state.selected_key = nil
    state.force_refresh = true
    log_info("Removed " .. tostring(removed) .. " BioRand placed meshes")
end

local function build_spawned_entry_from_record(address, spawned)
    if not spawned or not spawned.game_object or not sdk.is_managed_object(spawned.game_object) then
        return nil
    end

    local go = spawned.game_object
    local xf = nil
    pcall(function()
        xf = go:call("get_Transform")
    end)
    if not xf then
        return nil
    end

    local entry = build_entry(go, xf, get_observer_position(), {
        force_include = true,
        ignore_distance = true,
        source = spawned.source or "Spawned",
        display_name = spawned.display_name or "Placed Mesh",
    })
    if entry then
        return entry
    end

    local position = get_transform_position(xf) or Vector3f.new(0, 0, 0)
    return {
        key = string.format("%X", address),
        address = address,
        game_object = go,
        transform = xf,
        name = tostring(go:call("get_Name") or spawned.display_name or "Placed Mesh"),
        kind = spawned.kind or "Object",
        source = spawned.source or "Spawned",
        guid = "",
        x = position.x or 0,
        y = position.y or 0,
        z = position.z or 0,
        distance = 0,
        components = "",
    }
end

local function select_entry(entry)
    if not entry then
        state.selected = nil
        state.selected_key = nil
        return false
    end

    state.selected = entry
    state.selected_key = entry.key
    return true
end

local function destroy_selected_object()
    local entry = state.selected
    if not entry or not entry.game_object then
        log_warn("Delete ignored: no selected object")
        return false
    end

    local address = entry.address
    local is_spawned = address and state.spawned_objects[address] ~= nil
    if not is_spawned and not state.is_tool_placed_name(entry.name) then
        log_warn("Delete ignored: selected object is not a BioRand placed object")
        return false
    end

    local ok = pcall(function()
        entry.game_object:call("destroy", entry.game_object)
    end)
    if not ok then
        log_warn("Delete failed for " .. tostring(entry.name))
        return false
    end

    state.spawned_objects[address] = nil
    state.pinned_addresses[address] = nil
    if state.last_spawned_address == address then
        state.last_spawned_address = nil
    end
    select_entry(nil)
    state.force_refresh = true
    log_info("Deleted " .. tostring(entry.name))
    return true
end

local function get_cycle_entries()
    if #state.items == 0 or state.last_scan == 0 then
        refresh_objects()
    end

    local entries = {}

    if #state.items > 0 then
        for _, item in ipairs(state.items) do
            entries[#entries + 1] = item
        end
    end

    if #entries > 0 then
        return entries
    end

    local spawned_entries = {}
    for address, spawned in pairs(state.spawned_objects) do
        local entry = build_spawned_entry_from_record(address, spawned)
        if entry then
            spawned_entries[#spawned_entries + 1] = {
                entry = entry,
                order = spawned.order or 0,
            }
        end
    end

    table.sort(spawned_entries, function(a, b)
        if a.order == b.order then
            return a.entry.name < b.entry.name
        end
        return a.order < b.order
    end)

    for _, item in ipairs(spawned_entries) do
        entries[#entries + 1] = item.entry
    end
    return entries
end

local function cycle_selected_entry(direction)
    local entries = get_cycle_entries()
    if #entries == 0 then
        log_warn("Cycle ignored: no selectable objects")
        return false
    end

    local index = 1
    if state.selected_key then
        for i, entry in ipairs(entries) do
            if entry.key == state.selected_key then
                index = i
                break
            end
        end
    end

    if direction < 0 then
        index = ((index - 2) % #entries) + 1
    else
        index = (index % #entries) + 1
    end

    local entry = entries[index]
    select_entry(entry)
    log_info("Selected " .. tostring(entry.name))
    return true
end

local function move_selected_to_placement_point()
    local entry = state.selected
    if not entry or not entry.transform then
        log_warn("Placement move ignored: no selected object")
        return false
    end

    local observer_position, raw_spawn_position = get_default_placement_position()
    local spawn_position = snap_placement_position(raw_spawn_position)
    local facing_yaw = snap_placement_yaw(calculate_yaw_towards(spawn_position, observer_position))
    defer(function()
        if apply_position(entry.transform, spawn_position.x, spawn_position.y, spawn_position.z, entry.game_object) then
            apply_local_euler(entry.transform, 0, facing_yaw, 0, entry.game_object)
            log_info(string.format("Moved %s to %.3f, %.3f, %.3f", entry.name, spawn_position.x, spawn_position.y,
                spawn_position.z))
            refresh_selected_entry()
            state.force_refresh = true
        end
    end)
    return true
end

local function toggle_precise_mode()
    cfg.precise_mode = not cfg.precise_mode
    cfg_save()
    log_info("Placement mode: " .. (cfg.precise_mode and "Precise" or "Normal"))
end

local function spawn_placeable_object()
    local template_root = nil
    local template_go, template_xf, template_mesh = get_active_spawn_template()
    if not template_mesh then
        log_warn("Spawn ignored: no template set. Select an object and press Numpad * first")
        return nil
    end

    local observer_position, raw_spawn_position = get_default_placement_position()
    local spawn_position = snap_placement_position(raw_spawn_position)

    state.spawn_index = state.spawn_index + 1
    local object_name = string.format("BioRand_PlacedMesh_%03d", state.spawn_index)

    local game_object, transform = create_game_object(object_name, { "via.render.Mesh" })
    local mesh_component = nil

    if not game_object then
        destroy_game_object(template_root)
        return nil
    end
    if not transform then
        log_error("Spawn failed: created object has no transform")
        destroy_game_object(template_root)
        return nil
    end

    detach_transform_from_parent(transform)
    pcall(function()
        transform:set_position(spawn_position, true)
    end)
    local facing_yaw = snap_placement_yaw(calculate_yaw_towards(spawn_position, observer_position))

    mesh_component = get_component(game_object, mesh_rt)
    if mesh_component then
        log_info("Using selected spawn template: " ..
            tostring(state.spawn_template and state.spawn_template.mesh_name or "?"))
        log_mesh_debug("Template mesh debug:", template_go, template_mesh)
        copy_mesh_component(template_mesh, mesh_component)
        log_mesh_debug("Spawned mesh debug:", game_object, mesh_component)
    else
        log_error("Spawn failed: could not create via.render.Mesh on spawned object")
        destroy_game_object(template_root)
        return nil
    end
    destroy_game_object(template_root)

    local entry = build_entry(game_object, transform, get_observer_position(), {
        force_include = true,
        ignore_distance = true,
        source = "Spawned",
        display_name = "Placed Mesh",
    })
    if not entry then
        local position = get_transform_position(transform) or spawn_position
        entry = {
            key = string.format("%X", game_object:get_address()),
            address = game_object:get_address(),
            game_object = game_object,
            transform = transform,
            name = object_name,
            kind = "Object",
            source = "Spawned",
            guid = "",
            x = position.x,
            y = position.y,
            z = position.z,
            distance = 0,
            components = mesh_component and "via.render.Mesh" or "",
        }
    end

    select_entry(entry)
    state.spawned_objects[entry.address] = {
        game_object = game_object,
        kind = entry.kind,
        source = entry.source,
        display_name = "Placed Mesh",
        order = state.spawn_index,
    }
    state.last_spawned_address = entry.address
    state.pinned_addresses[entry.address] = true
    state.force_refresh = true
    defer(function()
        if apply_local_euler(transform, 0, facing_yaw, 0, game_object) then
            log_info(string.format("Applied spawn facing yaw %.2f to %s", facing_yaw, object_name))
        end
    end)
    log_info(string.format("Spawned %s at %.3f, %.3f, %.3f", object_name, spawn_position.x, spawn_position.y,
        spawn_position.z))
    return entry
end

local function nudge_selected_object(dx, dy, dz)
    local entry = state.selected
    if not entry or not entry.transform then
        return false
    end

    local position = get_transform_position(entry.transform)
    if not position then
        return false
    end

    local moved = apply_position(
        entry.transform,
        position.x + dx,
        position.y + dy,
        position.z + dz,
        entry.game_object
    )
    if moved then
        entry.x = position.x + dx
        entry.y = position.y + dy
        entry.z = position.z + dz
        if entry.distance then
            entry.distance = distance(position, get_observer_position()) or entry.distance
        end
        refresh_selected_entry()
        state.force_refresh = true
    end
    return moved
end

local function rotate_selected_yaw(delta_yaw_deg)
    local entry = state.selected
    if not entry or not entry.transform then
        return false
    end

    local local_euler = nil
    pcall(function()
        local_euler = entry.transform:call("get_LocalEulerAngle")
    end)
    if not local_euler then
        return false
    end

    local pitch = math.deg(local_euler.x or 0)
    local yaw = math.deg(local_euler.y or 0)
    local roll = math.deg(local_euler.z or 0)
    local rotated = apply_local_euler(entry.transform, pitch, yaw + delta_yaw_deg, roll, entry.game_object)
    if rotated then
        refresh_selected_entry()
        state.force_refresh = true
    end
    return rotated
end

local function sync_mesh_descendants(descendants, dx, dy, dz)
    for _, descendant in ipairs(descendants) do
        local expected_x = descendant.x + dx
        local expected_y = descendant.y + dy
        local expected_z = descendant.z + dz

        local current = get_transform_position(descendant.xf)
        local needs_move = true
        if current then
            local delta = math.abs(current.x - expected_x) + math.abs(current.y - expected_y) +
                math.abs(current.z - expected_z)
            needs_move = delta > 0.01
        end

        if needs_move then
            prepare_game_object_for_move(descendant.go)
            call_transform_method(
                descendant.xf,
                "set_Position",
                set_position_method,
                Vector3f.new(expected_x, expected_y, expected_z))
        end
    end
end

state.re8_spawn_owner_of = function(address)
    local owner = state.re8_spawn_owners and state.re8_spawn_owners[address]
    if owner and state.re8_spawn_owner_is_current(owner, address) then
        return owner
    end
    local now = os.clock()
    if now - (state.re8_spawn_owners_at or 0) < 1.0 then
        return nil
    end
    state.re8_spawn_owners = state.collect_re8_spawn_owners()
    state.re8_spawn_owners_at = now
    owner = state.re8_spawn_owners[address]
    return owner and state.re8_spawn_owner_is_current(owner, address) and owner or nil
end

state.re8_item_spawn_of = function(go)
    if not IS_RE8 or not go then
        return nil
    end
    local owner = state.re8_spawn_owner_of(go:get_address())
    return owner and not owner.is_enemy and owner.spawn or nil
end

state.re8_linked_object = function(go)
    if not IS_RE8 or not go then
        return nil
    end
    for _, owner_type in ipairs(state.re8_spawn_owner_types) do
        if owner_type.type_name ~= "app.Spawn.EnemySpawnInfo" then
            local instance = nil
            pcall(function()
                local spawn = get_component(go, sdk.typeof(owner_type.type_name))
                instance = spawn and spawn:call("get_spawnInstance")
            end)
            if instance then
                return instance
            end
        end
    end
    local spawn = state.re8_item_spawn_of(go)
    return spawn and spawn:call("get_GameObject")
end

state.re8_sheet_transform = function(entry)
    local xf = nil
    pcall(function()
        local spawn = state.re8_item_spawn_of(entry.game_object)
        xf = spawn and spawn:call("get_GameObject"):call("get_Transform")
    end)
    return xf or entry.transform
end

state.re8_is_drawer_item = function(entry)
    local revealed = false
    pcall(function()
        local spawn = state.re8_item_spawn_of(entry.game_object)
            or get_component(entry.game_object, sdk.typeof("app.Spawn.ItemSpawnInfo"))
        revealed = spawn ~= nil and (spawn:get_field("SpawnMarkerGuidHash") or 0) ~= 0
    end)
    return revealed
end

state.re8_capture_linked = function(xf, go)
    local linked = nil
    pcall(function()
        local linked_go = state.re8_linked_object(go)
        local linked_xf = linked_go and linked_go:call("get_Transform")
        if linked_xf then
            linked = {
                go = linked_go,
                xf = linked_xf,
                position = linked_xf:call("get_Position"),
                rotation = linked_xf:call("get_Rotation"),
                from_position = xf:call("get_Position"),
                from_rotation = xf:call("get_Rotation"),
            }
        end
    end)
    return linked
end

state.re8_follow_linked = function(linked, xf)
    if not linked then
        return
    end
    pcall(function()
        local turn = xf:call("get_Rotation") * linked.from_rotation:conjugate()
        local position = xf:call("get_Position") + turn * (linked.position - linked.from_position)
        local current = linked.xf:call("get_Position")
        local mesh_descendants = {}
        collect_mesh_descendants(linked.xf, 0, mesh_descendants)
        prepare_game_object_for_move(linked.go)
        prepare_transform_tree_for_move(linked.xf, 0)
        call_transform_method(linked.xf, "set_Position", set_position_method, position)
        local dx, dy, dz = position.x - current.x, position.y - current.y, position.z - current.z
        move_direct_children_by_delta(linked.xf, dx, dy, dz)
        sync_mesh_descendants(mesh_descendants, dx, dy, dz)
        call_transform_method(linked.xf, "set_Rotation", set_rotation_method, (turn * linked.rotation):normalized())
        refresh_child_transforms(linked.xf, 0)
    end)
end

apply_position = function(xf, x, y, z, go)
    if not xf then
        return false
    end

    local linked = state.re8_capture_linked(xf, go)
    local current_position = get_transform_position(xf)
    local mesh_descendants = {}
    if go then
        collect_mesh_descendants(xf, 0, mesh_descendants)
        prepare_game_object_for_move(go)
        prepare_transform_tree_for_move(xf, 0)
    end

    local changed = call_transform_method(xf, "set_Position", set_position_method, Vector3f.new(x, y, z))
    if changed and go then
        if current_position then
            local dx = x - current_position.x
            local dy = y - current_position.y
            local dz = z - current_position.z
            move_direct_children_by_delta(xf, dx, dy, dz)
            sync_mesh_descendants(mesh_descendants, dx, dy, dz)
        end
        refresh_child_transforms(xf, 0)
        state.re8_follow_linked(linked, xf)
    end
    return changed
end

local function apply_rotation_quat(xf, quat, go)
    if not xf or not quat then
        return false
    end

    local linked = state.re8_capture_linked(xf, go)
    if go then
        prepare_game_object_for_move(go)
        prepare_transform_tree_for_move(xf, 0)
    end

    local changed = call_transform_method(xf, "set_Rotation", set_rotation_method, quat)
    if changed and go then
        refresh_child_transforms(xf, 0)
        state.re8_follow_linked(linked, xf)
    end
    return changed
end

apply_local_euler = function(xf, pitch_deg, yaw_deg, roll_deg, go)
    if not xf then
        return false
    end

    local linked = state.re8_capture_linked(xf, go)
    if go then
        prepare_game_object_for_move(go)
        prepare_transform_tree_for_move(xf, 0)
    end

    local euler = Vector3f.new(math.rad(pitch_deg), math.rad(yaw_deg), math.rad(roll_deg))
    local changed = call_transform_method(xf, "set_LocalEulerAngle", set_local_euler_method, euler)
    if changed and go then
        refresh_child_transforms(xf, 0)
        state.re8_follow_linked(linked, xf)
    end
    return changed
end

local function get_matrix_position(matrix)
    local position = nil
    pcall(function()
        position = matrix[3]
    end)
    if not position or position.x == nil then
        return nil
    end
    return position
end

local function draw_selected_gizmo(entry)
    if not entry or not draw or not draw.gizmo then
        return
    end

    local matrix = nil
    pcall(function()
        matrix = entry.transform:call("get_WorldMatrix")
    end)
    if not matrix then
        return
    end

    local ok, changed, new_matrix = pcall(draw.gizmo, entry.address, matrix)
    if not ok then
        if not state.warned_gizmo then
            state.warned_gizmo = true
            log_warn("draw.gizmo failed: " .. tostring(changed))
        end
        return
    end

    if not changed or not new_matrix then
        return
    end

    local new_position = get_matrix_position(new_matrix)
    local new_rotation = nil
    pcall(function()
        new_rotation = new_matrix:to_quat()
    end)

    defer(function()
        if new_position then
            apply_position(entry.transform, new_position.x, new_position.y, new_position.z, entry.game_object)
        end
        if new_rotation then
            apply_rotation_quat(entry.transform, new_rotation, entry.game_object)
        end
    end)
end

local function draw_object_table()
    imgui.text(string.format("Results: %d", #state.items))
    imgui.same_line()
    if imgui.button("Refresh##bio_objects") then
        state.force_refresh = true
    end

    if state.last_error then
        imgui.text_colored(state.last_error, 0xFF6666FF)
    end

    if imgui.begin_table("biorand_object_table", 8, 0, Vector2f.new(0, 0), 0) then
        imgui.table_setup_column("X", 16, 32, 0)
        imgui.table_setup_column("Kind", 16, 240, 0)
        imgui.table_setup_column("Guid", 16, 420, 0)
        imgui.table_setup_column("Dist", 16, 56, 0)
        imgui.table_setup_column("Name", 0, 1, 0)
        imgui.table_setup_column("X", 16, 72, 0)
        imgui.table_setup_column("Y", 16, 72, 0)
        imgui.table_setup_column("Z", 16, 72, 0)
        imgui.table_headers_row()

        for _, item in ipairs(state.items) do
            imgui.table_next_row()

            imgui.table_next_column()
            imgui.push_id("pick_" .. item.key)
            local is_selected = state.selected_key == item.key
            local changed, new_value = imgui.checkbox("", is_selected)
            imgui.pop_id()
            if changed then
                if new_value then
                    state.selected_key = item.key
                    state.selected = item
                else
                    state.selected_key = nil
                    state.selected = nil
                end
            end

            imgui.table_next_column()
            imgui.text(item.kind)

            imgui.table_next_column()
            imgui.push_item_width(400)
            if item.guid ~= "" then
                imgui.input_text("##guid_" .. item.key, item.guid, 2048)
            else
                imgui.input_text("##guid_" .. item.key, "0x" .. item.key, 2048)
            end
            imgui.pop_item_width()

            imgui.table_next_column()
            imgui.text(string.format("%.1f", item.distance or 0))

            imgui.table_next_column()
            imgui.text(item.name)

            imgui.table_next_column()
            imgui.text(string.format("%.1f", item.x))

            imgui.table_next_column()
            imgui.text(string.format("%.1f", item.y))

            imgui.table_next_column()
            imgui.text(string.format("%.1f", item.z))
        end

        imgui.end_table()
    end
end

local function draw_selected_editor()
    imgui.separator()
    imgui.text_colored("Selected Object Editor", 0xFF88DDFF)

    local entry = state.selected
    if not entry then
        imgui.text("Select an object from the table to edit its position.")
        return
    end

    local xf = entry.transform
    local position = get_transform_position(xf)
    if not position then
        imgui.text_colored("Selected object no longer has a readable transform.", 0xFF6666FF)
        return
    end

    imgui.text("Target: " .. entry.name)
    imgui.text("Kind: " .. entry.kind)
    imgui.text("Source: " .. (entry.source or "Scene"))
    if entry.guid ~= "" then
        imgui.text("Guid: " .. entry.guid)
        imgui.same_line()
        if imgui.button("Copy GUID##selected_copy_guid") then
            copy_to_clipboard(entry.guid)
        end
    else
        imgui.text("Address: 0x" .. entry.key)
    end
    imgui.text(string.format("Distance: %.2fm", entry.distance or 0))

    local changed_x, new_x = imgui.drag_float("X##selected_x", position.x, 0.05, -99999, 99999, "%.3f")
    local changed_y, new_y = imgui.drag_float("Y##selected_y", position.y, 0.05, -99999, 99999, "%.3f")
    local changed_z, new_z = imgui.drag_float("Z##selected_z", position.z, 0.05, -99999, 99999, "%.3f")

    if changed_x or changed_y or changed_z then
        local target_x = changed_x and new_x or position.x
        local target_y = changed_y and new_y or position.y
        local target_z = changed_z and new_z or position.z
        defer(function()
            if apply_position(xf, target_x, target_y, target_z, entry.game_object) then
                log_info(string.format("Moved %s to %.3f, %.3f, %.3f", entry.name, target_x, target_y, target_z))
                refresh_selected_entry()
                state.force_refresh = true
            end
        end)
    end

    if imgui.button("Copy x,y,z,pitch,yaw,roll##selected_copy_transform") then
        copy_selected_transform(entry)
    end
    imgui.same_line()
    imgui.text(
        "Numpad * set template. Numpad + spawn. Numpad / mode. Numpad . move to front. Enter copy. - delete. 4/8/6/2 move. 1/3 Y. 7/9 rotate. ,/. cycle.")

    local local_euler = nil
    pcall(function()
        local_euler = xf:call("get_LocalEulerAngle")
    end)
    if local_euler then
        local pitch = math.deg(local_euler.x or 0)
        local yaw = math.deg(local_euler.y or 0)
        local roll = math.deg(local_euler.z or 0)

        local changed_pitch, new_pitch = imgui.drag_float("Pitch##selected_pitch", pitch, 1.0, -360.0, 360.0, "%.1f")
        local changed_yaw, new_yaw = imgui.drag_float("Yaw##selected_yaw", yaw, 1.0, -360.0, 360.0, "%.1f")
        local changed_roll, new_roll = imgui.drag_float("Roll##selected_roll", roll, 1.0, -360.0, 360.0, "%.1f")

        if changed_pitch or changed_yaw or changed_roll then
            local target_pitch = changed_pitch and new_pitch or pitch
            local target_yaw = changed_yaw and new_yaw or yaw
            local target_roll = changed_roll and new_roll or roll
            defer(function()
                if apply_local_euler(xf, target_pitch, target_yaw, target_roll, entry.game_object) then
                    log_info(string.format("Rotated %s to %.1f, %.1f, %.1f", entry.name, target_pitch, target_yaw,
                        target_roll))
                    refresh_selected_entry()
                    state.force_refresh = true
                end
            end)
        end

        if imgui.button("Reset Rotation##selected_reset_rotation") then
            defer(function()
                if apply_local_euler(xf, 0, 0, 0, entry.game_object) then
                    log_info("Reset rotation for " .. entry.name)
                    refresh_selected_entry()
                    state.force_refresh = true
                end
            end)
        end
    end

    local component_names = get_component_names(entry.game_object)
    if #component_names > 0 and imgui.button("Copy Components##selected_copy_components") then
        copy_to_clipboard(table.concat(component_names, "\n"))
    end
    if imgui.tree_node("Components##selected_components") then
        if #component_names == 0 then
            imgui.text("(No components found on this GameObject)")
        else
            for _, component_name in ipairs(component_names) do
                imgui.text(component_name)
            end
        end
        imgui.tree_pop()
    end
end

local function draw_selected_status_overlay()
    local entry = state.selected
    if not entry or not entry.transform then
        return
    end

    local position = get_transform_position(entry.transform)
    local local_euler = nil
    pcall(function()
        local_euler = entry.transform:call("get_LocalEulerAngle")
    end)
    if not position or not local_euler then
        return
    end

    local x = 30
    local width = 520
    local height = 172
    local size = get_window_size()
    local y = (size and size.h) and (size.h - height - 30) or 598
    local bg = 0xCC000000
    local lime = 0xFF00FF00
    local white = 0xFFFFFFFF
    local header_font = get_overlay_font(18, true)
    local value_font = get_overlay_font(18, false)
    local pos_text = format_triplet(position.x, position.y, position.z)
    local rot_text = format_triplet(
        math.deg(local_euler.x or 0),
        math.deg(local_euler.y or 0),
        math.deg(local_euler.z or 0))
    local mode_text = cfg.precise_mode and "Precise Mode" or "Normal Mode"
    local title_text = string.format("Selected Object [%s]", mode_text)
    local guid_text = entry.guid
    if not guid_text or guid_text == "" then
        guid_text = "-"
    end
    local kind_text = entry.kind
    if not kind_text or kind_text == "" then
        kind_text = "-"
    end

    if d2d and header_font and value_font then
        pcall(d2d.fill_rect, x, y, width, height, bg)
        pcall(d2d.fill_rect, x, y, 4, height, lime)
        pcall(d2d.text, header_font, title_text, x + 14, y + 10, lime)
        pcall(d2d.text, header_font, "Name", x + 14, y + 36, lime)
        pcall(d2d.text, value_font, tostring(entry.name or "<unnamed>"), x + 90, y + 36, white)
        pcall(d2d.text, header_font, "Pos", x + 14, y + 62, lime)
        pcall(d2d.text, value_font, pos_text, x + 90, y + 62, white)
        pcall(d2d.text, header_font, "Rot", x + 14, y + 88, lime)
        pcall(d2d.text, value_font, rot_text, x + 90, y + 88, white)
        pcall(d2d.text, header_font, "Guid", x + 14, y + 114, lime)
        pcall(d2d.text, value_font, guid_text, x + 90, y + 114, white)
        pcall(d2d.text, header_font, "Kind", x + 14, y + 140, lime)
        pcall(d2d.text, value_font, kind_text, x + 90, y + 140, white)
        return
    end

    if draw then
        pcall(draw.filled_rect, x, y, width, height, bg)
        pcall(draw.filled_rect, x, y, 4, height, lime)
        pcall(draw.text, title_text, x + 14, y + 10, lime)
        pcall(draw.text, "Name", x + 14, y + 36, lime)
        pcall(draw.text, tostring(entry.name or "<unnamed>"), x + 90, y + 36, white)
        pcall(draw.text, "Pos", x + 14, y + 62, lime)
        pcall(draw.text, pos_text, x + 90, y + 62, white)
        pcall(draw.text, "Rot", x + 14, y + 88, lime)
        pcall(draw.text, rot_text, x + 90, y + 88, white)
        pcall(draw.text, "Guid", x + 14, y + 114, lime)
        pcall(draw.text, guid_text, x + 90, y + 114, white)
        pcall(draw.text, "Kind", x + 14, y + 140, lime)
        pcall(draw.text, kind_text, x + 90, y + 140, white)
    end
end

local function draw_status_message_overlay()
    if not state.status_message or not state.status_message_until or state.status_message_until <= os.clock() then
        return
    end

    local size = get_window_size()
    if not size or not size.w or not size.h then
        return
    end

    local msg_w = 420
    local msg_h = 36
    local msg_x = (size.w - msg_w) / 2
    local msg_y = size.h - msg_h - 30
    local bg = 0xCC000000
    local lime = 0xFF00FF00
    local white = 0xFFFFFFFF

    if d2d then
        local header_font = get_overlay_font(18, true)
        if header_font then
            pcall(d2d.fill_rect, msg_x, msg_y, msg_w, msg_h, bg)
            pcall(d2d.fill_rect, msg_x, msg_y, 4, msg_h, lime)
            pcall(d2d.text, header_font, state.status_message, msg_x + 14, msg_y + 8, white)
        end
    elseif draw then
        pcall(draw.filled_rect, msg_x, msg_y, msg_w, msg_h, bg)
        pcall(draw.filled_rect, msg_x, msg_y, 4, msg_h, lime)
        pcall(draw.text, state.status_message, msg_x + 14, msg_y + 8, white)
    end
end

local function draw_key_shortcuts_overlay()
    local entry = state.selected
    local has_capture_row = false
    if IS_RE8 and state.capture and state.capture.selected_guid then
        has_capture_row = true
    end
    if not has_capture_row and (not entry or not entry.transform) then
        return
    end

    local size = get_window_size()
    if not size or not size.w or not size.h then
        return
    end

    local width = 444
    local height = 303
    local x = size.w - width - 30
    local y = size.h - height - 30
    local bg = 0xCC000000
    local lime = 0xFF00FF00
    local white = 0xFFFFFFFF
    local grey = 0xFFCCCCCC
    local key_bg = 0xFF2A2A2A

    local header_font = get_overlay_font(18, true)
    local main_font = get_overlay_font(14, true)
    local sub_font = get_overlay_font(10, false)

    if d2d and header_font and main_font and sub_font then
        pcall(d2d.fill_rect, x, y, width, height, bg)
        pcall(d2d.fill_rect, x, y, 4, height, lime)
        pcall(d2d.text, header_font,
            has_capture_row and "HOTKEYS [NUMPAD] - PLACEMENT" or "HOTKEYS [NUMPAD]",
            x + 14, y + 10, lime)

        local x_start = x + 154
        local y_start = y + 42

        local NUMPAD_KEYS = {
            { col = 0,  row = 0, w = 65,  h = 45, main = "Num",   sub = "" },
            { col = 1,  row = 0, w = 65,  h = 45, main = "/",     sub = "Mode" },
            { col = 2,  row = 0, w = 65,  h = 45, main = "*",     sub = "Copy" },
            { col = 3,  row = 0, w = 65,  h = 45, main = "-",     sub = "Del" },
            { col = 0,  row = 1, w = 65,  h = 45, main = "7",     sub = "Rot L" },
            { col = 1,  row = 1, w = 65,  h = 45, main = "8",     sub = "Fwd" },
            { col = 2,  row = 1, w = 65,  h = 45, main = "9",     sub = "Rot R" },
            { col = 0,  row = 2, w = 65,  h = 45, main = "4",     sub = "Left" },
            { col = 1,  row = 2, w = 65,  h = 45, main = "5",     sub = "" },
            { col = 2,  row = 2, w = 65,  h = 45, main = "6",     sub = "Right" },
            { col = 0,  row = 3, w = 65,  h = 45, main = "1",     sub = "Y Down" },
            { col = 1,  row = 3, w = 65,  h = 45, main = "2",     sub = "Back" },
            { col = 2,  row = 3, w = 65,  h = 45, main = "3",     sub = "Y Up" },
            { col = 0,  row = 4, w = 136, h = 45, main = "0",     sub = "" },
            { col = 2,  row = 4, w = 65,  h = 45, main = ".",     sub = "Front" },

            { col = 3,  row = 1, w = 65,  h = 96, main = "+",     sub = "Paste" },
            { col = 3,  row = 3, w = 65,  h = 96, main = "Enter", sub = "CSV" },

            { col = -2, row = 3, w = 65,  h = 45, main = "<",     sub = "Prev" },
            { col = -1, row = 3, w = 65,  h = 45, main = ">",     sub = "Next" },
            { col = -1, row = 4, w = 65,  h = 45, main = "/?",    sub = "Cancel" },
        }

        for _, key in ipairs(NUMPAD_KEYS) do
            local key_x = x_start + key.col * 71
            local key_y = y_start + key.row * 51
            pcall(d2d.fill_rect, key_x, key_y, key.w, key.h, key_bg)
            pcall(d2d.text, main_font, key.main, key_x + 6, key_y + 4, lime)
            if key.sub ~= "" then
                local sub_y = key_y + 24
                if key.h > 45 then
                    sub_y = key_y + key.h - 18
                end
                pcall(d2d.text, sub_font, key.sub, key_x + 6, sub_y, grey)
            end
        end
        return
    end

    if draw then
        pcall(draw.filled_rect, x, y, width, height, bg)
        pcall(draw.filled_rect, x, y, 4, height, lime)
        pcall(draw.text,
            has_capture_row and "HOTKEYS [NUMPAD] - PLACEMENT" or "HOTKEYS [NUMPAD]",
            x + 14, y + 10, lime)

        local x_start = x + 154
        local y_start = y + 42

        local NUMPAD_KEYS = {
            { col = 0,  row = 0, w = 65,  h = 45, main = "Num",   sub = "" },
            { col = 1,  row = 0, w = 65,  h = 45, main = "/",     sub = "Mode" },
            { col = 2,  row = 0, w = 65,  h = 45, main = "*",     sub = "Copy" },
            { col = 3,  row = 0, w = 65,  h = 45, main = "-",     sub = "Del" },
            { col = 0,  row = 1, w = 65,  h = 45, main = "7",     sub = "Rot L" },
            { col = 1,  row = 1, w = 65,  h = 45, main = "8",     sub = "Fwd" },
            { col = 2,  row = 1, w = 65,  h = 45, main = "9",     sub = "Rot R" },
            { col = 0,  row = 2, w = 65,  h = 45, main = "4",     sub = "Left" },
            { col = 1,  row = 2, w = 65,  h = 45, main = "5",     sub = "" },
            { col = 2,  row = 2, w = 65,  h = 45, main = "6",     sub = "Right" },
            { col = 0,  row = 3, w = 65,  h = 45, main = "1",     sub = "Y Down" },
            { col = 1,  row = 3, w = 65,  h = 45, main = "2",     sub = "Back" },
            { col = 2,  row = 3, w = 65,  h = 45, main = "3",     sub = "Y Up" },
            { col = 0,  row = 4, w = 136, h = 45, main = "0",     sub = "" },
            { col = 2,  row = 4, w = 65,  h = 45, main = ".",     sub = "Front" },

            { col = 3,  row = 1, w = 65,  h = 96, main = "+",     sub = "Paste" },
            { col = 3,  row = 3, w = 65,  h = 96, main = "Enter", sub = "CSV" },

            { col = -2, row = 3, w = 65,  h = 45, main = "<",     sub = "Prev" },
            { col = -1, row = 3, w = 65,  h = 45, main = ">",     sub = "Next" },
            { col = -1, row = 4, w = 65,  h = 45, main = "/?",    sub = "Cancel" },
        }

        for _, key in ipairs(NUMPAD_KEYS) do
            local key_x = x_start + key.col * 71
            local key_y = y_start + key.row * 51
            pcall(draw.filled_rect, key_x, key_y, key.w, key.h, key_bg)
            pcall(draw.text, key.main, key_x + 6, key_y + 4, lime)
            if key.sub ~= "" then
                local sub_y = key_y + 24
                if key.h > 45 then
                    sub_y = key_y + key.h - 18
                end
                pcall(draw.text, key.sub, key_x + 6, sub_y, grey)
            end
        end
    end
end

-- == Enemy 3D ESP rendering and utilities ==

local esp_font_main = nil
local esp_font_sm = nil

local function get_esp_font_main()
    if not esp_font_main and d2d then
        pcall(function()
            esp_font_main = d2d.Font.new("Consolas", 22, false)
        end)
    end
    return esp_font_main
end

local function get_esp_font_sm()
    if not esp_font_sm and d2d then
        pcall(function()
            esp_font_sm = d2d.Font.new("Consolas", 20, false)
        end)
    end
    return esp_font_sm
end

local _gui_w2s = nil
local _gui_insight = nil
if IS_RE9 then
    pcall(function()
        local td = sdk.find_type_definition("app.GuiUtil")
        if td then
            _gui_w2s = td:get_method("transformWorldToScreen(via.vec3, System.Boolean)")
            _gui_insight = td:get_method("isCameraInSide(via.vec3)")
        end
    end)
end

state.re7_world_to_screen = function(wp)
    local cam = sdk.get_primary_camera()
    if not cam then return nil end
    local view = cam:call("get_ViewMatrix")
    if not view then return nil end
    local fov = cam:call("get_FOV") or 80
    local aspect = cam:call("get_AspectRatio") or (16 / 9)
    local c0, c1, c2, c3 = view[0], view[1], view[2], view[3]
    if not c0 then return nil end
    local vx = c0.x * wp.x + c1.x * wp.y + c2.x * wp.z + c3.x
    local vy = c0.y * wp.x + c1.y * wp.y + c2.y * wp.z + c3.y
    local vz = c0.z * wp.x + c1.z * wp.y + c2.z * wp.z + c3.z
    if vz <= 0.05 then return nil end
    local tvh = math.tan(math.rad(fov) * 0.5)
    local tvw = tvh * aspect
    local sw, sh = 1920, 1080
    if d2d and d2d.surface_size then
        local a, b = d2d.surface_size()
        if a and a > 0 then sw, sh = a, b end
    end
    local sx = (((vx / vz) / tvw) * 0.5 + 0.5) * sw
    local sy = (1 - (((vy / vz) / tvh) * 0.5 + 0.5)) * sh
    if sx ~= sx or sy ~= sy then return nil end
    return { x = sx, y = sy }
end

local function world_to_screen(world_pos)
    if not world_pos then return nil end
    if IS_RE7 then return state.re7_world_to_screen(world_pos) end

    local sp
    if IS_RE8 or IS_RE3 then
        if not draw or not draw.world_to_screen then return nil end
        local ok, result = pcall(draw.world_to_screen, world_pos)
        if not ok then return nil end
        sp = result
    else
        if not _gui_w2s then return nil end
        local ok, result = pcall(_gui_w2s.call, _gui_w2s, nil, world_pos, false)
        if not ok then return nil end
        sp = result
    end
    if not sp then return nil end

    local sx, sy = tonumber(sp.x), tonumber(sp.y)
    if not sx or not sy then return nil end
    if sx ~= sx or sy ~= sy then return nil end
    if sx == math.huge or sx == -math.huge then return nil end
    if sy == math.huge or sy == -math.huge then return nil end
    return { x = sx, y = sy }
end

local function get_camera_position_and_forward()
    local cam = nil
    pcall(function() cam = sdk.get_primary_camera() end)
    if not cam then return nil, nil end

    local ok_m, matrix = pcall(function() return cam:call("get_WorldMatrix") end)
    if not ok_m or not matrix then return nil, nil end

    local cam_pos = nil
    local cam_fwd = nil
    pcall(function()
        local row_pos = matrix[3]
        if row_pos and row_pos.x and row_pos.y and row_pos.z then
            cam_pos = Vector3f.new(row_pos.x, row_pos.y, row_pos.z)
        end
    end)
    pcall(function()
        local row_fwd = matrix[2]
        if row_fwd and row_fwd.x and row_fwd.y and row_fwd.z then
            local fx, fy, fz = -row_fwd.x, -row_fwd.y, -row_fwd.z
            local len = math.sqrt(fx * fx + fy * fy + fz * fz)
            if len > 0.00001 then
                cam_fwd = Vector3f.new(fx / len, fy / len, fz / len)
            end
        end
    end)

    return cam_pos, cam_fwd
end

local function is_in_front_of_camera(world_pos, cam_pos, cam_fwd)
    if IS_RE7 then return true end
    if not cam_pos or not cam_fwd or not world_pos then return true end
    local dx = world_pos.x - cam_pos.x
    local dy = world_pos.y - cam_pos.y
    local dz = world_pos.z - cam_pos.z
    return (dx * cam_fwd.x + dy * cam_fwd.y + dz * cam_fwd.z) > 0.0
end

local function set_alpha(col, ratio)
    if ratio >= 1 then return col end
    local rgb = col & 0xFFFFFF
    local a = (col >> 24) & 0xFF
    a = (math.floor(a * ratio) & 0xFF) << 24
    return a | rgb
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
    return 0xFF000000 | (r_val << 16) | (g_val << 8)
end

local function est_text_w(text, font_size)
    return #text * font_size * 0.55
end
local function est_text_w_sm(text, font_size)
    return #text * font_size * 0.50
end

local function draw_text_pill(font, text, x, y, text_col, font_size, bg_col)
    if not font or not text then return end
    local BG_ESP = bg_col or 0x99111118
    local tw = #text * (font_size or 14) * 0.55
    local th = (font_size or 14)
    local px, py = 5, 2
    local rx, ry = x - px, y - py
    local rw, rh = tw + px * 2, th + py * 2
    pcall(d2d.fill_rect, rx, ry, rw, rh, BG_ESP)
    pcall(d2d.text, font, text, x, y, text_col)
end

local function draw_enemy_esp()
    if not cfg.show_enemy_esp then return end
    if not d2d then return end
    local items = state.enemy_spawn_entries or {}
    if #items == 0 then return end

    local fnt_main = get_esp_font_main()
    local fnt_sm = get_esp_font_sm()
    if not fnt_main or not fnt_sm then return end

    local cam_pos, cam_fwd = get_camera_position_and_forward()
    if not cam_pos or not cam_fwd then return end

    local bar_w = 120
    local bar_h = 6
    local world_y_offset = 1.9
    local accent_w = 3
    local BG_ESP = 0x99111118

    local font_main_size = 22
    local font_sm_size = 20

    for _, item in ipairs(items) do
        if not item.position then goto esp_next end
        local item_dist = distance(item.position, cam_pos) or (item.distance or 0)
        if item_dist > (cfg.enemy_esp_range or 50.0) then goto esp_next end

        if not item.active then
            local wp_bot = Vector3f.new(item.position.x, item.position.y, item.position.z)
            local wp_top = Vector3f.new(item.position.x, item.position.y + 1.8, item.position.z)

            local sb = world_to_screen(wp_bot)
            local st = world_to_screen(wp_top)
            if sb and st then
                local cx_bot, cy_bot = sb.x, sb.y
                local cx_top, cy_top = st.x, st.y
                local cyl_h = cy_bot - cy_top
                if cyl_h < 4 then cyl_h = 4 end

                local radius = math.max(8, math.min(40, math.floor(600 / (item_dist + 5))))

                local col_border = 0xAA00CCFF
                local col_line = 0x8800CCFF

                pcall(d2d.fill_rect, cx_bot - radius, cy_bot - 1, radius * 2, 2, col_border)
                pcall(d2d.fill_rect, cx_bot - radius, cy_top, 2, cyl_h, col_line)
                pcall(d2d.fill_rect, cx_bot + radius - 2, cy_top, 2, cyl_h, col_line)
                pcall(d2d.fill_rect, cx_top - radius, cy_top - 1, radius * 2, 2, col_border)
            end
        end

        local wpos = Vector3f.new(item.position.x, item.position.y + world_y_offset, item.position.z)
        if not is_in_front_of_camera(wpos, cam_pos, cam_fwd) then goto esp_next end

        local sp = world_to_screen(wpos)
        if not sp then goto esp_next end

        local cx = sp.x
        local cy = sp.y

        local esp_color
        local state_text
        if item.active then
            esp_color = 0xFF44FF88
            state_text = "[ACTIVE]"
        else
            esp_color = 0xFFAAAAAA
            state_text = "[INACTIVE]"
        end

        pcall(d2d.fill_rect, cx - 3, cy - 1, 6, 2, esp_color)
        pcall(d2d.fill_rect, cx - 1, cy - 3, 2, 6, esp_color)

        local hp_ratio = 0
        local has_hp = false
        if item.active and item.hp and item.max_hp then
            local hp_cur = math.max(0, item.hp)
            local hp_max = math.max(1, item.max_hp)
            hp_ratio = hp_max > 0 and math.max(0, math.min(1, hp_cur / hp_max)) or 0
            has_hp = true
        end

        local elements = {}

        local spawner_name = item.spawn_name or "Spawn"
        local spawner_display = "Spawner: " .. spawner_name
        elements[#elements + 1] = { type = "spawner", text = spawner_display, height = font_sm_size + 4 }

        local enemy_name = item.enemy_label or "Enemy"
        local dist_text = string.format("%.0fm", item_dist)
        local main_text = string.format("%s %s %s", enemy_name, state_text, dist_text)
        elements[#elements + 1] = { type = "main", text = main_text, height = font_main_size + 4 }

        local guid_text = item.spawn_param_guid
        if guid_text and guid_text ~= "" then
            local display_guid = "Spawn Param: " .. guid_text
            elements[#elements + 1] = { type = "guid", text = display_guid, height = font_sm_size + 4 }
        end

        if has_hp then
            elements[#elements + 1] = { type = "hp", ratio = hp_ratio, height = bar_h + 4 }
        end

        local total_height = 0
        local spacing = 0
        for i, el in ipairs(elements) do
            total_height = total_height + el.height
            if i < #elements then
                total_height = total_height + spacing
            end
        end

        local current_y = cy - total_height - 10

        for _, el in ipairs(elements) do
            if el.type == "spawner" then
                local tw = est_text_w_sm(el.text, font_sm_size)
                local tx = cx - tw / 2
                draw_text_pill(fnt_sm, el.text, tx, current_y + 2, 0xFFE0E0E0, font_sm_size, BG_ESP)
            elseif el.type == "main" then
                local tw = est_text_w(el.text, font_main_size)
                local tx = cx - tw / 2
                draw_text_pill(fnt_main, el.text, tx, current_y + 2, esp_color, font_main_size, BG_ESP)
            elseif el.type == "guid" then
                local tw = est_text_w_sm(el.text, font_sm_size)
                local tx = cx - tw / 2
                draw_text_pill(fnt_sm, el.text, tx, current_y + 2, 0xFFFFCC44, font_sm_size, BG_ESP)
            elseif el.type == "hp" then
                local hp_col = hp_gradient_color(el.ratio)
                local bx = cx - bar_w / 2
                local by = current_y + 2

                pcall(d2d.fill_rect, bx - accent_w, by - 1, bar_w + accent_w + 1, bar_h + 2, 0xBB000000)
                pcall(d2d.fill_rect, bx - accent_w, by - 1, accent_w, bar_h + 2, hp_col)
                pcall(d2d.fill_rect, bx, by, bar_w, bar_h, 0xFF222233)

                local fill_w = math.floor(bar_w * el.ratio)
                if fill_w > 0 then
                    pcall(d2d.fill_rect, bx, by, fill_w, bar_h, hp_col)
                    pcall(d2d.fill_rect, bx, by, fill_w, 1, 0x50FFFFFF)
                end

                local pct_text = string.format("%d%%", math.floor(el.ratio * 100))
                local pct_x = bx + bar_w + 6
                local pct_y = by + (bar_h - font_sm_size) / 2
                pcall(d2d.text, fnt_sm, pct_text, pct_x + 1, pct_y + 1, 0xCC000000)
                pcall(d2d.text, fnt_sm, pct_text, pct_x, pct_y, 0xFFAABBCC)
            end

            current_y = current_y + el.height + spacing
        end

        ::esp_next::
    end
end

local OBJECT_OVERLAY_MAX_MARKERS = 150

local function draw_object_overlay()
    if not cfg.show_object_overlay then
        return
    end
    if not d2d then
        return
    end
    local items = state.items or {}
    if #items == 0 then
        return
    end

    local fnt = get_esp_font_sm()
    if not fnt then
        return
    end

    local cam_pos, cam_fwd = get_camera_position_and_forward()
    if not cam_pos or not cam_fwd then
        return
    end

    local range = cfg.object_overlay_range or 100.0
    local col_marker = 0xFF44CCFF
    local col_text = 0xFFDDF4FF
    local drawn = 0

    for _, item in ipairs(items) do
        if drawn >= OBJECT_OVERLAY_MAX_MARKERS then
            break
        end

        local dist = distance({ x = item.x, y = item.y, z = item.z }, cam_pos) or (item.distance or 0)
        if dist <= range then
            local wpos = Vector3f.new(item.x, item.y + 0.3, item.z)
            if is_in_front_of_camera(wpos, cam_pos, cam_fwd) then
                local sp = world_to_screen(wpos)
                if sp then
                    local cx, cy = sp.x, sp.y
                    pcall(d2d.fill_rect, cx - 4, cy - 1, 8, 2, col_marker)
                    pcall(d2d.fill_rect, cx - 1, cy - 4, 2, 8, col_marker)

                    local label = string.format("%s [%s] %.0fm", item.name or "?", item.kind or "Object", dist)
                    local tw = est_text_w_sm(label, 16)
                    draw_text_pill(fnt, label, cx - tw / 2, cy + 6, col_text, 16, 0x88111118)
                    drawn = drawn + 1
                end
            end
        end
    end
end

state.extra_spawn_guids = {
    ["f7ef4eed-03f1-4c85-ba7a-de03f3d0b09c"]=true,["9928cb03-fa4a-4b23-b67b-fa31ca7a8495"]=true,
    ["5761a152-c7c7-4dce-ba64-62ea3a089e0d"]=true,["378f6a22-d02c-4376-a697-3d6531c47c4d"]=true,
    ["6a02c2d2-a718-4d60-a4ce-8d5a953ca963"]=true,["c61e1ad2-46bd-48ba-a9fc-b17ba4f7cf9d"]=true,
    ["fa62dc90-e992-4fd9-92cb-a4c6f7b6c379"]=true,["99b20c3e-3597-42b4-9928-96f470fd763d"]=true,
    ["d03fdcf1-d8ea-4bf2-942c-c90cf9ac473d"]=true,["9c0c6fc4-6dd0-46dc-8849-eab84f4020b0"]=true,
    ["54fe68b3-1b03-408f-b6e8-86618dbc54a2"]=true,["aeaf728d-7902-49b6-b34c-0862093aa966"]=true,
    ["ab47988b-b441-4c68-b6b2-f152bf3dbf2a"]=true,["c46b2d56-bea1-406a-90aa-79ae17320671"]=true,
    ["43e56ba6-adea-450c-b4b6-0b6fb2a8999e"]=true,["0d8e7ee4-f6e7-4da0-ac7b-066f2b795ecd"]=true,
    ["db5a5609-0380-4739-8bfd-75cc3e50aceb"]=true,["1bc4f1a8-a299-41a4-983f-37c7fb1dd29f"]=true,
    ["3b174dd8-5424-4cb0-bffe-60e076fbb9b5"]=true,["953c898d-ca73-4a37-bf3f-375b47ca29da"]=true,
    ["bc616358-4882-411b-9267-2cff40b922a6"]=true,["cad9c3f0-e077-4b42-8339-3cfd262dc091"]=true,
    ["0de7f76a-d351-486d-ae63-8231df9be6fe"]=true,["6ba08ef7-cf6b-4fe4-8f70-e9e8995c0a9e"]=true,
    ["f8d00195-0312-4bb8-aff7-8e5724d1516f"]=true,["cbee44ea-3da9-4cac-8007-fc0f2b3ffd0b"]=true,
    ["3e13bbc2-42f5-45af-9568-d9779a3a3380"]=true,["8e2a7a30-75ab-4a25-95fa-afa77c8c9b8f"]=true,
    ["649e0d35-d1be-4007-823b-b9eb754391d5"]=true,["e2ab3b27-104c-4aea-906f-4082e75d7a82"]=true,
    ["ecf07a91-7d90-4cec-a345-645921eb6283"]=true,["3ff45a85-3c6d-44cc-baa9-f69ef4f29b37"]=true,
    ["82d84446-e62b-4d4a-b132-b10c8b615d8f"]=true,["600d8304-6570-49a0-bb81-a8a3499c345d"]=true,
    ["9954df4c-747c-4a8b-aba2-bc86238fd5e0"]=true,["a0f776f6-7883-44e1-9aa6-2f2fc2ae2519"]=true,
    ["84f55031-82d9-4e36-b83a-d1f1a0801604"]=true,["6aab4e81-19f3-443e-ae4a-b745fa289672"]=true,
    ["1d3397fe-7865-4920-bd6f-bfab412db68e"]=true,["e55d8b72-de4a-4949-8967-447492f88a28"]=true,
    ["acf6fa59-cb72-4179-ae9a-20bf71961ba9"]=true,["ff851316-3000-404d-8245-28b3bfe13b75"]=true,
    ["d3d340ff-bd63-4d20-8a30-979c24a6aa7a"]=true,["ffc7a6af-33b9-4a0c-85f4-241d3237de1b"]=true,
    ["4f45b326-d357-4a47-a736-f7da421d2213"]=true,["83f45874-00e8-459c-982a-4e7e3c75ccce"]=true,
    ["129a04a7-e68f-4425-94cd-6b761ccd2b84"]=true,["aac94e0f-fdae-4306-9495-fe132f78251e"]=true,
    ["1b4ca3a5-1fe5-4b98-87b9-1df39f848a18"]=true,["84ee2b09-0ad5-44a8-b757-4525182cf12a"]=true,
    ["04c1a6a0-b054-4efd-b52b-b5f54773e2de"]=true,["002d8a0f-acb9-47f2-9fe6-d12d89aa88d4"]=true,
    ["873ead3d-0c5a-4011-842b-cbb8d9b128a7"]=true,["810d034b-3e38-457e-a28a-9fa1b7a83a60"]=true,
}

local draw_enemy_spawn_points_overlay
do
local ENEMY_SPAWN_POINT_MAX_MARKERS = 60
local ENEMY_TRIGGER_MAX_MARKERS = 30

local function enemy_spawn_kind_key(name)
    if not name then
        return nil
    end
    return tostring(name):match("^(em%d%d%d%d)")
end

local function draw_enemy_spawn_cylinder(item, label, is_active, is_extra, cam_pos, cam_fwd)
    local col_fill, col_border, col_top, col_line
    if is_active then
        col_fill, col_border, col_top, col_line = 0x5500FF66, 0xCC00FF66, 0x4400FF66, 0xAA00FF66
    elseif is_extra then
        col_fill, col_border, col_top, col_line = 0x55AA55FF, 0xCCAA55FF, 0x44AA55FF, 0xAAAA55FF
    else
        col_fill, col_border, col_top, col_line = 0x5500AAFF, 0xCC00CCFF, 0x4400DDFF, 0xAA00CCFF
    end
    local col_text = 0xFFFFCC44
    local col_dot = 0xFFFFFFFF

    local wp_bot = Vector3f.new(item.x, item.y, item.z)
    local wp_top = Vector3f.new(item.x, item.y + 1.8, item.z)
    if not is_in_front_of_camera(wp_bot, cam_pos, cam_fwd)
        and not is_in_front_of_camera(wp_top, cam_pos, cam_fwd) then
        return
    end

    local sb = world_to_screen(wp_bot)
    local st = world_to_screen(wp_top)
    if not sb or not st then
        return
    end

    local cx_bot, cy_bot = sb.x, sb.y
    local cx_top, cy_top = st.x, st.y
    local cyl_h = cy_bot - cy_top
    if cyl_h < 4 then
        cyl_h = 4
    end

    local dist = item.distance or 0
    local radius = math.max(8, math.min(40, math.floor(600 / (dist + 5))))
    local oval_h = math.max(3, math.floor(radius * 0.35))

    pcall(d2d.fill_rect, cx_bot - radius, cy_bot - oval_h / 2, radius * 2, oval_h, col_fill)
    pcall(d2d.fill_rect, cx_bot - radius, cy_bot - 1, radius * 2, 2, col_border)
    pcall(d2d.fill_rect, cx_top - radius, cy_top, radius * 2, cyl_h, col_fill)
    pcall(d2d.fill_rect, cx_bot - radius, cy_top, 2, cyl_h, col_line)
    pcall(d2d.fill_rect, cx_bot + radius - 2, cy_top, 2, cyl_h, col_line)
    pcall(d2d.fill_rect, cx_top - radius, cy_top - oval_h / 2, radius * 2, oval_h, col_top)
    pcall(d2d.fill_rect, cx_top - radius, cy_top - 1, radius * 2, 2, col_border)
    pcall(d2d.fill_rect, cx_bot - 3, cy_bot - 3, 6, 6, col_dot)

    local label_text = string.format("%s%s%s  %.0fm", label, is_extra and " [extra]" or "",
        is_active and " *" or "", dist)
    local tw = est_text_w_sm(label_text, 14)
    draw_text_pill(get_esp_font_sm(), label_text, cx_top - tw / 2, cy_top - 20, col_text, 14, 0x88111118)
end

local TRIGGER_KIND_INFO = {
    TriggerSpawn = { label = "ENTER ZONE", desc = "spawns an enemy", col = 0xFFFF55FF },
    TriggerKill = { label = "KILL ZONE", desc = "removes an enemy", col = 0xFFFF4444 },
    TriggerAwake = { label = "AWAKE ZONE", desc = "wakes another zone", col = 0xFF44DDFF },
}

local function draw_enemy_trigger_marker(item, cam_pos, cam_fwd)
    local info = TRIGGER_KIND_INFO[item.kind] or TRIGGER_KIND_INFO.TriggerSpawn
    local half = 2.0
    local pulse = 0.55 + 0.45 * math.sin(os.clock() * 3.0 + (item.x + item.z) * 0.1)
    local col = set_alpha(info.col, pulse)

    local corners = {}
    local ok_corners = true
    local corner_index = 0
    for _, sx in ipairs({ -1, 1 }) do
        for _, sy in ipairs({ -1, 1 }) do
            for _, sz in ipairs({ -1, 1 }) do
                local world = Vector3f.new(item.x + sx * half, item.y + sy * half, item.z + sz * half)
                local screen = is_in_front_of_camera(world, cam_pos, cam_fwd)
                    and world_to_screen(world) or nil
                if not screen then
                    ok_corners = false
                end
                corner_index = corner_index + 1
                corners[corner_index] = screen
            end
        end
    end

    local sb = world_to_screen(Vector3f.new(item.x, item.y, item.z))
    if not sb then
        return
    end

    if ok_corners then
        local edges = {
            { 1, 2 }, { 1, 3 }, { 1, 5 }, { 2, 4 }, { 2, 6 }, { 3, 4 },
            { 3, 7 }, { 4, 8 }, { 5, 6 }, { 5, 7 }, { 6, 8 }, { 7, 8 },
        }
        for _, edge in ipairs(edges) do
            local a, b = corners[edge[1]], corners[edge[2]]
            pcall(d2d.line, a.x, a.y, b.x, b.y, 1.5, col)
        end
    end

    pcall(d2d.fill_rect, sb.x - 8, sb.y - 2, 16, 4, col)
    pcall(d2d.fill_rect, sb.x - 2, sb.y - 8, 4, 16, col)

    local dist = item.distance or 0
    local label_text = string.format("%s  %.0fm", info.label, dist)
    local tw = est_text_w_sm(label_text, 14)
    draw_text_pill(get_esp_font_sm(), label_text, sb.x - tw / 2, sb.y - 26, info.col, 14, 0x88111118)

    local desc_text = "on entry: " .. info.desc
    local desc_tw = est_text_w_sm(desc_text, 12)
    draw_text_pill(get_esp_font_sm(), desc_text, sb.x - desc_tw / 2, sb.y - 44, 0xCCEEEEEE, 12, 0x88111118)
end

draw_enemy_spawn_points_overlay = function()
    if not cfg.show_enemy_spawn_points then
        return
    end
    if not IS_RE8 or not d2d then
        return
    end

    local items = state.items or {}
    if #items == 0 then
        return
    end

    local cam_pos, cam_fwd = get_camera_position_and_forward()
    if not cam_pos or not cam_fwd then
        return
    end

    local active_positions_by_kind = {}
    for _, active in ipairs(state.enemy_spawn_entries or {}) do
        local key = enemy_spawn_kind_key(active.raw_kind)
        if key and active.position then
            local bucket = active_positions_by_kind[key]
            if not bucket then
                bucket = {}
                active_positions_by_kind[key] = bucket
            end
            bucket[#bucket + 1] = active.position
        end
    end

    local range = cfg.enemy_spawn_points_range or 100.0
    local drawn = 0
    local triggers_drawn = 0
    for _, item in ipairs(items) do
        if TRIGGER_KIND_INFO[item.kind] and (item.distance or 0) <= range
            and triggers_drawn < ENEMY_TRIGGER_MAX_MARKERS then
            pcall(draw_enemy_trigger_marker, item, cam_pos, cam_fwd)
            triggers_drawn = triggers_drawn + 1
        end

        if drawn >= ENEMY_SPAWN_POINT_MAX_MARKERS then
            goto next_item
        end
        if item.kind == "EnemySpawn" and (item.distance or 0) <= range then
            local key = enemy_spawn_kind_key(item.name)
            local label = (key and ENEMY_NAMES_RE8[key]) or key or item.name
            local is_extra = item.guid and state.extra_spawn_guids[item.guid:lower()] or false

            local is_active = false
            local bucket = key and active_positions_by_kind[key]
            if bucket then
                for _, pos in ipairs(bucket) do
                    local dx, dy, dz = pos.x - item.x, pos.y - item.y, pos.z - item.z
                    if (dx * dx + dy * dy + dz * dz) <= 36.0 then
                        is_active = true
                        break
                    end
                end
            end

            pcall(draw_enemy_spawn_cylinder, item, label, is_active, is_extra, cam_pos, cam_fwd)
            drawn = drawn + 1
        end
        ::next_item::
    end
end
end

-- == BioRand enemy-placement capture (RE8 only) ==

state.capture_enemy_keys = {
    "lycan_base", "lycan", "lycan_armor", "lycan_archer", "moroaica", "hauler", "samca", "varcolac",
    "varcolac_legendary", "soldat_eins", "soldat_zwei", "soldat_panzer", "soldat_panzer_armored",
    "soldat_jet", "sturm", "urias", "urias_chris", "urias_axe", "dimitrescu", "daniela",
    "cassandra", "bela", "thebaby", "miranda_boss", "crow", "crow_3001", "pig", "pig_3021", "mice",
    "horse", "chicken", "chicken_3071", "goat", "leonard_lycan", "angie", "angie_1371",
    "angie_1372", "angie_1373", "angie_1374", "angie_1375", "donna_dead", "dimitrescu_1001",
    "dimitrescu_dragon", "salmon", "salmon_3091", "catfish", "moreau_1301", "moreau_1302",
    "moreau_1303", "heisenberg_1310", "chris", "soldier", "soldier_4091", "heisenberg", "donna",
    "moreau", "miranda_1320", "miranda_1330", "mia", "mia_real", "grigori", "duke", "anton",
    "sebastian", "roxana", "elena", "luiza", "leonard", "iulian", "prophetess", "squad_4120",
    "squad_4121", "squad_4122", "squad_4123", "squad_4124", "4130", "chris_b", "ethan",
    "BSAA Soldier", "face_eater", "sor_1390", "sor_1391", "mannequin_pursuer", "mannequin_stalker",
    "executioner", "eveline", "sor_1810", "miranda_monster", "rose_ghoul",
    "rose_black_dress_afraid", "rose_mask", "rose_afraid", "rose_burned_face", "rose_black_dress",
    "evil_duke", "ethan_sor", "charles_graham", "miranda_sor", "ethan_spirit",
}

state.capture_enemy_labels = {
    "Base Lycan (320)", "Lycan (1240)", "Lycan Armored (1240)", "Lycan Archer (1240)",
    "Moroaica (1250)", "Hauler (1251)", "Samca (1270)", "Varcolac (1280)",
    "Varcolac Legendary (1281)", "Soldat Eins (1030)", "Soldat Zwei (1030)", "Soldat Panzer (1031)",
    "Soldat Panzer Armored (1031)", "Soldat Jet (1032)", "Sturm (1040)", "Urias Hammer (1060)",
    "Urias Chris (1061)", "Urias Axe (1062)", "Lady Dimitrescu (1000)", "Daniela (1260)",
    "Cassandra (1261)", "Bela (1262)", "The Baby (1380)", "Miranda Boss (1320)", "Crow (3000)",
    "Crow (3001)", "Pig (3020)", "Pig (3021)", "Mice (3040)", "Horse (3050)", "Chicken (3070)",
    "Chicken (3071)", "Goat (3080)", "Leonard Lycan (1360)", "Angie (1370)", "Angie (1371)",
    "Angie (1372)", "Angie (1373)", "Angie (1374)", "Angie (1375)", "Donna Dead (1121)",
    "Dimitrescu (1001)", "Dimitrescu Dragon (1230)", "Salmon (3090)", "Salmon (3091)",
    "Catfish (3100)", "Moreau (1301)", "Moreau (1302)", "Moreau (1303)", "Heisenberg (1310)",
    "Chris (1150)", "Soldier (4090)", "Soldier (4091)", "Heisenberg (1110)", "Donna (1120)",
    "Moreau (1300)", "Miranda (1320)", "Miranda (1330)", "Mia (4000)", "Mia Real (4001)",
    "Grigori (4050)", "The Duke (4070)", "Anton (4100)", "Sebastian (4101)", "Roxana (4102)",
    "Elena (4103)", "Luiza (4104)", "Leonard (4105)", "Iulian (4107)", "Prophetess (4110)",
    "Squad (4120)", "Squad (4121)", "Squad (4122)", "Squad (4123)", "Squad (4124)",
    "Unknown (4130)", "Chris Redfield (4140)", "Ethan Winters (4150)", "BSAA Soldier (4160)",
    "Face Eater (1500)", "SoR Enemy (1390)", "SoR Enemy (1391)", "Mannequin Pursuer (1400)",
    "Mannequin Stalker (1401)", "Executioner (1600)", "Eveline (1800)", "Rose's Dolls (1810)",
    "Miranda Monster Form (1900)", "Rose Ghoul (1510)", "Rose Black Dress, Afraid (4440)",
    "Rose Mask (4441)", "Rose Afraid (4442)", "Rose Burned Face (4443)", "Rose Black Dress (4448)",
    "Evil Duke (4450)", "Ethan SoR (4460)", "Charles Graham (4470)", "Miranda SoR (4480)",
    "Ethan Spirit (4490)",
}

state.capture_csv_header =
    "Guid,Chapter,Scene,Enemy,Description,Tags,Include,Exclude,Group,X,Y,Z,Yaw,Flow," ..
    "DespawnFlow,ZoneX,ZoneY,ZoneZ,ZoneSize,Delay,Respawn,RespawnInterval,RespawnLimit," ..
    "ZoneMaxEnemies,ZoneRepeatSeconds,LookAtX,LookAtY,LookAtZ,LookAtSeconds," ..
    "TimeLimit,SuspendOffCamera,KillZoneOf,AwakeZoneOf"

state.capture = {
    points = {},
    rows = {},
    csv_lines = {},
    csv_present = false,
    selected_guid = nil,
    rows_dirty = false,
    rows_dirty_at = 0,
    pending_spawn = nil,
    pending_trigger = nil,
    store_loaded = false,
    rebinding = false,
    rebinding_deselect = false,
    wipe_armed_until = nil,
    text_active_frames = 0,
    context_last_scan = 0,
    context = { chapter_folder = nil, chapter = "", scene_dir = "", sets = {}, flows = {} },
    last_message = nil,
    form = {
        enemy_index = 5,
        scene_index = 1,
        scene_custom = "",
        flow_index = 1,
                despawn_flow_index = 1,
                description = "",
        zone_size = 2.0,
        tags = "",
        include = "",
        exclude = "",
        group = "",
        delay = 0.0,
        respawn = false,
        respawn_interval = 0.0,
        respawn_limit = 0.0,
        zone_max_enemies = 0.0,
        zone_repeat_seconds = 0.0,
    },
}

state.capture_uuid = function()
    if not state.capture.seeded then
        state.capture.seeded = true
        pcall(math.randomseed, math.floor(os.time() + (os.clock() * 100000)))
    end
    local template = "xxxxxxxx-xxxx-4xxx-yxxx-xxxxxxxxxxxx"
    return (template:gsub("[xy]", function(c)
        local v = (c == "x") and math.random(0, 15) or math.random(8, 11)
        return string.format("%x", v)
    end))
end

state.dev_positions = {}
state.dev_positions_loaded = false

state.dev_positions_load = function()
    if state.dev_positions_loaded or not json then
        return
    end
    state.dev_positions_loaded = true
    local data = nil
    pcall(function() data = json.load_file("biorand_dev_positions.json") end)
    if type(data) == "table" and type(data.positions) == "table" then
        state.dev_positions = data.positions
    else
        state.dev_positions = {}
    end
end

state.dev_positions_save = function()
    pcall(json.dump_file, "biorand_dev_positions.json", { positions = state.dev_positions })
end

state.dev_get_player_pos_rot = function()
    local position, euler = nil, nil
    if IS_RE8 then
        pcall(function()
            local _, xf = state.capture_find_player()
            if not xf then return end
            position = xf:call("get_Position")
            euler = xf:call("get_LocalEulerAngle")
        end)
    elseif IS_RE7 then
        pcall(function()
            local _, xf = state.get_re7_player()
            if not xf then return end
            position = xf:call("get_Position")
            euler = xf:call("get_LocalEulerAngle")
        end)
    elseif IS_RE3 then
        pcall(function()
            local _, xf = state.get_r3_player()
            if not xf then return end
            position = xf:call("get_Position")
            euler = xf:call("get_LocalEulerAngle")
        end)
    else
        pcall(function()
            local character_manager = sdk.get_managed_singleton("app.CharacterManager")
            if not character_manager then return end
            local player_context = character_manager:call("getPlayerContextRef")
                or character_manager:call("get_PlayerContextFast")
            if not player_context then return end
            local game_object = player_context:call("get_GameObject")
            if not game_object then return end
            local xf = game_object:call("get_Transform")
            if not xf then return end
            position = xf:call("get_Position")
            euler = xf:call("get_LocalEulerAngle")
        end)
    end
    if not position then
        return nil, nil
    end
    local rot = euler and {
        x = math.deg(euler.x or 0), y = math.deg(euler.y or 0), z = math.deg(euler.z or 0),
    } or nil
    return position, rot
end

state.dev_positions_warp = function(entry)
    local pos = Vector3f.new(entry.x or 0, entry.y or 0, entry.z or 0)
    if IS_RE8 then
        local go, xf = get_re8_player()
        if not xf then
            show_status_message("Warp failed: no player")
            return false
        end
        local cc = get_component(go, character_controller_rt)
        if cc then pcall(function() cc:call("warp") end) end
        local ok = pcall(function() xf:call("set_Position", pos) end)
        if cc then pcall(function() cc:call("warp") end) end
        if not ok then
            show_status_message("Warp failed")
            return false
        end
    elseif IS_RE7 then
        local go, xf = state.get_re7_player()
        if not xf then
            show_status_message("Warp failed: no player")
            return false
        end
        local cc = get_component(go, character_controller_rt)
        if cc then pcall(function() cc:call("set_Enabled", false) end) end
        local ok = pcall(function() xf:call("set_Position", pos) end)
        if cc then pcall(function() cc:call("set_Enabled", true) end) end
        if not ok then
            show_status_message("Warp failed")
            return false
        end
    elseif IS_RE3 then
        local go, xf = state.get_r3_player()
        if not xf then
            show_status_message("Warp failed: no player")
            return false
        end
        local cc = get_component(go, character_controller_rt)
        if cc then pcall(function() cc:call("set_Enabled", false) end) end
        local ok = pcall(function() xf:call("set_Position", pos) end)
        if cc then pcall(function() cc:call("set_Enabled", true) end) end
        if not ok then
            show_status_message("Warp failed")
            return false
        end
    else
        local ok = pcall(function()
            local character_manager = sdk.get_managed_singleton("app.CharacterManager")
            local player_context = character_manager and (character_manager:call("getPlayerContextRef")
                or character_manager:call("get_PlayerContextFast"))
            local game_object = player_context and player_context:call("get_GameObject")
            local xf = game_object and game_object:call("get_Transform")
            if not xf then error("no player") end
            xf:call("set_Position", pos)
        end)
        if not ok then
            show_status_message("Warp failed: no player")
            return false
        end
    end
    show_status_message(string.format("Warped to %.2f, %.2f, %.2f", pos.x, pos.y, pos.z))
    return true
end

state.dev_tab_positions = function()
    state.dev_positions_load()

    local position, rot = state.dev_get_player_pos_rot()
    if position then
        imgui.text(string.format("Position:  %.3f,  %.3f,  %.3f", position.x, position.y, position.z))
    else
        imgui.text_colored("Position:  N/A (no player)", 0xFF8888AA)
    end
    if rot then
        imgui.text(string.format("Rotation:  %.1f,  %.1f,  %.1f", rot.x, rot.y, rot.z))
    else
        imgui.text_colored("Rotation:  N/A", 0xFF8888AA)
    end

    if imgui.button("Save Position##bio_pos_save") then
        if position then
            local entry = {
                x = round_to_step(position.x, 0.001), y = round_to_step(position.y, 0.001),
                z = round_to_step(position.z, 0.001),
                pitch = rot and round_to_step(rot.x, 0.1) or 0,
                yaw = rot and round_to_step(rot.y, 0.1) or 0,
                roll = rot and round_to_step(rot.z, 0.1) or 0,
                time = os.date("%Y-%m-%d %H:%M:%S"),
            }
            state.dev_positions[#state.dev_positions + 1] = entry
            state.dev_positions_save()
            show_status_message(string.format("Saved (%.1f, %.1f, %.1f)", position.x, position.y, position.z))
        else
            show_status_message("No player - cannot save position")
        end
    end
    imgui.same_line()
    imgui.text_colored(string.format("%d saved", #state.dev_positions), 0xFFAAAAAA)
    if #state.dev_positions > 0 then
        imgui.same_line()
        if imgui.button("Clear All##bio_pos_clear") then
            state.dev_positions = {}
            state.dev_positions_save()
            show_status_message("Cleared all saved positions")
        end
    end
    imgui.same_line()
    if imgui.button("Reload##bio_pos_reload") then
        state.dev_positions_loaded = false
        state.dev_positions_load()
        show_status_message("Reloaded positions from file")
    end

    if #state.dev_positions == 0 then
        return
    end

    imgui.separator()
    imgui.text_colored("Saved Positions", 0xFF66DDFF)
    local to_remove = nil
    for i, e in ipairs(state.dev_positions) do
        if i > 50 then
            imgui.text_colored("...", 0xFFAAAAAA)
            break
        end
        if imgui.tree_node(string.format("#%d###bio_pos_%d", i, i)) then
            imgui.text(string.format("  Pos:   %.3f,  %.3f,  %.3f", e.x or 0, e.y or 0, e.z or 0))
            imgui.text(string.format("  Rot:   %.1f,  %.1f,  %.1f", e.pitch or 0, e.yaw or 0, e.roll or 0))
            if e.time then
                imgui.text_colored(string.format("  Saved: %s", e.time), 0xFFAAAAAA)
            end
            if imgui.button(string.format("Warp##bio_pos_warp_%d", i)) then
                state.dev_positions_warp(e)
            end
            imgui.same_line()
            if imgui.button(string.format("Delete##bio_pos_del_%d", i)) then
                to_remove = i
            end
            imgui.tree_pop()
        end
    end
    if to_remove then
        table.remove(state.dev_positions, to_remove)
        state.dev_positions_save()
        show_status_message(string.format("Removed position #%d", to_remove))
    end
end

state.capture_store_load = function()
    if state.capture.store_loaded or not json then
        return
    end
    state.capture.store_loaded = true

    local data = nil
    pcall(function()
        data = json.load_file("biorand_spawn_points.json")
    end)
    if type(data) ~= "table" or type(data.points) ~= "table" then
        return
    end

    local points = {}
    for _, p in ipairs(data.points) do
        if type(p) == "table" and p.id and p.kind and tonumber(p.x) then
            points[#points + 1] = {
                id = tostring(p.id),
                kind = (p.kind == "trigger") and "trigger" or "spawn",
                x = tonumber(p.x) or 0,
                y = tonumber(p.y) or 0,
                z = tonumber(p.z) or 0,
                yaw = tonumber(p.yaw) or 0,
                chapter = tostring(p.chapter or ""),
                scene = tostring(p.scene or ""),
                flow = tostring(p.flow or ""),
                                despawn_flow = p.despawn_flow and tostring(p.despawn_flow) or nil,
                                zone_size = tonumber(p.zone_size) or 2.0,
                description = tostring(p.description or ""),
                pair = p.pair and tostring(p.pair) or nil,
                saved = p.saved == true,
                row_guid = p.row_guid and tostring(p.row_guid) or nil,
            }
        end
    end
    state.capture.points = points

    for _, p in ipairs(points) do
        if not p.saved then
            if p.kind == "spawn" then
                state.capture.pending_spawn = p.id
            else
                state.capture.pending_trigger = p.id
            end
        end
    end

    pcall(state.capture_sync_stores)
end

state.capture_row_plain = function(row)
    return {
        guid = row.guid,
        chapter = row.chapter, scene = row.scene, enemy = row.enemy,
        description = row.description,
        tags = row.tags, include = row.include, exclude = row.exclude, group = row.group,
        x = row.x, y = row.y, z = row.z, yaw = row.yaw,
        flow = row.flow,
                despawn_flow = row.despawn_flow,
                zone = row.zone and { x = row.zone.x, y = row.zone.y, z = row.zone.z } or nil,
        zone_size = row.zone_size,
        delay = row.delay, respawn = row.respawn,
        respawn_interval = row.respawn_interval, respawn_limit = row.respawn_limit,
        zone_max_enemies = row.zone_max_enemies, zone_repeat_seconds = row.zone_repeat_seconds,
                extra_raw = row.extra_raw,
            }
end

state.capture_store_save = function()
    if not IS_RE8 or not json then
        return
    end
    local rows = {}
    for _, row in ipairs(state.capture.rows or {}) do
        if not row.deleted then
            rows[#rows + 1] = state.capture_row_plain(row)
        end
    end
    local ok, err = pcall(json.dump_file, "biorand_spawn_points.json", {
        version = 3,
        points = state.capture.points,
        rows = rows,
    })
    if not ok then
        log_warn("Spawn point store save failed: " .. tostring(err))
    end
end

state.capture_sync_stores = function()
    if not IS_RE8 or not json then
        return 0, 0
    end

    state.capture_rows_reload()

    local data = nil
    pcall(function()
        data = json.load_file("biorand_spawn_points.json")
    end)
    if type(data) ~= "table" then
        return 0, 0
    end

    local in_csv = {}
    for _, row in ipairs(state.capture.rows or {}) do
        in_csv[row.guid] = true
    end

    local candidates = {}
    for _, row in ipairs(data.rows or {}) do
        if type(row) == "table" and row.guid then
            candidates[#candidates + 1] = row
        end
    end

    local points_by_id = {}
    for _, p in ipairs(data.points or {}) do
        if p.id then
            points_by_id[p.id] = p
        end
    end
    for _, p in ipairs(data.points or {}) do
        if p.saved and p.row_guid and p.kind == "spawn" and not in_csv[p.row_guid] then
            local partner = p.pair and points_by_id[p.pair] or nil
            candidates[#candidates + 1] = {
                guid = p.row_guid,
                chapter = p.chapter or "", scene = p.scene or "",
                enemy = state.capture_enemy_keys[state.capture.form.enemy_index] or "moroaica",
                description = p.description or "",
                tags = "", include = "", exclude = "", group = "",
                x = p.x, y = p.y, z = p.z, yaw = p.yaw or 0,
                flow = p.flow or "",
                                despawn_flow = p.despawn_flow or "",
                                zone = partner and { x = partner.x, y = partner.y, z = partner.z } or nil,
                zone_size = p.zone_size or 2,
                delay = 0, respawn = false, respawn_interval = 0, respawn_limit = 0,
                recovered = true,
            }
        end
    end

    local added_to_csv = 0
    local skipped = 0
    for _, row in ipairs(candidates) do
        if row.guid ~= "" and not in_csv[row.guid] then
            if not row.scene or row.scene == "" then
                skipped = skipped + 1
            else
                local ok = state.capture_append_csv(state.capture_row_to_csv(row), row.guid)
                if ok then
                    in_csv[row.guid] = true
                    added_to_csv = added_to_csv + 1
                    log_info(string.format("Sync: recovered row %s from the JSON store%s",
                        row.guid, row.recovered and " (enemy defaulted)" or ""))
                end
            end
        end
    end

    if added_to_csv > 0 then
        state.capture_rows_reload()
    end

    local added_to_json = 0
    for _, row in ipairs(state.capture.rows or {}) do
        local found = false
        for _, existing in ipairs(data.rows or {}) do
            if existing.guid == row.guid then
                found = true
                break
            end
        end
        if not found then
            added_to_json = added_to_json + 1
        end
    end
    state.capture_store_save()

    state.capture.last_sync = string.format(
        "Sync: %d row(s) added to CSV, %d mirrored into JSON%s",
        added_to_csv, added_to_json,
        skipped > 0 and string.format(", %d skipped (no Scene)", skipped) or "")
    log_info(state.capture.last_sync)
    return added_to_csv, added_to_json
end

state.capture_find_point = function(id)
    if not id then
        return nil
    end
    for _, p in ipairs(state.capture.points) do
        if p.id == id then
            return p
        end
    end
    return nil
end

state.capture_refresh_context = function(force)
    if not IS_RE8 then
        return
    end
    if not force and (os.clock() - state.capture.context_last_scan) < 1.0 then
        return
    end
    state.capture.context_last_scan = os.clock()

    local scene = get_scene()
    local folder_td = sdk.find_type_definition("via.Folder")
    if not scene or not folder_td or not scene_td then
        return
    end

    local get_next = folder_td:get_method("get_Next")
    local get_child = folder_td:get_method("get_Child")
    local get_name = folder_td:get_method("get_Name")
    local get_active = folder_td:get_method("get_Active")
    local get_first_folder = scene_td:get_method("get_FirstFolder")
    if not (get_next and get_child and get_name and get_active and get_first_folder) then
        return
    end

    local node = nil
    pcall(function()
        node = get_first_folder:call(scene)
    end)
    local chapter_root = nil
    while node do
        local ok, nm = pcall(function() return get_name:call(node) end)
        if ok and nm == "Chapter" then
            chapter_root = node
            break
        end
        local ok2, nxt = pcall(function() return get_next:call(node) end)
        node = ok2 and nxt or nil
    end
    if not chapter_root then
        return
    end

    local active_chapter = nil
    local child = nil
    pcall(function() child = get_child:call(chapter_root) end)
    while child do
        local ok, active = pcall(function() return get_active:call(child) end)
        if ok and active then
            local ok2, nm = pcall(function() return get_name:call(child) end)
            if ok2 and nm then
                nm = tostring(nm)
                if not active_chapter or #nm > #active_chapter then
                    active_chapter = nm
                end
            end
        end
        local ok3, nxt = pcall(function() return get_next:call(child) end)
        child = ok3 and nxt or nil
    end
    if not active_chapter then
        return
    end

    local major, minor = tostring(active_chapter):match("^Chapter(%d+)_?(%d*)$")
    local chapter_number, scene_dir = "", ""
    if major then
        chapter_number = (minor ~= "") and (major .. "-" .. minor) or major
        scene_dir = string.format("c%02d", tonumber(major) or 0)
        if minor ~= "" then
            scene_dir = scene_dir .. "_" .. minor
        end
    end

    local sets = {}
    local seen_sets = {}
    local function walk_sets(folder, depth)
        if depth > 8 then
            return
        end
        local c = nil
        pcall(function() c = get_child:call(folder) end)
        while c do
            local ok, nm = pcall(function() return get_name:call(c) end)
            if ok and nm then
                nm = tostring(nm)
                if (nm:find("EnemySet") or nm:find("AnimalSet")) and not seen_sets[nm] then
                    local ok2, active = pcall(function() return get_active:call(c) end)
                    if ok2 and active then
                        seen_sets[nm] = true
                        sets[#sets + 1] = nm
                    end
                end
            end
            walk_sets(c, depth + 1)
            local ok3, nxt = pcall(function() return get_next:call(c) end)
            c = ok3 and nxt or nil
        end
    end
    local walk_root = nil
    pcall(function() child = get_child:call(chapter_root) end)
    while child do
        local ok, nm = pcall(function() return get_name:call(child) end)
        if ok and tostring(nm) == active_chapter then
            walk_root = child
            break
        end
        local ok2, nxt = pcall(function() return get_next:call(child) end)
        child = ok2 and nxt or nil
    end
    if walk_root then
        walk_sets(walk_root, 0)
    end
    table.sort(sets)

    local flows = {}
    if level_flow_controller_rt then
        local components = nil
        pcall(function()
            components = scene:call("findComponents(System.Type)", level_flow_controller_rt)
        end)
        local count = 0
        if components then
            pcall(function() count = components:call("get_Count") or 0 end)
        end
        for i = 0, count - 1 do
            pcall(function()
                local controller = components:call("get_Item", i)
                local go = controller and controller:call("get_GameObject")
                if not go then
                    return
                end
                local go_name = tostring(go:call("get_Name") or "")
                if go_name == "" then
                    return
                end
                local bt = go:call("getComponent(System.Type)", behavior_tree_rt)
                if not bt then
                    return
                end
                local tree_object = bt:get_tree(0):get_tree_object()
                local node_count = tree_object:get_node_count() or 0
                for n = 0, node_count - 1 do
                    local nd = tree_object:get_node(n)
                    local nm = nd and nd:get_name()
                    if nm and tostring(nm) ~= "root" then
                        flows[#flows + 1] = go_name .. "_" .. tostring(nm)
                    end
                end
            end)
        end
    end
    table.sort(flows)

    state.capture.context = {
        chapter_folder = active_chapter,
        chapter = chapter_number,
        scene_dir = scene_dir,
        sets = sets,
        flows = flows,
    }
end

state.capture_scene_path = function(set_name)
    local dir = state.capture.context.scene_dir or ""
    if dir == "" or not set_name or set_name == "" then
        return ""
    end
    return string.format("natives/stm/spawn/enemy/scene/%s/%s.scn.20", dir, tostring(set_name):lower())
end

state.capture_find_player = function()
    local go, xf = get_re8_player()
    if go and xf then
        return go, xf
    end

    local scene = get_scene()
    if not scene then
        return nil, nil
    end

    local first = nil
    pcall(function() first = scene:call("get_FirstTransform") end)
    if not first then
        return nil, nil
    end

    local stack = { first }
    local walked = 0
    while #stack > 0 and walked < 60000 do
        local xform = table.remove(stack)
        walked = walked + 1
        local found_go, found_xf = nil, nil
        pcall(function()
            local candidate = xform:call("get_GameObject")
            if candidate then
                local name = tostring(candidate:call("get_Name") or "")
                if name:match("^pl%d+$") then
                    found_go = candidate
                    found_xf = candidate:call("get_Transform")
                end
            end
            local child = xform:call("get_Child")
            while child do
                stack[#stack + 1] = child
                child = child:call("get_Next")
            end
            local next_xform = xform:call("get_Next")
            if next_xform then
                stack[#stack + 1] = next_xform
            end
        end)
        if found_go and found_xf then
            log_info(string.format("Capture: player found by tree walk after %d nodes "
                .. "(HitController hook cache was empty)", walked))
            re8_player_go = found_go
            return found_go, found_xf
        end
    end

    return nil, nil
end

state.capture_point = function(kind)
    if not IS_RE8 then
        return false
    end
    state.capture_store_load()

    local go, xf = state.capture_find_player()
    if not go or not xf then
        log_warn("Capture ignored: player transform not found")
        show_status_message("Capture failed: no player")
        return false
    end

    local position = get_transform_position(xf)
    if not position then
        show_status_message("Capture failed: no position")
        return false
    end

    local yaw = 0
    pcall(function()
        local euler = xf:call("get_LocalEulerAngle")
        if euler then
            yaw = math.deg(euler.y or 0)
        end
    end)

    state.capture_refresh_context(true)

    local point = {
        id = state.capture_uuid(),
        kind = (kind == "trigger") and "trigger" or "spawn",
        x = round_to_step(position.x, 0.01),
        y = round_to_step(position.y, 0.01),
        z = round_to_step(position.z, 0.01),
        yaw = round_to_step(yaw, 0.01),
        chapter = state.capture.context.chapter or "",
        scene = "",
        flow = "",
        zone_size = state.capture.form.zone_size or 2.0,
        description = "",
        saved = false,
    }

    state.capture.points[#state.capture.points + 1] = point
    if point.kind == "spawn" then
        state.capture.pending_spawn = point.id
    else
        state.capture.pending_trigger = point.id
    end

    cfg.dev_active_tab = "capture"
    state.capture_store_save()
    log_info(string.format("Captured %s point at %.2f, %.2f, %.2f (yaw %.2f)",
        point.kind, point.x, point.y, point.z, point.yaw))

    if cfg.spawn_capture_autosave and point.kind == "spawn" then
        if state.capture_save_row() then
            return true
        end
        return false
    end

    show_status_message(string.format("Captured %s point %s%s",
        point.kind, format_triplet(point.x, point.y, point.z),
        (point.description ~= "" and (" \"" .. point.description .. "\"") or "")))
    return true
end

state.capture_discard_last = function()
    local target_id = state.capture.pending_trigger or state.capture.pending_spawn
    if not target_id then
        show_status_message("Nothing to discard")
        return
    end
    for index, p in ipairs(state.capture.points) do
        if p.id == target_id then
            table.remove(state.capture.points, index)
            break
        end
    end
    if target_id == state.capture.pending_trigger then
        state.capture.pending_trigger = nil
    else
        state.capture.pending_spawn = nil
    end
    state.capture_store_save()
    show_status_message("Discarded last captured point")
end

state.capture_clear_pending = function()
    for _, id in ipairs({ state.capture.pending_spawn, state.capture.pending_trigger }) do
        for index, p in ipairs(state.capture.points) do
            if p.id == id and not p.saved then
                table.remove(state.capture.points, index)
                break
            end
        end
    end
    state.capture.pending_spawn = nil
    state.capture.pending_trigger = nil
    state.capture.pending_guid = nil
    state.capture_store_save()
end

state.capture_wipe_all = function()
    state.capture.rows_dirty = false
    state.capture.selected_guid = nil
    state.capture.rows = {}
    state.capture.csv_lines = {}
    state.capture.csv_present = false
    state.capture.points = {}
    state.capture.pending_spawn = nil
    state.capture.pending_trigger = nil
    state.capture.pending_guid = nil
    state.capture.last_csv_line = nil

    local cleared, failed = 0, 0
    for _, name in ipairs({
        state.capture_csv_path,
        state.capture_csv_path .. ".bak",
        "biorand_spawn_points.json",
    }) do
        local outcome = "absent"
        local probe = io.open(name, "r")
        if probe then
            probe:close()
            local ok, err = false, nil
            if os.remove then
                local called, result, reason = pcall(os.remove, name)
                ok = called and result ~= nil and result ~= false
                err = called and reason or result
            end
            if ok then
                outcome = "deleted"
            else
                local opened, file = pcall(io.open, name, "w")
                if opened and file then
                    file:close()
                    ok = true
                    outcome = "emptied"
                else
                    err = err or (opened and "could not open for write" or file)
                end
            end
            if ok then
                cleared = cleared + 1
            else
                failed = failed + 1
                outcome = "FAILED: " .. tostring(err)
            end
        end
        log_info("Wipe placements - " .. tostring(name) .. ": " .. outcome)
    end
    if failed == 0 then
        show_status_message("Wiped all captured points and saved rows")
        state.capture.last_message = "All placements wiped (" .. cleared .. " files cleared)"
    else
        show_status_message("Wipe incomplete: " .. failed .. " file(s) could not be cleared")
        state.capture.last_message = "Placements cleared in memory; " .. failed
            .. " file(s) could not be cleared (" .. cleared .. " cleared)"
    end
end

state.capture_orphaned_points = function()
    local out = {}
    for _, p in ipairs(state.capture.points) do
        if not p.saved and p.id ~= state.capture.pending_spawn and p.id ~= state.capture.pending_trigger then
            out[#out + 1] = p
        end
    end
    return out
end

state.capture_reselect_point = function(id)
    local point = state.capture_find_point(id)
    if not point or point.saved then
        return
    end
    if point.kind == "spawn" then
        state.capture.pending_spawn = id
    else
        state.capture.pending_trigger = id
    end
    state.capture_store_save()
    show_status_message(string.format("Reselected %s point", point.kind))
end

state.capture_delete_point = function(id)
    for index, p in ipairs(state.capture.points) do
        if p.id == id then
            table.remove(state.capture.points, index)
            break
        end
    end
    if state.capture.pending_spawn == id then
        state.capture.pending_spawn = nil
    end
    if state.capture.pending_trigger == id then
        state.capture.pending_trigger = nil
    end
    state.capture_store_save()
end

state.capture_csv_escape = function(value)
    local text = tostring(value or "")
    if text:find('[,"\n\r]') then
        return '"' .. text:gsub('"', '""') .. '"'
    end
    return text
end

state.capture_num = function(value)
    local n = tonumber(value) or 0
    local text = string.format("%.2f", n)
    text = text:gsub("0+$", ""):gsub("%.$", "")
    if text == "-0" or text == "" then
        text = "0"
    end
    return text
end

state.capture_build_row = function()
    local spawn = state.capture_find_point(state.capture.pending_spawn)
    if not spawn then
        return nil, "no spawn point captured"
    end

    local form = state.capture.form
    local context = state.capture.context

    local scene = form.scene_custom or ""
    if scene == "" then
        local set_name = context.sets[form.scene_index]
        scene = state.capture_scene_path(set_name)
    end
    if scene == "" then
        return nil, "no enemy set scene selected"
    end

    local enemy = state.capture_enemy_keys[form.enemy_index] or ""
    if enemy == "" then
        return nil, "no enemy selected"
    end

    local flow = ""
    if form.flow_index > 1 then
        flow = context.flows[form.flow_index - 1] or ""
    end

            local despawn_flow = ""
            if form.despawn_flow_index and form.despawn_flow_index > 1 then
                despawn_flow = context.flows[form.despawn_flow_index - 1] or ""
            end

            local trigger = state.capture_find_point(state.capture.pending_trigger)

    if not state.capture.pending_guid or state.capture.pending_guid == "" then
        state.capture.pending_guid = state.capture_uuid()
    end
    local guid = state.capture.pending_guid
    if not guid or guid == "" then
        return nil, "guid generation failed"
    end

    return {
        guid = guid,
        chapter = (spawn.chapter ~= "" and spawn.chapter) or context.chapter or "",
        scene = scene,
        enemy = enemy,
        description = form.description or "",
        tags = form.tags or "",
        include = form.include or "",
        exclude = form.exclude or "",
        group = form.group or "",
        x = spawn.x, y = spawn.y, z = spawn.z, yaw = spawn.yaw,
        flow = flow,
                despawn_flow = despawn_flow,
                zone = trigger and { x = trigger.x, y = trigger.y, z = trigger.z } or nil,
        zone_size = form.zone_size or 2.0,
        delay = form.delay or 0,
        respawn = form.respawn == true,
        respawn_interval = form.respawn_interval or 0,
        respawn_limit = form.respawn_limit or 0,
        zone_max_enemies = (form.zone_max_enemies and form.zone_max_enemies > 0) and form.zone_max_enemies or nil,
        zone_repeat_seconds = (form.zone_repeat_seconds and form.zone_repeat_seconds > 0) and form.zone_repeat_seconds or nil,
        spawn_id = spawn.id,
        trigger_id = trigger and trigger.id or nil,
    }
end

state.capture_row_to_csv = function(row)
    local esc = state.capture_csv_escape
    local num = state.capture_num
    local fields = {
        row.guid,
        esc(row.chapter),
        esc(row.scene),
        esc(row.enemy),
        esc(row.description),
        esc(row.tags),
        esc(row.include),
        esc(row.exclude),
        esc(row.group),
        num(row.x), num(row.y), num(row.z), num(row.yaw),
        esc(row.flow),
                esc(row.despawn_flow),
                row.zone and num(row.zone.x) or "",
        row.zone and num(row.zone.y) or "",
        row.zone and num(row.zone.z) or "",
        row.zone and num(row.zone_size) or "",
        num(row.delay),
        row.respawn and "true" or "false",
        num(row.respawn_interval),
        num(row.respawn_limit),
        row.zone_max_enemies and num(row.zone_max_enemies) or "",
        row.zone_repeat_seconds and num(row.zone_repeat_seconds) or "",
        row.extra_raw or ",,,,,,,",
    }
    return table.concat(fields, ",")
end

state.capture_append_csv = function(line, guid)
    if not guid or guid == "" then
        return false, "refusing to write a row with an empty Guid"
    end

    local path = "enemySpawnSets.csv"
    local existing = nil
    local handle = io.open(path, "r")
    if handle then
        existing = handle:read("*a")
        handle:close()
    end

    if existing and existing ~= "" then
        local first_line = existing:match("^([^\r\n]*)")
        if first_line ~= state.capture_csv_header then
            return false, "existing CSV has a different header - not touching it"
        end
        if existing:find(guid, 1, true) then
            return true, "row already present, nothing appended"
        end
    end

    local out = io.open(path, "a")
    if not out then
        return false, "could not open " .. path .. " for append"
    end

    local ok, err = pcall(function()
        if not existing or existing == "" then
            out:write(state.capture_csv_header .. "\n")
        elseif not existing:match("\n$") then
            out:write("\n")
        end
        out:write(line .. "\n")
    end)
    out:close()
    if not ok then
        return false, tostring(err)
    end
    return true, "appended"
end

-- == Saved-row editing, keyed by Guid ==

state.capture_csv_path = "enemySpawnSets.csv"

state.capture_csv_split = function(line)
    local fields = {}
    local current = {}
    local in_quotes = false
    local index = 1
    local length = #line
    while index <= length do
        local char = line:sub(index, index)
        if in_quotes then
            if char == '"' then
                if line:sub(index + 1, index + 1) == '"' then
                    current[#current + 1] = '"'
                    index = index + 1
                else
                    in_quotes = false
                end
            else
                current[#current + 1] = char
            end
        elseif char == '"' then
            in_quotes = true
        elseif char == "," then
            fields[#fields + 1] = table.concat(current)
            current = {}
        else
            current[#current + 1] = char
        end
        index = index + 1
    end
    fields[#fields + 1] = table.concat(current)
    return fields
end

state.capture_rows_reload = function()
    state.capture.rows = {}
    state.capture.csv_lines = {}
    state.capture.csv_present = false

    local handle = io.open(state.capture_csv_path, "r")
    if not handle then
        return
    end
    local content = handle:read("*a")
    handle:close()
    if not content or content == "" then
        return
    end

    local raw = {}
    for line in content:gmatch("([^\r\n]*)\r?\n?") do
        raw[#raw + 1] = line
    end
    while #raw > 0 and raw[#raw] == "" do
        raw[#raw] = nil
    end
    if #raw == 0 then
        return
    end
    if raw[1] ~= state.capture_csv_header then
        state.capture.last_message = "CSV header not recognised - editing disabled"
        return
    end

    state.capture.csv_present = true
    for index = 2, #raw do
        state.capture.csv_lines[index - 1] = raw[index]
    end

    for line_index, line in ipairs(state.capture.csv_lines) do
        if line ~= "" then
            local f = state.capture_csv_split(line)
            local guid = f[1]
            if #f >= 22 and guid and guid:match("^%x+%-%x+%-%x+%-%x+%-%x+$") then
                local zone = nil
                            if f[16] ~= "" then
                                zone = { x = tonumber(f[16]) or 0, y = tonumber(f[17]) or 0, z = tonumber(f[18]) or 0 }
                end
                state.capture.rows[#state.capture.rows + 1] = {
                    guid = guid,
                    line_index = line_index,
                    chapter = f[2], scene = f[3], enemy = f[4], description = f[5],
                    tags = f[6], include = f[7], exclude = f[8], group = f[9],
                    x = tonumber(f[10]) or 0, y = tonumber(f[11]) or 0, z = tonumber(f[12]) or 0,
                    yaw = tonumber(f[13]) or 0,
                    flow = f[14],
                                despawn_flow = f[15],
                                zone = zone,
                                zone_size = tonumber(f[19]) or 2,
                                delay = tonumber(f[20]) or 0,
                                respawn = (f[21] == "true"),
                                respawn_interval = tonumber(f[22]) or 0,
                                respawn_limit = tonumber(f[23]) or 0,
                                zone_max_enemies = tonumber(f[24]),
                                zone_repeat_seconds = tonumber(f[25]),
                                extra_raw = table.concat({ f[26] or "", f[27] or "", f[28] or "",
                                    f[29] or "", f[30] or "", f[31] or "", f[32] or "", f[33] or "" }, ","),
                            }
            end
        end
    end
end

state.capture_rows_flush = function()
    if not state.capture.csv_present then
        return false, "no CSV to write"
    end

    local lines = {}
    for index, line in ipairs(state.capture.csv_lines) do
        lines[index] = line
    end
    for _, row in ipairs(state.capture.rows) do
        if row.line_index and lines[row.line_index] ~= nil then
            if row.deleted then
                lines[row.line_index] = false
            else
                lines[row.line_index] = state.capture_row_to_csv(row)
            end
        end
    end

    local previous = io.open(state.capture_csv_path, "r")
    if previous then
        local content = previous:read("*a")
        previous:close()
        local backup = io.open(state.capture_csv_path .. ".bak", "w")
        if backup then
            backup:write(content or "")
            backup:close()
        end
    end

    local out = io.open(state.capture_csv_path, "w")
    if not out then
        return false, "could not open CSV for writing"
    end
    local ok, err = pcall(function()
        out:write(state.capture_csv_header .. "\n")
        for _, line in ipairs(lines) do
            if line ~= false then
                out:write(line .. "\n")
            end
        end
    end)
    out:close()
    if not ok then
        return false, tostring(err)
    end

    state.capture_rows_reload()
    state.capture_store_save()
    return true
end

state.capture_rows_touch = function()
    state.capture.rows_dirty = true
    state.capture.rows_dirty_at = os.clock()
end

state.capture_rows_maybe_flush = function()
    if not state.capture.rows_dirty then
        return
    end
    if (os.clock() - (state.capture.rows_dirty_at or 0)) < 0.4 then
        return
    end
    local probe = io.open(state.capture_csv_path, "r")
    if not probe then
        state.capture.rows_dirty = false
        return
    end
    probe:close()
    state.capture.rows_dirty = false
    local guid = state.capture.selected_guid
    local ok, err = state.capture_rows_flush()
    if not ok then
        state.capture.last_message = "CSV update failed: " .. tostring(err)
        log_warn(state.capture.last_message)
    else
        state.capture.selected_guid = guid
    end
end

state.capture_nudge_target = "spawn"

state.capture_nudge_selected = function(dx, dy, dz, dyaw)
    local row = state.capture_selected_row()
    if not row then
        return false
    end

    local zone = (state.capture_nudge_target == "zone") and row.zone or nil
    if zone then
        zone.x = round_to_step(zone.x + dx, 0.01)
        zone.y = round_to_step(zone.y + dy, 0.01)
        zone.z = round_to_step(zone.z + dz, 0.01)
    else
        row.x = round_to_step(row.x + dx, 0.01)
        row.y = round_to_step(row.y + dy, 0.01)
        row.z = round_to_step(row.z + dz, 0.01)
        if dyaw ~= 0 then
            local yaw = row.yaw + dyaw
            while yaw > 180 do yaw = yaw - 360 end
            while yaw <= -180 do yaw = yaw + 360 end
            row.yaw = round_to_step(yaw, 0.01)
        end
    end

    state.capture_rows_touch()
    return true
end

state.capture_selected_row = function()
    if not state.capture.selected_guid then
        return nil
    end
    for _, row in ipairs(state.capture.rows or {}) do
        if row.guid == state.capture.selected_guid then
            return row
        end
    end
    return nil
end

state.capture_cycle_selected = function(direction)
    local rows = state.capture.rows or {}
    if #rows == 0 then
        show_status_message("No saved rows to cycle")
        return
    end
    local index = nil
    for i, row in ipairs(rows) do
        if row.guid == state.capture.selected_guid then
            index = i
            break
        end
    end
    if not index then
        index = (direction > 0) and 1 or #rows
    else
        index = index + direction
        if index < 1 then index = #rows end
        if index > #rows then index = 1 end
    end
    local row = rows[index]
    state.capture.selected_guid = row.guid
    show_status_message(string.format("Selected row %d/%d: %s", index, #rows,
        (row.description ~= "" and row.description) or row.enemy or "row"))
end

state.capture_warp_to_selected = function()
    if not IS_RE8 then
        show_status_message("Warp is RE8-only in this file")
        return false
    end
    local row = state.capture_selected_row()
    if not row then
        show_status_message("No selected row to warp to - cycle or click one first")
        return false
    end
    local go, xf = state.capture_find_player()
    if not go or not xf then
        show_status_message("Warp failed: no player")
        return false
    end
    local pos = Vector3f.new(row.x, row.y, row.z)
    local cc = get_component(go, character_controller_rt)
    if cc then
        pcall(function() cc:call("warp") end)
    end
    local ok = pcall(function() xf:call("set_Position", pos) end)
    if cc then
        pcall(function() cc:call("warp") end)
    end
    if ok then
        show_status_message(string.format("Warped to %s", format_triplet(row.x, row.y, row.z)))
        return true
    end
    show_status_message("Warp failed")
    return false
end

state.capture_delete_row = function(guid)
    for _, row in ipairs(state.capture.rows or {}) do
        if row.guid == guid then
            row.deleted = true
            local ok, err = state.capture_rows_flush()
            if ok then
                state.capture.last_message = "Deleted row " .. guid
                show_status_message("Deleted placement row")
                if state.capture.selected_guid == guid then
                    state.capture.selected_guid = nil
                end
            else
                row.deleted = nil
                state.capture.last_message = "Delete failed: " .. tostring(err)
                show_status_message(state.capture.last_message)
            end
            return ok
        end
    end
    return false
end

state.capture_row_editor = function(row)
    imgui.text_colored("Editing " .. row.guid, 0xFFAAAAAA)

    local target_zone = (state.capture_nudge_target == "zone")
    if imgui.button((target_zone and "  " or "* ") .. "Move SPAWN##bio_row_t_spawn") then
        state.capture_nudge_target = "spawn"
    end
    imgui.same_line()
    if imgui.button((target_zone and "* " or "  ") .. "Move TRIGGER##bio_row_t_zone") then
        state.capture_nudge_target = "zone"
    end
    imgui.same_line()
    imgui.text_colored(string.format("Numpad 4/8/6/2 move, 1/3 height, 7/9 yaw, / = precise (%s)",
        cfg.precise_mode and "0.01m" or "0.05m"), 0xFFAAAAAA)
    if target_zone and not row.zone then
        imgui.text_colored("This row has no trigger - enable \"Has trigger zone\" below first.", 0xFFFFAA55)
    end

    local live = (target_zone and row.zone) or row
    imgui.text_colored(string.format("%s  %s%s",
        target_zone and "TRIGGER" or "SPAWN  ",
        format_triplet(live.x, live.y, live.z),
        target_zone and "" or string.format("   yaw %.2f", row.yaw or 0)), 0xFF44FF88)

    local dirty = false

    local cx, vx = imgui.drag_float("X##bio_row_x", row.x, 0.05, -99999, 99999, "%.2f")
    if cx then row.x = vx dirty = true end
    local cy, vy = imgui.drag_float("Y##bio_row_y", row.y, 0.05, -99999, 99999, "%.2f")
    if cy then row.y = vy dirty = true end
    local cz, vz = imgui.drag_float("Z##bio_row_z", row.z, 0.05, -99999, 99999, "%.2f")
    if cz then row.z = vz dirty = true end
    local cyaw, vyaw = imgui.drag_float("Yaw##bio_row_yaw", row.yaw, 1.0, -360, 360, "%.2f")
    if cyaw then row.yaw = vyaw dirty = true end

    if imgui.button("Move spawn to me##bio_row_here") then
        local go, xf = state.capture_find_player()
        if go and xf then
            local position = get_transform_position(xf)
            if position then
                row.x = round_to_step(position.x, 0.01)
                row.y = round_to_step(position.y, 0.01)
                row.z = round_to_step(position.z, 0.01)
                pcall(function()
                    local euler = xf:call("get_LocalEulerAngle")
                    if euler then
                        row.yaw = round_to_step(math.deg(euler.y or 0), 0.01)
                    end
                end)
                dirty = true
            end
        else
            show_status_message("Move failed: no player")
        end
    end

    local enemy_index = 1
    for index, key in ipairs(state.capture_enemy_keys) do
        if key == row.enemy then
            enemy_index = index
            break
        end
    end
    local ce, ve = imgui.combo("Enemy##bio_row_enemy", enemy_index, state.capture_enemy_labels)
    if ce then
        row.enemy = state.capture_enemy_keys[ve] or row.enemy
        dirty = true
    end

    local flow_labels = { "(from chapter start)" }
    local flow_index = 1
    for _, name in ipairs(state.capture.context.flows or {}) do
        flow_labels[#flow_labels + 1] = name
        if name == row.flow then
            flow_index = #flow_labels
        end
    end
    local cf, vf = imgui.combo("Flow state##bio_row_flow", flow_index, flow_labels)
    if cf then
        row.flow = (vf > 1) and (flow_labels[vf] or "") or ""
        dirty = true
    end

            local despawn_labels = { "(no despawn)" }
            local despawn_index = 1
            for _, name in ipairs(state.capture.context.flows or {}) do
                despawn_labels[#despawn_labels + 1] = name
                if name == row.despawn_flow then
                    despawn_index = #despawn_labels
                end
            end
            local cdf, vdf = imgui.combo("Despawn at flow##bio_row_despawnflow", despawn_index, despawn_labels)
            if cdf then
                row.despawn_flow = (vdf > 1) and (despawn_labels[vdf] or "") or ""
                dirty = true
            end

    row.description = state.capture_text_field("Description##bio_row_desc", row.description, 400)

    local has_zone = row.zone ~= nil
    local cz2, vz2 = imgui.checkbox("Has trigger zone##bio_row_haszone", has_zone)
    if cz2 then
        if vz2 then
            row.zone = { x = row.x, y = row.y, z = row.z }
        else
            row.zone = nil
        end
        dirty = true
    end
    if row.zone then
        local zx, zvx = imgui.drag_float("Trigger X##bio_row_zx", row.zone.x, 0.05, -99999, 99999, "%.2f")
        if zx then row.zone.x = zvx dirty = true end
        local zy, zvy = imgui.drag_float("Trigger Y##bio_row_zy", row.zone.y, 0.05, -99999, 99999, "%.2f")
        if zy then row.zone.y = zvy dirty = true end
        local zz, zvz = imgui.drag_float("Trigger Z##bio_row_zz", row.zone.z, 0.05, -99999, 99999, "%.2f")
        if zz then row.zone.z = zvz dirty = true end
        local zs, zvs = imgui.drag_float("Trigger size##bio_row_zs", row.zone_size, 0.1, 0.1, 50.0, "%.2f")
        if zs then row.zone_size = zvs dirty = true end
        local zme, zmev = imgui.drag_float("Max enemies alive (0=off)##bio_row_zme", row.zone_max_enemies or 0, 1.0, 0.0, 99.0, "%.0f")
        if zme then row.zone_max_enemies = (zmev > 0) and zmev or nil dirty = true end
        local zrs, zrsv = imgui.drag_float("Repeat every (s, 0=once)##bio_row_zrs", row.zone_repeat_seconds or 0, 0.5, 0.0, 600.0, "%.2f")
        if zrs then row.zone_repeat_seconds = (zrsv > 0) and zrsv or nil dirty = true end
        if imgui.button("Move trigger to me##bio_row_zone_here") then
            local go, xf = state.capture_find_player()
            local position = xf and get_transform_position(xf)
            if position then
                row.zone.x = round_to_step(position.x, 0.01)
                row.zone.y = round_to_step(position.y, 0.01)
                row.zone.z = round_to_step(position.z, 0.01)
                dirty = true
            end
        end
    end

    if imgui.tree_node("Randomization / timing##bio_row_extra") then
        row.tags = state.capture_text_field("Tags##bio_row_tags", row.tags, 300)
        row.include = state.capture_text_field("Include##bio_row_inc", row.include, 300)
        row.exclude = state.capture_text_field("Exclude##bio_row_exc", row.exclude, 300)
        row.group = state.capture_text_field("Group##bio_row_grp", row.group, 300)
        row.scene = state.capture_text_field("Scene##bio_row_scene", row.scene, 460)
        imgui.tree_pop()
    end

    imgui.text_colored(state.capture_row_to_csv(row), 0xFF66FF66)

    if imgui.button("Delete row##bio_row_delete") then
        state.capture_delete_row(row.guid)
        return
    end
    imgui.same_line()
    if imgui.button("Copy row##bio_row_copy") then
        pcall(imgui.set_clipboard, state.capture_row_to_csv(row))
        show_status_message("Row copied to clipboard")
    end
    imgui.same_line()
    if imgui.button("Deselect##bio_row_deselect") then
        state.capture.selected_guid = nil
    end

    if row.line_index and state.capture.csv_lines
        and state.capture.csv_lines[row.line_index] ~= state.capture_row_to_csv(row) then
        dirty = true
    end
    if dirty then
        state.capture_rows_touch()
    end
end

state.capture_rows_panel = function()
    local rows = state.capture.rows or {}
    imgui.text_colored(string.format("Saved rows in enemySpawnSets.csv: %d", #rows), 0xFFAAAAAA)
    imgui.same_line()
    if imgui.button("Reload from file##bio_rows_reload") then
        state.capture_rows_reload()
    end
    imgui.same_line()
    if imgui.button("Sync JSON <-> CSV##bio_rows_sync") then
        state.capture_sync_stores()
    end
    if state.capture.last_sync then
        imgui.text_colored(tostring(state.capture.last_sync), 0xFFFFCC55)
    end

    if #rows == 0 then
        imgui.text_colored("None yet - press the capture key to author one.", 0xFFAAAAAA)
        return
    end

    if imgui.button("< Prev (,)##bio_wp_prev") then
        state.capture_cycle_selected(-1)
    end
    imgui.same_line()
    if imgui.button("Next > (.)##bio_wp_next") then
        state.capture_cycle_selected(1)
    end
    imgui.same_line()
    if imgui.button("Warp to selected (Enter)##bio_wp_warp") then
        state.capture_warp_to_selected()
    end
    if state.capture.selected_guid then
        local sel = state.capture_selected_row()
        if sel then
            imgui.same_line()
            imgui.text_colored(string.format("-> %s", (sel.description ~= "" and sel.description) or sel.enemy or "row"),
                0xFF88DDFF)
        end
    end

    if imgui.begin_table("bio_rows_table", 6, 0, Vector2f.new(0, 0), 0) then
        imgui.table_setup_column("", 16, 60, 0)
        imgui.table_setup_column("Enemy", 16, 110, 0)
        imgui.table_setup_column("Description", 16, 190, 0)
        imgui.table_setup_column("Position", 16, 170, 0)
        imgui.table_setup_column("Flow", 16, 150, 0)
        imgui.table_setup_column("Zone", 0, 1, 0)
        imgui.table_headers_row()

        for index, row in ipairs(rows) do
            local selected = (row.guid == state.capture.selected_guid)
            local color = selected and 0xFF44FF88 or 0xFFFFFFFF
            imgui.table_next_row()

            imgui.table_next_column()
            if imgui.button((selected and "* " or "") .. tostring(index) .. "##bio_row_sel_" .. row.guid) then
                state.capture.selected_guid = selected and nil or row.guid
            end

            imgui.table_next_column()
            imgui.text_colored(tostring(row.enemy), color)

            imgui.table_next_column()
            imgui.text_colored(clamp_text(row.description ~= "" and row.description or "-", 28), color)

            imgui.table_next_column()
            imgui.text_colored(format_triplet(row.x, row.y, row.z), color)

            imgui.table_next_column()
                        imgui.text_colored(clamp_text((row.flow ~= "" and row.flow) or "-", 22), color)
                        if row.despawn_flow and row.despawn_flow ~= "" then
                            imgui.text_colored("despawn: " .. clamp_text(row.despawn_flow, 18), 0xFFFF8888)
                        end

                        imgui.table_next_column()
            imgui.text_colored(row.zone and string.format("%.1fm box", row.zone_size or 2) or "-", color)
        end
        imgui.end_table()
    end
end

state.capture_save_row = function()
    local row, err = state.capture_build_row()
    if not row then
        state.capture.last_message = "Cannot save: " .. tostring(err)
        show_status_message(state.capture.last_message)
        return false
    end

    local line = state.capture_row_to_csv(row)
    local ok, message = state.capture_append_csv(line, row.guid)
    if not ok then
        state.capture.last_message = "CSV write failed: " .. tostring(message)
        log_warn(state.capture.last_message)
        show_status_message(state.capture.last_message)
        return false
    end

    local spawn = state.capture_find_point(row.spawn_id)
    local trigger = state.capture_find_point(row.trigger_id)
    if spawn then
        spawn.saved = true
        spawn.row_guid = row.guid
        spawn.scene = row.scene
        spawn.flow = row.flow
            spawn.despawn_flow = row.despawn_flow
            spawn.description = row.description
        spawn.chapter = row.chapter
        spawn.zone_size = row.zone_size
    end
    if spawn and trigger then
        spawn.pair = trigger.id
    end

    state.capture.pending_spawn = nil
    state.capture.pending_guid = nil
    state.capture.form.description = ""
    state.capture_store_save()

    state.capture_rows_reload()

    state.capture.last_csv_line = line
    state.capture.last_message = string.format("Saved row %s (%s)", row.guid, tostring(message))
    log_info("Spawn capture: " .. state.capture.last_message)
    log_info("Spawn capture row: " .. line)
    show_status_message(string.format("CSV row saved: %s at %s%s",
        row.enemy,
        format_triplet(row.x, row.y, row.z),
        row.zone and " + zone" or ""))
    return true
end

state.capture_process_input = function()
    if not IS_RE8 then
        return
    end

    local physical_down = is_key_down(cfg.spawn_capture_key or 0x42)
    local shift_down = is_key_down(0x10) or is_key_down(0xA0) or is_key_down(0xA1)
    local spawn_down = physical_down and not shift_down
    local trigger_down = physical_down and shift_down

    if state.capture.text_active_frames > 0 then
        state.capture.text_active_frames = state.capture.text_active_frames - 1
        state.capture.was_spawn_down = spawn_down
        state.capture.was_trigger_down = trigger_down
        return
    end

    if state.capture.rebinding then
        state.capture.was_spawn_down = spawn_down
        state.capture.was_trigger_down = trigger_down
        return
    end

    local spawn_edge = spawn_down and not state.capture.was_spawn_down
    local trigger_edge = trigger_down and not state.capture.was_trigger_down
    state.capture.was_spawn_down = spawn_down
    state.capture.was_trigger_down = trigger_down

    if spawn_edge then
        state.capture_point("spawn")
    elseif trigger_edge then
        state.capture_point("trigger")
    elseif not physical_down and key_just_pressed("capture_deselect_trigger", cfg.spawn_capture_deselect_trigger_key) then
        if state.capture.pending_trigger then
            state.capture.pending_trigger = nil
            state.capture_store_save()
            show_status_message("Trigger deselected (point kept in Unsaved captured points)")
        else
            show_status_message("No trigger to deselect")
        end
    end
end

state.capture_text_field = function(label, value, width)
    if width then
        imgui.push_item_width(width)
    end
    local changed, new_value = imgui.input_text(label, value or "", 0)
    if width then
        imgui.pop_item_width()
    end
    local ok, active = pcall(imgui.is_item_active)
    if ok and active then
        state.capture.text_active_frames = 4
    end
    if changed then
        return new_value
    end
    return value
end


state.capture_create_form = function()
    local form = state.capture.form
    local context = state.capture.context
    local spawn = state.capture_find_point(state.capture.pending_spawn)
    local trigger = state.capture_find_point(state.capture.pending_trigger)

    if #context.sets > 0 then
        local labels = {}
        for index, set_name in ipairs(context.sets) do
            labels[index] = set_name
        end
        if form.scene_index > #labels then
            form.scene_index = 1
        end
        local set_changed, set_value = imgui.combo("Enemy set##bio_cap_set", form.scene_index, labels)
        if set_changed then
            form.scene_index = set_value
        end
        imgui.text_colored("  -> " .. state.capture_scene_path(context.sets[form.scene_index] or ""), 0xFFAAAAAA)
    else
        imgui.text_colored("No active EnemySet/AnimalSet folder found - use the override below.", 0xFFFFAA55)
    end
    if imgui.button((state.capture.show_scene_override and "Hide scene override" or "Scene override...")
            .. "##bio_cap_scene_toggle") then
        state.capture.show_scene_override = not state.capture.show_scene_override
    end
    if state.capture.show_scene_override then
        form.scene_custom = state.capture_text_field("Scene override##bio_cap_scene", form.scene_custom, 460)
    end

    if form.enemy_index > #state.capture_enemy_keys then
        form.enemy_index = 1
    end
    local enemy_changed, enemy_value = imgui.combo("Enemy##bio_cap_enemy", form.enemy_index, state.capture_enemy_labels)
    if enemy_changed then
        form.enemy_index = enemy_value
    end

    local flow_labels = { "(from chapter start)" }
    for _, flow_name in ipairs(context.flows) do
        flow_labels[#flow_labels + 1] = flow_name
    end
    if form.flow_index > #flow_labels then
        form.flow_index = 1
    end
    local flow_changed, flow_value = imgui.combo("Flow state##bio_cap_flow", form.flow_index, flow_labels)
    if flow_changed then
        form.flow_index = flow_value
    end

            local despawn_labels = { "(no despawn)" }
            for _, flow_name in ipairs(context.flows) do
                despawn_labels[#despawn_labels + 1] = flow_name
            end
            if form.despawn_flow_index > #despawn_labels then
                form.despawn_flow_index = 1
            end
            local despawn_changed, despawn_value = imgui.combo("Despawn at flow##bio_cap_despawnflow", form.despawn_flow_index, despawn_labels)
            if despawn_changed then
                form.despawn_flow_index = despawn_value
            end

    form.description = state.capture_text_field("Description##bio_cap_desc", form.description, 460)

    if spawn then
        local cx, vx = imgui.drag_float("X##bio_cap_x", spawn.x, 0.05, -99999, 99999, "%.2f")
        if cx then spawn.x = vx end
        local cy, vy = imgui.drag_float("Y##bio_cap_y", spawn.y, 0.05, -99999, 99999, "%.2f")
        if cy then spawn.y = vy end
        local cz, vz = imgui.drag_float("Z##bio_cap_z", spawn.z, 0.05, -99999, 99999, "%.2f")
        if cz then spawn.z = vz end
        local cyaw, vyaw = imgui.drag_float("Yaw##bio_cap_yaw", spawn.yaw, 1.0, -360, 360, "%.2f")
        if cyaw then spawn.yaw = vyaw end
    else
        imgui.text_colored(string.format(
            "SPAWN not captured - press the capture key (VK 0x%02X) where the enemy should appear.",
            cfg.spawn_capture_key or 0x42), 0xFFFFCC55)
    end

    if trigger then
        local tx, vtx = imgui.drag_float("Trigger X##bio_cap_tx", trigger.x, 0.05, -99999, 99999, "%.2f")
        if tx then trigger.x = vtx end
        local ty, vty = imgui.drag_float("Trigger Y##bio_cap_ty", trigger.y, 0.05, -99999, 99999, "%.2f")
        if ty then trigger.y = vty end
        local tz, vtz = imgui.drag_float("Trigger Z##bio_cap_tz", trigger.z, 0.05, -99999, 99999, "%.2f")
        if tz then trigger.z = vtz end
        local zs, zvs = imgui.drag_float("Trigger size##bio_cap_zone", form.zone_size, 0.1, 0.1, 50.0, "%.2f")
        if zs then
            form.zone_size = zvs
            trigger.zone_size = zvs
        end
        local zme, zmev = imgui.drag_float("Max enemies alive (0=off)##bio_cap_zme", form.zone_max_enemies, 1.0,
            0.0, 99.0, "%.0f")
        if zme then form.zone_max_enemies = zmev end
        local zrs, zrsv = imgui.drag_float("Repeat every (s, 0=once)##bio_cap_zrs", form.zone_repeat_seconds, 0.5,
            0.0, 600.0, "%.2f")
        if zrs then form.zone_repeat_seconds = zrsv end
        if imgui.button("Deselect trigger##bio_cap_trig_desel") then
            state.capture.pending_trigger = nil
            state.capture_store_save()
            show_status_message("Trigger deselected (point kept in Unsaved captured points)")
        end
    else
        imgui.text_colored(string.format(
            "No trigger captured - row spawns without one. Shift + capture key (VK 0x%02X) to attach one.",
            cfg.spawn_capture_key or 0x42), 0xFF8888AA)
    end

    if imgui.tree_node("Advanced (tags, respawn, timing)##bio_cap_extra") then
        form.tags = state.capture_text_field("Tags##bio_cap_tags", form.tags, 320)
        form.include = state.capture_text_field("Include##bio_cap_inc", form.include, 320)
        form.exclude = state.capture_text_field("Exclude##bio_cap_exc", form.exclude, 320)
        form.group = state.capture_text_field("Group##bio_cap_grp", form.group, 320)
        local delay_changed, delay_value = imgui.drag_float("Delay (s)##bio_cap_delay", form.delay, 0.1, 0.0, 600.0, "%.2f")
        if delay_changed then
            form.delay = delay_value
        end
        local respawn_changed, respawn_value = imgui.checkbox("Respawn##bio_cap_respawn", form.respawn)
        if respawn_changed then
            form.respawn = respawn_value
        end
        local ri_changed, ri_value = imgui.drag_float("Respawn interval (s)##bio_cap_ri", form.respawn_interval,
            0.5, 0.0, 600.0, "%.2f")
        if ri_changed then
            form.respawn_interval = ri_value
        end
        local rl_changed, rl_value = imgui.drag_float("Respawn limit##bio_cap_rl", form.respawn_limit,
            1.0, 0.0, 99.0, "%.0f")
        if rl_changed then
            form.respawn_limit = rl_value
        end
        imgui.text_colored("Delay and Respawn are wired through to the spawn param but untested in game.", 0xFFAAAAAA)
        imgui.tree_pop()
    end

    imgui.separator()

    local preview_row, preview_error = state.capture_build_row()
    if preview_row then
        imgui.text_colored("Row preview:", 0xFFAAAAAA)
        imgui.text_colored(state.capture_row_to_csv(preview_row), 0xFF66FF66)
    else
        imgui.text_colored("CANNOT SAVE: " .. tostring(preview_error), 0xFF5555FF)
    end

    local pushed = 0
    for _, col in ipairs({ { 21, 0xFF2E8A3A }, { 22, 0xFF3AAA4A }, { 23, 0xFF226A2A } }) do
        if pcall(imgui.push_style_color, col[1], col[2]) then
            pushed = pushed + 1
        end
    end
    if imgui.button("Save row##bio_cap_save") then
        state.capture_save_row()
    end
    for _ = 1, pushed do
        pcall(imgui.pop_style_color, 1)
    end

    if imgui.button("Cancel row##bio_cap_cancel") then
        state.capture_clear_pending()
        state.capture.last_message = "Pending row cancelled"
    end
    imgui.same_line()
    if imgui.button("Discard last point##bio_cap_discard") then
        state.capture_discard_last()
    end
    if state.capture.last_csv_line then
        imgui.same_line()
        if imgui.button("Copy last row to clipboard##bio_cap_copy") then
            pcall(imgui.set_clipboard, state.capture.last_csv_line)
            show_status_message("Row copied to clipboard")
        end
    end

    if state.capture.last_message then
        imgui.text_colored(tostring(state.capture.last_message), 0xFFFFCC55)
    end
end

state.dev_tab_capture = function()
    if not IS_RE8 then
        imgui.text_colored("RE8 only - enemy placements are an RE8 BioRand feature.", 0xFFAAAAAA)
        return
    end

    state.capture_store_load()
    state.capture_refresh_context(false)

    local context = state.capture.context
    local spawn = state.capture_find_point(state.capture.pending_spawn)
    local trigger = state.capture_find_point(state.capture.pending_trigger)
    local editing_row = state.capture_selected_row()

    imgui.text_colored(string.format("Chapter %s  (%s)  scene dir: %s",
        context.chapter ~= "" and context.chapter or "?",
        tostring(context.chapter_folder or "?"),
        context.scene_dir ~= "" and context.scene_dir or "?"), 0xFFAAAAAA)

    -- == 1. Capture status ==
    imgui.separator()
    if spawn then
        imgui.text_colored(string.format("SPAWN captured: %s  yaw %.1f",
            format_triplet(spawn.x, spawn.y, spawn.z), spawn.yaw or 0), 0xFF00AAFF)
    else
        imgui.text_colored(string.format("SPAWN not captured - press the capture key (VK 0x%02X).",
            cfg.spawn_capture_key or 0x42), 0xFF8888AA)
    end
    if trigger then
        imgui.text_colored(string.format("TRIGGER captured: %s  size %.2fm",
            format_triplet(trigger.x, trigger.y, trigger.z), trigger.zone_size or 2.0), 0xFFFF66FF)
    else
        imgui.text_colored("TRIGGER not captured - row spawns without one.", 0xFF8888AA)
    end

    local orphaned = state.capture_orphaned_points()
    if #orphaned > 0 then
        if imgui.tree_node(string.format("Unsaved captured points (%d)##bio_cap_orphans", #orphaned)) then
            for _, p in ipairs(orphaned) do
                local kind_col = (p.kind == "trigger") and 0xFFFF66FF or 0xFF00AAFF
                local desc = (p.description ~= "" and p.description) or "(no description)"
                imgui.text_colored(string.format("%s  %s  %s", p.kind:upper(),
                    format_triplet(p.x, p.y, p.z), desc), kind_col)
                imgui.same_line()
                if imgui.button("Use##bio_cap_orphan_use_" .. p.id) then
                    state.capture_reselect_point(p.id)
                end
                imgui.same_line()
                if imgui.button("Delete##bio_cap_orphan_del_" .. p.id) then
                    state.capture_delete_point(p.id)
                end
            end
            imgui.tree_pop()
        end
    end

    -- == 2/3/4. Placement (create or edit - exactly one surface) ==
    imgui.separator()
    if editing_row then
        imgui.text_colored(string.format("Editing row: %s",
            (editing_row.description ~= "" and editing_row.description) or editing_row.enemy or editing_row.guid),
            0xFF66DDFF)
        pcall(state.capture_row_editor, editing_row)
    else
        imgui.text_colored("Creating new row", 0xFF66DDFF)
        pcall(state.capture_create_form)
    end

    -- == 5. Saved rows ==
    imgui.separator()
    imgui.text_colored("Written to reframework/data/enemySpawnSets.csv - edits and deletes below "
        .. "rewrite that file in place (a .bak copy is kept).", 0xFFAAAAAA)
    pcall(state.capture_rows_panel)

    -- == 6. Settings ==
    imgui.separator()
    if imgui.tree_node("Capture settings##bio_cap_settings") then
        pcall(state.dev_capture_settings)

        imgui.spacing()
        local armed = state.capture.wipe_armed_until
            and os.clock() < state.capture.wipe_armed_until
        if armed then
            imgui.text_colored("Click again to wipe EVERYTHING", 0xFF5555FF)
            imgui.same_line()
        end
        if imgui.button((armed and "!! Confirm wipe ALL##bio_cap_wipe" or "Wipe all placements##bio_cap_wipe")) then
            if armed then
                state.capture.wipe_armed_until = nil
                state.capture_wipe_all()
            else
                state.capture.wipe_armed_until = os.clock() + 3.0
                show_status_message("Wipe armed: click Confirm within 3s")
            end
        elseif not armed and state.capture.wipe_armed_until and os.clock() >= state.capture.wipe_armed_until then
            state.capture.wipe_armed_until = nil
        end
        imgui.text_colored("One-click cleanup for testers - deletes every captured point and saved row, "
            .. "on disk too. No undo.", 0xFFAAAAAA)

        imgui.tree_pop()
    end
end

state.capture_draw_markers = function()
    if not IS_RE8 or not cfg.show_spawn_capture_overlay or not d2d then
        return
    end

    if not state.capture.markers_loaded then
        state.capture.markers_loaded = true
        pcall(state.capture_store_load)
        pcall(state.capture_rows_reload)
    end

    local points = {}
    for _, p in ipairs(state.capture.points or {}) do
        if not p.saved then
            points[#points + 1] = p
        end
    end
    for _, row in ipairs(state.capture.rows or {}) do
        local selected = (row.guid == state.capture.selected_guid)
        local label = (row.description ~= "" and row.description) or row.enemy or "row"
        points[#points + 1] = {
            id = row.guid .. "#spawn", kind = "spawn",
            x = row.x, y = row.y, z = row.z, yaw = row.yaw,
            description = label, saved = true, selected = selected,
            pair = row.zone and (row.guid .. "#zone") or nil,
        }
        if row.zone then
            points[#points + 1] = {
                id = row.guid .. "#zone", kind = "trigger",
                x = row.zone.x, y = row.zone.y, z = row.zone.z, yaw = 0,
                zone_size = row.zone_size, description = label,
                saved = true, selected = selected,
            }
        end
    end
    if #points == 0 then
        return
    end

    local cam_pos, cam_fwd = get_camera_position_and_forward()
    if not cam_pos or not cam_fwd then
        return
    end

    local range = cfg.spawn_capture_range or 60.0
    local font = get_esp_font_sm()
    local screen_by_id = {}
    local drawn = 0

    for index, p in ipairs(points) do
        if drawn >= 40 then
            break
        end

        local dx, dy, dz = p.x - cam_pos.x, p.y - cam_pos.y, p.z - cam_pos.z
        local dist = math.sqrt(dx * dx + dy * dy + dz * dz)
        if dist <= range then
            local base = Vector3f.new(p.x, p.y, p.z)
            local top = Vector3f.new(p.x, p.y + 1.8, p.z)
            if is_in_front_of_camera(base, cam_pos, cam_fwd)
                or is_in_front_of_camera(top, cam_pos, cam_fwd) then
                local sb = world_to_screen(base)
                local st = world_to_screen(top)
                if sb and st then
                    local pending = (p.id == state.capture.pending_spawn)
                        or (p.id == state.capture.pending_trigger)
                    local alpha = (pending or p.selected) and 1.0 or 0.55
                    local label = p.description ~= "" and p.description or string.format("#%d", index)

                    if p.kind == "spawn" then
                        local col = set_alpha(0xFFFFAA22, alpha)
                        local col_fill = set_alpha(0x88FFAA22, alpha)
                        local size = math.max(5, math.min(22, 130 / (dist + 3)))
                        pcall(d2d.line, sb.x, sb.y, st.x, st.y, 2.0, col)
                        pcall(d2d.fill_quad,
                            st.x, st.y - size,
                            st.x + size, st.y,
                            st.x, st.y + size,
                            st.x - size, st.y,
                            col_fill)
                        pcall(d2d.quad,
                            st.x, st.y - size,
                            st.x + size, st.y,
                            st.x, st.y + size,
                            st.x - size, st.y,
                            2.0, col)
                        pcall(d2d.fill_rect, sb.x - 3, sb.y - 3, 6, 6, col)
                        local yaw_rad = math.rad(p.yaw or 0)
                        local facing = world_to_screen(Vector3f.new(
                            p.x + math.sin(yaw_rad) * 1.0, p.y, p.z + math.cos(yaw_rad) * 1.0))
                        if facing then
                            pcall(d2d.line, sb.x, sb.y, facing.x, facing.y, 2.0, col)
                        end
                        screen_by_id[p.id] = { x = st.x, y = st.y }
                        local text = string.format("SPAWN %s  %.0fm%s", label, dist, p.saved and "  [saved]" or "")
                        draw_text_pill(font, text, st.x - est_text_w_sm(text, 14) / 2, st.y - size - 20,
                            set_alpha(0xFFFFDD88, alpha), 14, 0x99111118)
                    else
                        local col = set_alpha(0xFFFF55FF, alpha)
                        local half = math.max(0.05, p.zone_size or 2.0)
                        pcall(d2d.fill_rect, sb.x - 8, sb.y - 2, 16, 4, col)
                        pcall(d2d.fill_rect, sb.x - 2, sb.y - 8, 4, 16, col)
                        screen_by_id[p.id] = { x = sb.x, y = sb.y }
                        local text = string.format("TRIGGER %s  %.1fm box  %.0fm%s",
                            label, half, dist, p.saved and "  [saved]" or "")
                        draw_text_pill(font, text, sb.x - est_text_w_sm(text, 14) / 2, sb.y - 34,
                            set_alpha(0xFFFFAAFF, alpha), 14, 0x99111118)
                    end
                    drawn = drawn + 1
                end
            end
        end
    end

    local function link(spawn_id, trigger_id)
        local a = spawn_id and screen_by_id[spawn_id]
        local b = trigger_id and screen_by_id[trigger_id]
        if a and b then
            pcall(d2d.line, a.x, a.y, b.x, b.y, 1.5, 0x66FFFFFF)
        end
    end
    link(state.capture.pending_spawn, state.capture.pending_trigger)
    for _, p in ipairs(points) do
        if p.kind == "spawn" and p.pair then
            link(p.id, p.pair)
        end
    end
end

local function should_show_levelflow_item(item)
    if not item then
        return false
    end

    local state_text = tostring(item.state_text or "-")
    return state_text ~= "-" and state_text ~= "0"
end

local function build_levelflow_overlay_layout()
    if not cfg.show_levelflow_overlay then
        return nil
    end
    if IS_ONIMUSHA then
        return nil
    end

    local items = state.levelflows
    if not items or #items == 0 then
        return nil
    end

    local visible_items = {}
    local name_width = 4
    for _, item in ipairs(items) do
        if should_show_levelflow_item(item) then
            visible_items[#visible_items + 1] = item

            local display_name = clamp_overlay_name(item.name)
            if #display_name > name_width then
                name_width = #display_name
            end
        end
    end

    if #visible_items == 0 then
        return nil
    end

    local row_height = 22
    local width = math.max(380, 52 + ((name_width + 7) * 10))
    local height = 40 + (#visible_items * row_height)
    local x = 30
    local y = 80

    if IS_RE7 then
        x, y = state.re7_stack_take(height)
        width = state.re7_stack.w
    else
        if cfg.show_enemy_spawn_overlay and state.enemy_spawn_metrics then
            local visible_count = math.min(#(state.enemy_spawn_entries or {}), ENEMY_SPAWN_OVERLAY_LIMIT)
            local enemy_overlay_height = 22 + (5 * 22) + (visible_count * 22) + 18
            y = y + enemy_overlay_height + 16
        end
        if cfg.show_enemy_spawn_zone_overlay and state.enemy_spawn_zones and #state.enemy_spawn_zones > 0 then
            local zone_height = 40 + (#state.enemy_spawn_zones * 22)
            y = y + zone_height + 16
        end

        local size = get_window_size()
        if size and size.w and size.w > (width + 60) then
            x = math.max(30, size.w - width - 30)
        end
    end

    local rows = {}
    for _, item in ipairs(visible_items) do
        local changed_recently = item.changed_at > 0 and
            ((os.clock() - item.changed_at) < LEVELFLOW_HIGHLIGHT_WINDOW)
        rows[#rows + 1] = {
            color = changed_recently and 0xFF00FF00 or 0xFFFFFFFF,
            line = string.format(
                "%-" .. name_width .. "s %5s",
                clamp_overlay_name(item.name),
                tostring(item.state_text or "-")),
        }
    end

    if IS_RE7 then
        state.re7_stack_fit_rows("Active LevelFlows", rows)
    end

    return {
        x = x,
        y = y,
        width = width,
        height = height,
        row_height = row_height,
        rows = rows,
    }
end

local function render_levelflow_overlay(layout, fill_rect, draw_header, draw_rows)
    local bg = 0xCC000000
    local lime = 0xFF00FF00

    fill_rect(layout.x, layout.y, layout.width, layout.height, bg)
    fill_rect(layout.x, layout.y, 4, layout.height, lime)
    draw_header(layout, lime)

    for index, row in ipairs(layout.rows) do
        draw_rows(layout, index, row)
    end
end

local function draw_levelflow_overlay()
    local layout = build_levelflow_overlay_layout()
    if not layout then
        return
    end
    local header_font = get_overlay_font(18, true)
    local value_font = get_overlay_font(18, false)
    local title = IS_RE8 and "Flow State" or "Active LevelFlows"

    if d2d and header_font and value_font then
        pcall(render_levelflow_overlay, layout, d2d.fill_rect,
            function(current_layout, header_color)
                d2d.text(header_font, title, current_layout.x + 14, current_layout.y + 10, header_color)
            end,
            function(current_layout, index, row)
                local row_y = current_layout.y + 14 + (index * current_layout.row_height)
                d2d.text(value_font, row.line, current_layout.x + 14, row_y, row.color or 0xFFFFFFFF)
            end)
        return
    end

    if draw then
        pcall(render_levelflow_overlay, layout, draw.filled_rect,
            function(current_layout, header_color)
                draw.text(title, current_layout.x + 14, current_layout.y + 10, header_color)
            end,
            function(current_layout, index, row)
                local row_y = current_layout.y + 14 + (index * current_layout.row_height)
                draw.text(row.line, current_layout.x + 14, row_y, row.color or 0xFFFFFFFF)
            end)
    end
end

local draw_enemy_spawn_zone_overlay
do
local function build_enemy_spawn_zone_overlay_layout()
    if not cfg.show_enemy_spawn_zone_overlay then
        return nil
    end

    local items = {}
    for _, item in ipairs(state.enemy_spawn_zones or {}) do
        items[#items + 1] = item
    end
    for _, item in ipairs(state.enemy_spawn_standalone or {}) do
        items[#items + 1] = item
    end
    if #items == 0 then
        return nil
    end

    local name_width = 4
    for _, item in ipairs(items) do
        local display_name = clamp_overlay_name(item.name)
        if #display_name > name_width then
            name_width = #display_name
        end
    end

    local row_height = 22
    local width = math.max(380, 52 + ((name_width + 7) * 10))
    local height = 40 + (#items * row_height)
    local x = 30
    local y = 80

    if IS_RE7 then
        x, y = state.re7_stack_take(height)
        width = state.re7_stack.w
    else
        if cfg.show_enemy_spawn_overlay and state.enemy_spawn_metrics then
            local visible_count = math.min(#(state.enemy_spawn_entries or {}), ENEMY_SPAWN_OVERLAY_LIMIT)
            local enemy_overlay_height = 22 + (5 * 22) + (visible_count * 22) + 18
            y = y + enemy_overlay_height + 16
        end

        local size = get_window_size()
        if size and size.w and size.w > (width + 60) then
            x = math.max(30, size.w - width - 30)
        end
    end

    local rows = {}
    for _, item in ipairs(items) do
        local changed_recently = item.changed_at > 0 and
            ((os.clock() - item.changed_at) < LEVELFLOW_HIGHLIGHT_WINDOW)
        rows[#rows + 1] = {
            color = changed_recently and 0xFF00FF00 or 0xFFFFFFFF,
            line = string.format(
                "%-" .. name_width .. "s %5s",
                clamp_overlay_name(item.name),
                tostring(item.state_text or "-")),
        }
    end

    if IS_RE7 then
        state.re7_stack_fit_rows("Enemy Spawn Set", rows)
    end

    return {
        x = x,
        y = y,
        width = width,
        height = height,
        row_height = row_height,
        rows = rows,
    }
end

draw_enemy_spawn_zone_overlay = function()
    local layout = build_enemy_spawn_zone_overlay_layout()
    if not layout then
        return
    end
    local header_font = get_overlay_font(18, true)
    local value_font = get_overlay_font(18, false)

    if d2d and header_font and value_font then
        pcall(render_levelflow_overlay, layout, d2d.fill_rect,
            function(current_layout, header_color)
                d2d.text(header_font, "Enemy Spawn Set", current_layout.x + 14, current_layout.y + 10, header_color)
            end,
            function(current_layout, index, row)
                local row_y = current_layout.y + 14 + (index * current_layout.row_height)
                d2d.text(value_font, row.line, current_layout.x + 14, row_y, row.color or 0xFFFFFFFF)
            end)
        return
    end

    if draw then
        pcall(render_levelflow_overlay, layout, draw.filled_rect,
            function(current_layout, header_color)
                draw.text("Enemy Spawn Set", current_layout.x + 14, current_layout.y + 10, header_color)
            end,
            function(current_layout, index, row)
                local row_y = current_layout.y + 14 + (index * current_layout.row_height)
                draw.text(row.line, current_layout.x + 14, row_y, row.color or 0xFFFFFFFF)
            end)
    end
end
end

state.refresh_player_status = function()
    if IS_ONIMUSHA then
        if not cfg.show_player_status_overlay then
            return
        end
        if not state.player_status_force_refresh
            and (os.clock() - state.player_status_last_scan) < LEVELFLOW_SCAN_INTERVAL then
            return
        end
        state.player_status_force_refresh = false
        state.player_status_last_scan = os.clock()
        om_refresh_player_status_fn()
        return
    end
    if IS_RE3 then
        if not cfg.show_player_status_overlay then
            return
        end
        if not state.player_status_force_refresh
            and (os.clock() - state.player_status_last_scan) < LEVELFLOW_SCAN_INTERVAL then
            return
        end
        state.player_status_force_refresh = false
        state.player_status_last_scan = os.clock()
        r3_refresh_player_status_fn()
        return
    end
    local overlay_on = cfg.show_player_status_overlay
    local evlog_wants_status = cfg.evlog_enabled and (cfg.evlog_area_zones or cfg.evlog_combat)
    if not IS_RE8 or not (overlay_on or evlog_wants_status) then
        return
    end
    local interval = overlay_on and LEVELFLOW_SCAN_INTERVAL or 1.0
    if not state.player_status_force_refresh
        and (os.clock() - state.player_status_last_scan) < interval then
        return
    end
    state.player_status_force_refresh = false
    state.player_status_last_scan = os.clock()

    local go, xf = get_re8_player()
    if not go or not xf then
        return
    end

    local player_name = "?"
    pcall(function()
        player_name = tostring(go:call("get_Name") or "?")
    end)

    local position = get_transform_position(xf)

    local hp, max_hp = nil, nil
    pcall(function()
        local configure = go:call("getComponent(System.Type)", sdk.typeof("app.PlayerConfigure"))
        if not configure then
            return
        end
        local status = configure:call("get_status")
        if not status then
            return
        end
        local damage_controller = status:call("get_damageController")
        if not damage_controller then
            return
        end
        hp = damage_controller:call("get_health")
        max_hp = damage_controller:call("get_maxHealth")
    end)

    local chapter_name = nil
    for _, item in ipairs(state.levelflows or {}) do
        if item.name and tostring(item.name):match("^Chapter%d") then
            chapter_name = item.name
            break
        end
    end

    local layer_parts = nil
    if overlay_on then
        layer_parts = {}
        for _, item in ipairs(state.levelflows or {}) do
            if item.name ~= chapter_name and should_show_levelflow_item(item) then
                layer_parts[#layer_parts + 1] = string.format(
                    "%s:%s", clamp_overlay_name(item.name), tostring(item.state_text or "-"))
            end
        end
    end

    local area_text = state.player_status_area_text
    pcall(function()
        local map_manager = sdk.get_managed_singleton("app.MapManager")
        if not map_manager then
            return
        end
        local hash = map_manager:call("get_currentAreaNameHash")
        if not hash or hash == 0 then
            return
        end
        local data = map_manager:call("findAreaNameData", hash)
        if not data then
            area_text = string.format("Area #%s", tostring(hash))
        else
            local ok_id, id = pcall(function() return data:call("get_areaNameID") end)
            area_text = (ok_id and id ~= nil) and tostring(id) or string.format("Area #%s", tostring(hash))
        end
        state.player_status_area_text = area_text
    end)

    local mesh_count = nil
    local mesh_limit = nil
    if json and json.load_file then
        local ok, data = pcall(json.load_file, "biorand_mesh_limit.json")
        if ok and type(data) == "table" and type(data.capacity) == "number" and data.capacity >= 8192
                and (type(data.written_unix) ~= "number" or math.abs(os.time() - data.written_unix) <= 15) then
            mesh_limit = math.floor(data.capacity)
            state._mesh_limit = mesh_limit
            state._mesh_limit_checked_at = os.time()
            if type(data.used) == "number" then
                mesh_count = math.floor(data.used)
            end
        end
    end
    if mesh_count == nil then
        pcall(function()
            local scene = get_scene()
            local meshes = scene and scene:call("findComponents(System.Type)", sdk.typeof("via.render.Mesh"))
            mesh_count = meshes and meshes:call("get_Count")
        end)
    end

    state.player_status = {
        mesh_count = mesh_count,
        player_name = player_name,
        hp = hp,
        max_hp = max_hp,
        position = position,
        chapter_name = chapter_name or "-",
        layer_text = (layer_parts and #layer_parts > 0) and table.concat(layer_parts, ", ") or "-",
        area_text = area_text or "-",
    }

    if cfg.evlog_enabled then
        pcall(state.evlog.note_player_status, hp, max_hp, chapter_name, area_text)
    end
end

state.draw_player_status_overlay = function()
    if (not IS_RE8 and not IS_ONIMUSHA and not IS_RE3) or not cfg.show_player_status_overlay then
        return
    end

    local status = state.player_status
    if not status then
        return
    end

    local x = 30
    local y = 30
    local width = 600
    local height = 172
    local bg = 0xCC000000
    local lime = 0xFF00FF00
    local white = 0xFFFFFFFF
    local header_font = get_overlay_font(18, true)
    local value_font = get_overlay_font(18, false)

    local pos_text = status.position
        and format_triplet(status.position.x, status.position.y, status.position.z)
        or "-"
    local hp_text = (status.hp and status.max_hp) and string.format("%.0f / %.0f", status.hp, status.max_hp) or "-"
    local hp_ratio = (status.hp and status.max_hp and status.max_hp > 0)
        and math.max(0, math.min(1, status.hp / status.max_hp))
        or nil
    local hp_color = hp_ratio and hp_gradient_color(hp_ratio) or white

    local rows = {
        { label = "Player", value = status.player_name or "-", color = white },
        { label = "HP", value = hp_text, color = hp_color },
        { label = "Area", value = status.area_text or "-", color = white },
        { label = IS_ONIMUSHA and "Stage" or "Chapter", value = status.chapter_name or "-", color = white },
        { label = "Pos", value = pos_text, color = white },
    }

    if status.mesh_count then
        local now_sec = os.time()
        if not state._mesh_limit_checked_at or (now_sec - state._mesh_limit_checked_at) >= 10 then
            state._mesh_limit_checked_at = now_sec
            local detected = 8192
            if json and json.load_file then
                local ok, data = pcall(json.load_file, "biorand_mesh_limit.json")
                if ok and type(data) == "table" and type(data.capacity) == "number" and data.capacity >= 8192
                        and (type(data.written_unix) ~= "number" or math.abs(now_sec - data.written_unix) <= 15) then
                    detected = math.floor(data.capacity)
                end
            end
            state._mesh_limit = detected
        end
        local mesh_limit = state._mesh_limit or 8192
        local mesh_free = mesh_limit - status.mesh_count
        rows[#rows + 1] = {
            label = "Meshes",
            value = string.format("%d / %d  (%d free)", status.mesh_count, mesh_limit, mesh_free),
            color = hp_gradient_color(math.max(0, math.min(1, mesh_free / 2048))),
        }
        height = height + 26
    end

    if d2d and header_font and value_font then
        pcall(d2d.fill_rect, x, y, width, height, bg)
        pcall(d2d.fill_rect, x, y, 4, height, lime)
        pcall(d2d.text, header_font, "DEV", x + 14, y + 10, lime)
        for index, row in ipairs(rows) do
            local row_y = y + 10 + (index * 26)
            pcall(d2d.text, header_font, row.label, x + 14, row_y, lime)
            pcall(d2d.text, value_font, row.value, x + 150, row_y, row.color)
        end
        return
    end

    if draw then
        pcall(draw.filled_rect, x, y, width, height, bg)
        pcall(draw.filled_rect, x, y, 4, height, lime)
        pcall(draw.text, "DEV", x + 14, y + 10, lime)
        for index, row in ipairs(rows) do
            local row_y = y + 10 + (index * 26)
            pcall(draw.text, row.label, x + 14, row_y, lime)
            pcall(draw.text, row.value, x + 150, row_y, row.color)
        end
    end
end

local function build_enemy_spawn_overlay_rows()
    if not cfg.show_enemy_spawn_overlay then
        return nil
    end

    local metrics = state.enemy_spawn_metrics
    if not metrics then
        return nil
    end

    local items = state.enemy_spawn_entries or {}
    local visible_count = math.min(#items, ENEMY_SPAWN_OVERLAY_LIMIT)
    local lines = {
        "Enemy Spawns",
        string.format(
            "Spawns %d total | %d active | %d inactive | %d recent despawns",
            metrics.total_spawns or 0,
            metrics.active_spawns or 0,
            metrics.inactive_spawns or 0,
            metrics.recent_despawns or 0),
    }
    if IS_RE9 then
        lines[#lines + 1] = string.format(
            "Pools %d total | %d spare | %d used | %d reserved | %d orphaned",
            metrics.pool and metrics.pool.total or 0,
            metrics.pool and metrics.pool.spare or 0,
            metrics.pool and metrics.pool.used or 0,
            metrics.pool and metrics.pool.reserved or 0,
            metrics.pool and metrics.pool.orphaned or 0)
        lines[#lines + 1] = string.format(
            "Flags permitted %d | requested %d | completed %d | rejected resume %d | cutscene %d",
            metrics.permitted or 0,
            metrics.requested or 0,
            metrics.completed or 0,
            metrics.rejected_resume or 0,
            metrics.waiting_cutscene or 0)
    elseif IS_RE7 then
        lines[#lines + 1] = string.format(
            "Spawn points %d loaded  (bucket 5, em#### GameObjects)",
            metrics.spawn_points or 0)
        local d = state.re7_espawn_dbg
        if d then
            lines[#lines + 1] = string.format(
                "scan: %d buckets | %d GOs | %d w/EAC | %d em-name | %d added | skip: %d origin, %d nopos%s",
                d.buckets or 0, d.gos or 0, d.eac or 0, d.emname or 0, d.added or 0,
                d.origin_skip or 0, d.nopos or 0, d.err and (" | ERR " .. tostring(d.err)) or "")
        else
            lines[#lines + 1] = "scan: (RE7 refresh has not run yet)"
        end
    end
    lines[#lines + 1] = string.format(
            "%4s %-22s %-11s %-36s %-24s %-20s %s",
            "Dist",
            "Enemy",
            "HP",
            "GUID",
            "Pool",
            "Pos",
            "State")
    local row_data = {}
    local max_line_length = 0

    for _, line in ipairs(lines) do
        if #line > max_line_length then
            max_line_length = #line
        end
    end

    for index = 1, visible_count do
        local item = items[index]
        local param_guid = item.spawn_param_guid
        if not param_guid or param_guid == "" then
            param_guid = "-"
        end
        local row_line = string.format(
            "%3dm %-22s %-11s %-36s %-24s %-20s %s",
            math.floor((item.distance or 0) + 0.5),
            clamp_text(item.enemy_label, ENEMY_LABEL_MAX_CHARS),
            format_spawn_hp(item),
            tostring(param_guid),
            clamp_text(item.pool_name or "-", ENEMY_POOL_NAME_MAX_CHARS),
            format_spawn_position(item.position or item.spawn_position),
            build_spawn_state_summary(item))

        if #row_line > max_line_length then
            max_line_length = #row_line
        end

        row_data[#row_data + 1] = {
            color = item.active and 0xFF44FF88 or (item.recently_despawned and 0xFF6666FF or 0xFFFFFFFF),
            line = row_line,
        }
    end

    local width = math.max(760, 42 + (max_line_length * 9))
    local line_height = 22
    local height = 22 + (#lines * line_height) + (#row_data * line_height) + 18
    local x = 30
    local y = 80
    local size = get_window_size()
    if size and size.w then
        width = math.min(width, math.max(420, size.w - 60))
        x = math.max(30, size.w - width - 30)
        if size.h and (y + height + 30) > size.h then
            y = math.max(30, size.h - height - 30)
        end
    end

    return {
        lines = lines,
        row_data = row_data,
        items = items,
        visible_count = visible_count,
        x = x,
        y = y,
        width = width,
        height = height,
        line_height = line_height,
    }
end

state.draw_enemy_spawn_table_body = function(layout)
    if not layout then
        if not cfg.show_enemy_spawn_overlay then
            imgui.text_colored("The enemy spawn overlay is turned off.", 0xFF55AAFF)
            if imgui.button("Turn it on##bio_enable_enemy_overlay") then
                cfg.show_enemy_spawn_overlay = true
                state.enemy_spawn_force_refresh = true
                cfg_save()
            end
        else
            imgui.text_colored("No active enemies in range right now.", 0xFFAAAAAA)
        end
        return
    end

    do
        imgui.text_colored(layout.lines[1], 0xFF44FF88)
        for line_index = 2, (#layout.lines - 1) do
            imgui.text(layout.lines[line_index])
        end
        imgui.separator()
        if imgui.begin_table("biorand_enemy_spawn_table", 7, 0, Vector2f.new(0, 0), 0) then
            imgui.table_setup_column("Dist", 16, 56, 0)
            imgui.table_setup_column("Enemy", 16, 160, 0)
            imgui.table_setup_column("HP", 16, 92, 0)
            imgui.table_setup_column("GUID", 16, 330, 0)
            imgui.table_setup_column("Pool", 16, 160, 0)
            imgui.table_setup_column("Pos", 16, 170, 0)
            imgui.table_setup_column("State", 0, 1, 0)
            imgui.table_headers_row()

            for index = 1, layout.visible_count do
                local item = layout.items[index]
                local row_color = item.active and 0xFF44FF88 or (item.recently_despawned and 0xFF6666FF or 0xFFFFFFFF)
                imgui.table_next_row()

                imgui.table_next_column()
                imgui.text_colored(string.format("%dm", math.floor((item.distance or 0) + 0.5)), row_color)

                imgui.table_next_column()
                imgui.text_colored(clamp_text(item.enemy_label, ENEMY_LABEL_MAX_CHARS), row_color)

                imgui.table_next_column()
                imgui.text_colored(format_spawn_hp(item), row_color)

                imgui.table_next_column()
                local display_guid = item.spawn_param_guid
                if not display_guid or display_guid == "" then
                    display_guid = "-"
                end
                if display_guid ~= "-" then
                    if imgui.button(display_guid .. "##copy_guid_" .. index) then
                        imgui.set_clipboard(display_guid)
                        show_status_message("Copied GUID to clipboard!")
                    end
                else
                    imgui.text_colored("-", row_color)
                end

                imgui.table_next_column()
                imgui.text_colored(clamp_text(item.pool_name or "-", ENEMY_POOL_NAME_MAX_CHARS), row_color)

                imgui.table_next_column()
                imgui.text_colored(format_spawn_position(item.position or item.spawn_position), row_color)

                imgui.table_next_column()
                imgui.text_colored(build_spawn_state_summary(item), row_color)
            end

            imgui.end_table()
        end
    end
end

state.draw_enemy_spawn_overlay_window = function()
    if IS_RE7 and not state.re7_in_play() then return end
    local layout = build_enemy_spawn_overlay_rows()
    if not layout then
        return
    end

    pcall(function()
        imgui.set_next_window_pos(Vector2f.new(layout.x, layout.y), 1)
    end)
    pcall(function()
        imgui.set_next_window_size(Vector2f.new(layout.width, layout.height), 1)
    end)

    if imgui.begin_window("BioRand Enemy Spawns###biorand_enemy_spawns", true, 0) then
        state.draw_enemy_spawn_table_body(layout)
        imgui.end_window()
    end
end

state.re7_in_play = function()
    local go = state.get_re7_player()
    return go ~= nil
end

state.re7_stack_reset = function()
    local x, y, w = 30, 60, 460
    local fitted = state.re7_stack and state.re7_stack.fit or 0
    if fitted > 0 then w = fitted end
    local size = get_window_size()
    if size and size.w then x = math.max(30, size.w - w - 30) end
    state.re7_stack = { x = x, y = y, w = w, fit = 0 }
end

state.re7_stack_fit = function(lines)
    local s = state.re7_stack
    if not s then return end
    local font = get_overlay_font(18, true)
    for _, line in ipairs(lines) do
        local text = (line:gsub("%s+$", ""))
        local measured = nil
        if font then
            local ok, tw = pcall(font.measure, font, text)
            if ok and type(tw) == "number" and tw > 0 then measured = tw end
        end
        s.fit = math.max(s.fit or 0, math.ceil(measured or (#text * 10)) + 28)
    end
end

state.re7_stack_fit_rows = function(title, rows)
    local lines = { title }
    for _, row in ipairs(rows) do lines[#lines + 1] = row.line end
    state.re7_stack_fit(lines)
end

state.re7_stack_take = function(height)
    local s = state.re7_stack
    if not s then s = { x = 30, y = 90, w = 460, fit = 0 }; state.re7_stack = s end
    local x, y = s.x, s.y
    s.y = y + (height or 0) + 14
    return x, y
end

state.dev_tab_enemies = function()
    local layout = build_enemy_spawn_overlay_rows()
    state.draw_enemy_spawn_table_body(layout)
end

local function process_spawn_input()
    if key_just_pressed("copy_player_pos_l", 0x4C) then
        copy_player_transform()
    end

    if key_just_pressed("set_spawn_template", 0x6A) then
        set_spawn_template_from_selected()
    end
    if key_just_pressed("spawn_add", 0x6B) then
        log_info("Spawn hotkey pressed: Numpad +")
        spawn_placeable_object()
    end
    if key_just_pressed("toggle_precise_mode", 0x6F) then
        toggle_precise_mode()
    end
    if any_key_just_pressed("move_selected_to_front", { 0x6E, 0x2E }) then
        move_selected_to_placement_point()
    end
    local capture_tab_active = IS_RE8 and cfg.dev_active_tab == "capture"

    if key_just_pressed("cycle_selected_prev", 0xBC) then
        if capture_tab_active then
            state.capture_cycle_selected(-1)
        else
            cycle_selected_entry(-1)
            if (os.clock() - state.last_scan) >= 2.0 then
                refresh_objects()
            end
        end
    end
    if key_just_pressed("cycle_selected_next", 0xBE) then
        if capture_tab_active then
            state.capture_cycle_selected(1)
        else
            cycle_selected_entry(1)
            if (os.clock() - state.last_scan) >= 2.0 then
                refresh_objects()
            end
        end
    end
    if key_just_pressed("copy_selected_csv", 0x0D) then
        if capture_tab_active then
            state.capture_warp_to_selected()
        elseif state.selected then
            copy_selected_transform(state.selected)
        else
            log_warn("Copy ignored: no selected object")
        end
    end
    if key_just_pressed("delete_selected", 0x6D) then
        destroy_selected_object()
    end
    if key_just_pressed("unselect_selected", 0xBF) then
        select_entry(nil)
    end

    local right, _, forward = get_camera_basis()
    right = vec_normalize_flat(right, Vector3f.new(1, 0, 0))
    forward = vec_normalize_flat(forward, Vector3f.new(0, 0, 1))

    local step = cfg.precise_mode and 0.01 or 0.05
    local rotation_step = cfg.precise_mode and 1.0 or 22.5

    local capture_row = nil
    if IS_RE8 and state.capture_selected_row then
        capture_row = state.capture_selected_row()
    end
    if capture_row then
        local moves = {
            { "cap_nudge_left",   0x64, -right.x * step,    0,     -right.z * step,   0 },
            { "cap_nudge_up",     0x68, forward.x * step,   0,     forward.z * step,  0 },
            { "cap_nudge_right",  0x66, right.x * step,     0,     right.z * step,    0 },
            { "cap_nudge_down",   0x62, -forward.x * step,  0,     -forward.z * step, 0 },
            { "cap_nudge_y_down", 0x61, 0,                  -step, 0,                 0 },
            { "cap_nudge_y_up",   0x63, 0,                  step,  0,                 0 },
            { "cap_rotate_left",  0x67, 0,                  0,     0,                 -rotation_step },
            { "cap_rotate_right", 0x69, 0,                  0,     0,                 rotation_step },
        }
        for _, move in ipairs(moves) do
            if key_just_pressed(move[1], move[2]) then
                state.capture_nudge_selected(move[3], move[4], move[5], move[6])
            end
        end
        return
    end

    if state.selected then
        if key_just_pressed("nudge_left", 0x64) then
            defer(function()
                nudge_selected_object(-right.x * step, 0, -right.z * step)
            end)
        end
        if key_just_pressed("nudge_up", 0x68) then
            defer(function()
                nudge_selected_object(forward.x * step, 0, forward.z * step)
            end)
        end
        if key_just_pressed("nudge_right", 0x66) then
            defer(function()
                nudge_selected_object(right.x * step, 0, right.z * step)
            end)
        end
        if key_just_pressed("nudge_down", 0x62) then
            defer(function()
                nudge_selected_object(-forward.x * step, 0, -forward.z * step)
            end)
        end
        if key_just_pressed("nudge_y_down", 0x61) then
            defer(function()
                nudge_selected_object(0, -step, 0)
            end)
        end
        if key_just_pressed("nudge_y_up", 0x63) then
            defer(function()
                nudge_selected_object(0, step, 0)
            end)
        end
        if key_just_pressed("rotate_left", 0x67) then
            defer(function()
                rotate_selected_yaw(-rotation_step)
            end)
        end
        if key_just_pressed("rotate_right", 0x69) then
            defer(function()
                rotate_selected_yaw(rotation_step)
            end)
        end
    end
end

state.dev_tab_objects = function()
    if not cfg.show_objects then
        imgui.text_colored("Object scanning is off, so this catalog is not being updated.", 0xFF55AAFF)
        if imgui.button("Enable object scanning##bio_enable_objects") then
            cfg.show_objects = true
            state.force_refresh = true
            cfg_save()
        end
        return
    end

    do
        local changed = false

        local auto_changed, auto_value = imgui.checkbox("Auto refresh", cfg.auto_refresh)
        if auto_changed then
            cfg.auto_refresh = auto_value
            changed = true
        end

        local rec_changed, rec_value = imgui.checkbox("Recursive", cfg.recursive)
        if rec_changed then
            cfg.recursive = rec_value
            changed = true
        end

        local show_all_changed, show_all_value = imgui.checkbox("Show all objects (ignore type filter)",
            cfg.show_all_objects)
        if show_all_changed then
            cfg.show_all_objects = show_all_value
            changed = true
        end
        if cfg.show_all_objects then
            imgui.text_colored(
                "Every named GameObject the walk finds, not just Items/Doors/Interactables/Meshes.",
                0xFFAAAAAA)
            local hide_static_changed, hide_static_value = imgui.checkbox("Hide static clutter##bio_hide_static",
                cfg.hide_static_objects)
            if hide_static_changed then
                cfg.hide_static_objects = hide_static_value
                changed = true
            end
        end

        local filter_changed, filter_value = imgui.input_text("Filter##bio_filter", cfg.filter, 256)
        if filter_changed then
            cfg.filter = filter_value
            changed = true
        end

        local component_changed, component_value = imgui.input_text("Required Component##bio_component",
            cfg.required_component, 256)
        if component_changed then
            cfg.required_component = component_value
            changed = true
        end
        if IS_RE8 then
            imgui.text_colored("Filter examples: app.ItemGetConfigure, app.InteractDoor, via.render.Mesh", 0xFFAAAAAA)
        else
            imgui.text_colored("Filter examples: app.ItemCore, app.GimmickCore, via.render.Mesh", 0xFFAAAAAA)
        end

        local distance_changed, distance_value = imgui.drag_float("Max Dist##bio_dist", cfg.max_distance, 1.0, 0.0,
            5000.0, "%.1f")
        if distance_changed then
            cfg.max_distance = math.max(0.0, distance_value)
            changed = true
        end
        imgui.same_line()
        imgui.text("(0 = all)")

        local results_changed, results_value = imgui.drag_int("Max Results##bio_results", cfg.max_results, 1, 10, 2000)
        if results_changed then
            cfg.max_results = math.max(10, results_value)
            changed = true
        end
        imgui.same_line()
        if imgui.button("Show All##bio_show_all") then
            cfg.max_distance = 0.0
            cfg.max_results = 2000
            cfg.show_all_objects = true
            changed = true
        end

        local interval_changed, interval_value = imgui.drag_float("Scan Interval##bio_interval", cfg.scan_interval, 0.01,
            0.05, 10.0, "%.2f")
        if interval_changed then
            cfg.scan_interval = math.max(0.05, interval_value)
            changed = true
        end

        if changed then
            state.force_refresh = true
            cfg_save()
        end

        imgui.separator()
        local obj_overlay_changed, obj_overlay_value = imgui.checkbox("Show object world overlay", cfg.show_object_overlay)
        if obj_overlay_changed then
            cfg.show_object_overlay = obj_overlay_value
            state.force_refresh = true
            cfg_save()
        end
        if cfg.show_object_overlay then
            imgui.text_colored(
                "Draws a marker + label at every object currently in the catalog table below (respects the filters above). Use \"Show All\" to include everything.",
                0xFFAAAAAA)
            local obj_range_changed, obj_range_value = imgui.slider_float("Object Overlay Range##bio_obj_range",
                cfg.object_overlay_range, 5.0, 500.0, "%.1fm")
            if obj_range_changed then
                cfg.object_overlay_range = obj_range_value
                cfg_save()
            end
        end
        imgui.separator()

        if imgui.button("Remove all BioRand placed meshes##bio_remove_all") then
            destroy_all_biorand_objects()
        end

        draw_object_table()
        draw_selected_editor()
    end
end

-- == Event Logger ==
do
    state.evlog.fmt_hp = function(v)
        if v == nil then
            return "-"
        end
        local n = tonumber(v)
        if n == nil then
            return tostring(v)
        end
        if n == math.floor(n) then
            return string.format("%d", n)
        end
        return string.format("%.1f", n)
    end

    state.evlog.open_file = function()
        if state.evlog.file then
            return
        end
        if os.clock() < (state.evlog.write_retry_after or 0) then
            return
        end
        local f = nil
        local ok = pcall(function()
            local size = 0
            local probe = io.open(state.evlog.log_path, "rb")
            if probe then
                size = probe:seek("end") or 0
                pcall(probe.close, probe)
            end
            if size > (8 * 1024 * 1024) then
                local src = io.open(state.evlog.log_path, "rb")
                local dst = io.open("biorand_event_log.prev.log", "wb")
                if src and dst then
                    while true do
                        local chunk = src:read(65536)
                        if not chunk then
                            break
                        end
                        dst:write(chunk)
                    end
                end
                if src then
                    pcall(src.close, src)
                end
                if dst then
                    pcall(dst.flush, dst)
                    pcall(dst.close, dst)
                end
                f = io.open(state.evlog.log_path, "w")
            else
                f = io.open(state.evlog.log_path, "a")
            end
        end)
        if ok and f then
            state.evlog.file = f
            pcall(function()
                f:write("=== SESSION START " .. os.date("%Y-%m-%d %H:%M:%S")
                    .. " game=" .. tostring(GAME) .. " ===\n")
                f:flush()
            end)
        else
            state.evlog.write_retry_after = os.clock() + 5.0
        end
    end

    state.evlog.close_file = function()
        if state.evlog.file then
            pcall(function()
                state.evlog.file:close()
            end)
            state.evlog.file = nil
        end
    end

    state.evlog.append = function(line, cat)
        state.evlog.ring[#state.evlog.ring + 1] = { cat = cat, text = line }
        if #state.evlog.ring > state.evlog.max_ring then
            table.remove(state.evlog.ring, 1)
        end
        if not state.evlog.file then
            state.evlog.open_file()
        end
        if state.evlog.file then
            local ok = pcall(function()
                state.evlog.file:write(line, "\n")
                state.evlog.file:flush()
            end)
            if not ok then
                pcall(function()
                    if state.evlog.file then
                        state.evlog.file:close()
                    end
                end)
                state.evlog.file = nil
                state.evlog.write_retry_after = os.clock() + 5.0
            end
        end
    end

    state.evlog.context = function()
        local parts = {}
        local st = state.player_status
        local ch = st and st.chapter_name
        if not ch or ch == "-" then
            ch = nil
            for _, item in ipairs(state.levelflows or {}) do
                if item.name and tostring(item.name):match("^Chapter%d") then
                    ch = item.name
                    break
                end
            end
        end
        if ch then
            parts[#parts + 1] = "ch=" .. tostring(ch)
        end
        local area = st and st.area_text
        if area and area ~= "-" then
            parts[#parts + 1] = "area=" .. tostring(area)
        end
        if st and st.position then
            parts[#parts + 1] = "pos=" .. format_triplet(st.position.x, st.position.y, st.position.z)
        end
        if #parts == 0 then
            return "-"
        end
        return table.concat(parts, " ")
    end

    state.evlog.write = function(cat, event, kv)
        if not cfg.evlog_enabled then
            return
        end
        state.evlog.seq = state.evlog.seq + 1
        local now = os.clock()
        if not state.evlog.session_start then
            state.evlog.session_start = now
        end
        local line = string.format("[%s] [+%.2fs] [#%04d] [%s] [%s] %s",
            os.date("%Y-%m-%d %H:%M:%S"), now - state.evlog.session_start,
            state.evlog.seq, cat, state.evlog.context(), event)
        if kv and kv ~= "" then
            line = line .. " | " .. kv
        end
        state.evlog.append(line, cat)
    end

    state.evlog.touch_action = function(tag)
        local t = tostring(tag)
        local cat = t:match("^([a-z]+)") or t
        local allowed = cat == "pickup" or cat == "inv" or cat == "area"
            or cat == "kill" or cat == "flow" or cat == "save" or cat == "load" or cat == "jump"
        if not allowed then
            return
        end
        local list = state.evlog.recent_actions
        if not list then
            list = {}
            state.evlog.recent_actions = list
        end
        list[#list + 1] = { tag = t, time = os.clock() }
        if #list > 3 then
            table.remove(list, 1)
        end
    end

    state.evlog.recent = function()
        local list = state.evlog.recent_actions or {}
        local now = os.clock()
        local parts = {}
        for i = #list, 1, -1 do
            local e = list[i]
            local age = now - (e.time or now)
            if age <= 8.0 and #parts < 3 then
                table.insert(parts, 1, string.format("%s(%.1fs)", tostring(e.tag), age))
            end
        end
        if #parts > 0 then
            return "recent=" .. table.concat(parts, ",")
        end
        return nil
    end

    state.evlog.ensure_item_names = function()
        if state.evlog.item_names then
            return
        end
        local names = {}
        pcall(function()
            local td = sdk.find_type_definition("app.ItemID")
            if not td then
                return
            end
            local fields = td:get_fields()
            if not fields then
                return
            end
            for _, f in ipairs(fields) do
                if f:is_static() and f:get_type() == td then
                    local v = f:get_data(nil)
                    if v ~= nil then
                        names[tostring(v)] = f:get_name()
                    end
                end
            end
        end)
        state.evlog.item_names = names
    end

    state.evlog.item_name = function(key)
        if state.evlog.item_names and state.evlog.item_names[key] then
            return state.evlog.item_names[key]
        end
        return tostring(key)
    end

    state.evlog.note_scene = function(scene)
        local addr = 0
        pcall(function()
            addr = scene:get_address()
        end)
        if state.evlog.scene_addr == addr then
            return
        end
        if state.evlog.scene_addr ~= nil and cfg.evlog_flow then
            state.evlog.write("SCENE", "scene_changed",
                "addr=0x" .. string.format("%X", addr or 0))
        end
        state.evlog.scene_addr = addr
        state.evlog.flow_baselined = false
        state.evlog.zone_baseline = nil
        state.evlog.rebaseline_inventory = true
        state.evlog.inventory_baselined = false
        state.evlog.enemy_map = {}
    end

    -- == Same filter as the Level Flow overlay, e.g. ==
    state.evlog.active_flows_text = function(items)
        local parts = {}
        for _, item in ipairs(items or {}) do
            if should_show_levelflow_item(item) then
                parts[#parts + 1] = tostring(item.name) .. "=" .. tostring(item.state_text)
            end
        end
        if #parts == 0 then
            return "-"
        end
        return table.concat(parts, ",")
    end

    state.evlog.note_flow = function(name, state_text, previous, active_flows)
        if state_text == nil or state_text == "-" then
            return
        end
        local snapshot = " active_flows=" .. tostring(active_flows or "-")
        if previous and previous.state_text ~= state_text then
            local old_state = previous.state_text
            if (old_state == nil or old_state == "-") and state_text == "0" then
                return
            end
            local recent = state.evlog.recent()
            state.evlog.write("FLOW", "flow_changed",
                "flow=" .. tostring(name)
                .. " from=" .. tostring(old_state or "-")
                .. " to=" .. tostring(state_text)
                .. (recent and (" " .. recent) or "")
                .. snapshot)
            state.evlog.touch_action("flow:" .. tostring(name))
        elseif not previous and state.evlog.flow_baselined then
            state.evlog.write("FLOW", "flow_added",
                "flow=" .. tostring(name) .. " state=" .. tostring(state_text) .. snapshot)
        end
    end

    state.evlog.note_zones = function(zone_items)
        local cur = {}
        for _, z in ipairs(zone_items or {}) do
            cur[z.name] = true
        end
        local prev = state.evlog.zone_baseline
        if not prev then
            state.evlog.zone_baseline = cur
            return
        end
        local count = 0
        for _ in pairs(cur) do
            count = count + 1
        end
        for name in pairs(cur) do
            if not prev[name] then
                state.evlog.write("ZONE", "folder_activated",
                    "folder=" .. tostring(name) .. " active_zones=" .. count)
            end
        end
        for name in pairs(prev) do
            if not cur[name] then
                state.evlog.write("ZONE", "folder_deactivated",
                    "folder=" .. tostring(name) .. " active_zones=" .. count)
            end
        end
        state.evlog.zone_baseline = cur
    end

    state.evlog.mark_inventory_rebaseline = function(delay)
        state.evlog.inventory_baselined = false
        state.evlog.inventory_baseline = nil
        state.evlog.inv_rebaseline_until = os.clock() + (delay or 2.5)
    end

    state.evlog.is_loading = function()
        return state.evlog.transition_running == true
            or os.clock() < (state.evlog.inv_rebaseline_until or 0)
    end

    state.evlog.note_player_status = function(hp, max_hp, chapter_name, area_text)
        local now = os.clock()
        local ch = chapter_name
        if ch ~= nil and ch ~= "" and ch ~= "-" then
            if ch ~= state.evlog.last_chapter then
                if state.evlog.last_chapter ~= nil and cfg.evlog_area_zones then
                    state.evlog.write("AREA", "chapter_changed",
                        "from=" .. tostring(state.evlog.last_chapter) .. " to=" .. tostring(ch))
                end
                state.evlog.last_chapter = ch
            end
        end
        local area = area_text
        if area == "-" then
            area = nil
        end
        if area ~= state.evlog.last_area then
            if state.evlog.last_area ~= nil and cfg.evlog_area_zones then
                state.evlog.write("AREA", "area_changed",
                    "from=" .. tostring(state.evlog.last_area) .. " to=" .. tostring(area))
                state.evlog.touch_action("area:" .. tostring(area))
            end
            state.evlog.last_area = area
        end
        local player_addr = 0
        pcall(function()
            local go = get_re8_player()
            player_addr = go and go:get_address() or 0
        end)
        local quiet = state.evlog.is_loading()
        if player_addr ~= state.evlog.hp_player_addr then
            state.evlog.hp_player_addr = player_addr
            quiet = true
        end
        if quiet then
            state.evlog.hp_baselined = false
        end
        if cfg.evlog_combat and hp ~= nil and quiet then
            state.evlog.hp_baselined = true
            state.evlog.last_hp = hp
            state.evlog.hp_regen_from = nil
            state.evlog.hp_regen_until = 0
        elseif cfg.evlog_combat and hp ~= nil then
            if hp > 0 then
                state.evlog.player_dead_reported = false
            end
            if not state.evlog.hp_baselined then
                state.evlog.hp_baselined = true
                state.evlog.last_hp = hp
                state.evlog.hp_regen_from = nil
                state.evlog.hp_regen_until = 0
            else
                local prev_hp = state.evlog.last_hp or hp
                if hp < prev_hp then
                    if state.evlog.hp_regen_from then
                        local from = state.evlog.hp_regen_from
                        if prev_hp > from then
                            state.evlog.write("PLAYER", "hp_changed",
                                "hp=" .. state.evlog.fmt_hp(from) .. "->" .. state.evlog.fmt_hp(prev_hp)
                                .. " delta=" .. state.evlog.fmt_hp(prev_hp - from)
                                .. " max=" .. state.evlog.fmt_hp(max_hp))
                        end
                        state.evlog.hp_regen_from = nil
                        state.evlog.hp_regen_until = 0
                    end
                    local d = hp - prev_hp
                    state.evlog.write("PLAYER", "hp_changed",
                        "hp=" .. state.evlog.fmt_hp(prev_hp) .. "->" .. state.evlog.fmt_hp(hp)
                        .. " delta=" .. state.evlog.fmt_hp(d) .. " max=" .. state.evlog.fmt_hp(max_hp))
                    state.evlog.last_hp = hp
                elseif hp > prev_hp then
                    if not state.evlog.hp_regen_from then
                        state.evlog.hp_regen_from = prev_hp
                    end
                    state.evlog.hp_regen_until = now + 1.0
                    state.evlog.last_hp = hp
                end
                if state.evlog.hp_regen_from and now >= (state.evlog.hp_regen_until or 0) then
                    local from = state.evlog.hp_regen_from
                    local to = state.evlog.last_hp
                    state.evlog.hp_regen_from = nil
                    state.evlog.hp_regen_until = 0
                    if to ~= nil and to ~= from then
                        state.evlog.write("PLAYER", "hp_changed",
                            "hp=" .. state.evlog.fmt_hp(from) .. "->" .. state.evlog.fmt_hp(to)
                            .. " delta=" .. state.evlog.fmt_hp(to - from) .. " max=" .. state.evlog.fmt_hp(max_hp))
                    end
                end
            end
            if hp <= 0 and not state.evlog.player_dead_reported then
                state.evlog.player_dead_reported = true
                state.evlog.write("PLAYER", "dead")
                state.evlog.mark_inventory_rebaseline(2.5)
            end
        end
    end

    state.evlog.resolve_inventory_accessor = function()
        if state.evlog.inv_accessor ~= nil then
            return state.evlog.inv_accessor
        end
        local result = false
        pcall(function()
            local td = sdk.find_type_definition("app.InventoryManager")
            if not td then
                return
            end
            local best_method = nil
            local best_field = nil
            local methods = td:get_methods()
            if methods then
                for _, m in ipairs(methods) do
                    if not m:is_static() and m:get_num_params() == 0 then
                        local rt = m:get_return_type()
                        if rt and rt:get_full_name() == "app.Inventory" then
                            local nm = m:get_name() or ""
                            if nm:lower():find("active") or nm:lower():find("current") then
                                best_method = m
                                break
                            end
                            best_method = best_method or m
                        end
                    end
                end
            end
            if not best_method then
                local fields = td:get_fields()
                if fields then
                    for _, f in ipairs(fields) do
                        if not f:is_static() then
                            local t = f:get_type()
                            if t and t:get_full_name() == "app.Inventory" then
                                local nm = f:get_name() or ""
                                if nm:lower():find("active") or nm:lower():find("current") then
                                    best_field = f
                                    break
                                end
                                best_field = best_field or f
                            end
                        end
                    end
                end
            end
            if best_method then
                result = { kind = "method", handle = best_method, name = best_method:get_name() }
            elseif best_field then
                result = { kind = "field", handle = best_field, name = best_field:get_name() }
            end
        end)
        state.evlog.inv_accessor = result
        state.evlog.hooks_installed.inventory_accessor = result and result.name or "missing"
        return result
    end

    state.evlog.get_inventory = function()
        local inv = nil
        local acc = state.evlog.resolve_inventory_accessor()
        if acc then
            local manager = sdk.get_managed_singleton("app.InventoryManager")
            if manager then
                pcall(function()
                    if acc.kind == "method" then
                        inv = acc.handle:call(manager)
                    else
                        inv = acc.handle:get_data(manager)
                    end
                end)
            end
        end
        if not (inv and sdk.is_managed_object(inv)) then
            local cached = state.evlog.cached_inventory
            if cached and sdk.is_managed_object(cached) then
                inv = cached
            end
        end
        if inv and sdk.is_managed_object(inv) then
            state.evlog.cached_inventory = inv
            return inv
        end
        return nil
    end

    state.evlog.tick_inventory = function()
        local now = os.clock()
        if state.evlog.transition_running == true then
            state.evlog.inventory_baselined = false
            return
        end
        if now < (state.evlog.inv_rebaseline_until or 0) then
            state.evlog.inventory_baselined = false
            return
        end
        local go = get_re8_player()
        if not go then
            return
        end
        local addr = 0
        pcall(function()
            addr = go:get_address()
        end)
        if addr == 0 then
            return
        end
        if addr ~= state.evlog.inv_last_player_addr then
            state.evlog.inv_last_player_addr = addr
            state.evlog.inventory_baselined = false
            state.evlog.cached_inventory = nil
            return
        end

        local inv = state.evlog.get_inventory()
        if not inv then
            return
        end

        local counts = {}
        local ok = pcall(function()
            local items = inv:get_field("<items>k__BackingField")
            if not items then
                return
            end
            local n = items:call("get_Count") or 0
            for i = 0, n - 1 do
                local item = items:call("get_Item", i)
                if item then
                    local work = item:get_field("<work>k__BackingField")
                    if work then
                        local id = work:get_field("ItemID")
                        local key = tostring(id)
                        local e = counts[key]
                        if not e then
                            e = { stack = 0, loaded = 0, hidden = false }
                            counts[key] = e
                        end
                        e.stack = e.stack + (tonumber(work:get_field("StackSize")) or 0)
                        e.loaded = e.loaded + (tonumber(work:get_field("IncludeStackSize")) or 0)
                        if work:get_field("IsHidden") == true then
                            e.hidden = true
                        end
                    end
                end
            end
        end)
        if not ok then
            return
        end

        state.evlog.ensure_item_names()
        local money = state.evlog.read_money(inv)

        local base = state.evlog.inventory_baseline
        if not state.evlog.inventory_baselined or state.evlog.rebaseline_inventory or not base then
            state.evlog.inventory_baseline = counts
            state.evlog.inventory_baselined = true
            state.evlog.rebaseline_inventory = false
            state.evlog.money_last = money
            return
        end
        state.evlog.inventory_baseline = counts

        local money_delta = nil
        if money ~= nil and state.evlog.money_last ~= nil then
            money_delta = money - state.evlog.money_last
        end

        local increased = {}
        local decreased = {}
        local ammo_changed = {}
        local decreased_non_ammo = false
        for key, cur in pairs(counts) do
            local prev = base[key] or { stack = 0, loaded = 0, hidden = false }
            local ds = cur.stack - prev.stack
            local dl = cur.loaded - prev.loaded
            local hidden = (cur.hidden == true) or (prev.hidden == true)
            if ds > 0 then
                increased[#increased + 1] = { key = key, cur = cur, prev = prev, ds = ds, hidden = hidden }
            elseif ds < 0 then
                decreased[#decreased + 1] = { key = key, cur = cur, prev = prev, ds = ds, hidden = hidden }
                if (cur.loaded or 0) == 0 and (prev.loaded or 0) == 0 then
                    decreased_non_ammo = true
                end
            end
            if dl ~= 0 then
                ammo_changed[#ammo_changed + 1] = { key = key, cur = cur, prev = prev, dl = dl }
            end
        end
        for key, prev in pairs(base) do
            if not counts[key] then
                local ds = -(prev.stack or 0)
                if ds < 0 then
                    decreased[#decreased + 1] = {
                        key = key, cur = { stack = 0, loaded = 0, hidden = false },
                        prev = prev, ds = ds, hidden = prev.hidden == true,
                    }
                    if (prev.loaded or 0) == 0 then
                        decreased_non_ammo = true
                    end
                end
                local dl = -(prev.loaded or 0)
                if dl < 0 then
                    ammo_changed[#ammo_changed + 1] = {
                        key = key, cur = { stack = 0, loaded = 0, hidden = false }, prev = prev, dl = dl,
                    }
                end
            end
        end

        table.sort(increased, function(a, b)
            return tostring(a.key) < tostring(b.key)
        end)
        table.sort(decreased, function(a, b)
            return tostring(a.key) < tostring(b.key)
        end)
        table.sort(ammo_changed, function(a, b)
            return tostring(a.key) < tostring(b.key)
        end)

        local source = "pickup"
        if #increased > 0 then
            if money_delta ~= nil and money_delta < 0 then
                source = "bought"
            elseif decreased_non_ammo then
                source = "crafted"
            end
        end

        for _, inc in ipairs(increased) do
            local nm = state.evlog.item_name(inc.key)
            local line = "item=" .. nm .. "(" .. inc.key .. ")"
                .. " delta=+" .. inc.ds .. " total=" .. inc.cur.stack
                .. " source=" .. source
                .. (inc.hidden and " hidden=true" or "")
            if source == "pickup" then
                state.evlog.pickup_seq = state.evlog.pickup_seq + 1
                line = "order=#" .. state.evlog.pickup_seq .. " " .. line
                state.evlog.touch_action("pickup:" .. nm)
            else
                state.evlog.touch_action("inv:" .. nm)
            end
            state.evlog.write("PICKUP", "item_acquired", line)
        end

        for _, dec in ipairs(decreased) do
            local nm = state.evlog.item_name(dec.key)
            state.evlog.touch_action("inv:" .. nm)
            state.evlog.write("INV", "item_used_or_removed",
                "item=" .. nm .. "(" .. dec.key .. ")"
                .. " delta=" .. dec.ds .. " total=" .. dec.cur.stack
                .. (dec.hidden and " hidden=true" or ""))
        end

        for _, a in ipairs(ammo_changed) do
            local nm = state.evlog.item_name(a.key)
            if a.dl < 0 then
                state.evlog.touch_action("fired:" .. nm)
                state.evlog.write("ACTION", "weapon_fired",
                    "weapon=" .. nm .. "(" .. a.key .. ")"
                    .. " ammo=" .. a.prev.loaded .. "->" .. a.cur.loaded .. " delta=" .. a.dl)
            else
                state.evlog.touch_action("reload:" .. nm)
                state.evlog.write("ACTION", "weapon_reloaded",
                    "weapon=" .. nm .. "(" .. a.key .. ")"
                    .. " ammo=" .. a.prev.loaded .. "->" .. a.cur.loaded)
            end
        end

        if money ~= nil and state.evlog.money_last ~= nil and money ~= state.evlog.money_last then
            local d = money - state.evlog.money_last
            state.evlog.touch_action("inv:money")
            state.evlog.write("INV", "money_changed",
                "from=" .. state.evlog.money_last .. " to=" .. money .. " delta=" .. d)
            state.evlog.money_last = money
        elseif money ~= nil then
            state.evlog.money_last = money
        end
    end

    state.evlog.resolve_money_accessor = function()
        if state.evlog.money_accessor ~= nil then
            return state.evlog.money_accessor
        end
        local result = false
        pcall(function()
            local td = sdk.find_type_definition("app.Inventory")
            if not td then
                return
            end
            for _, nm in ipairs({ "get_money", "getMoney" }) do
                local m = td:get_method(nm)
                if m then
                    result = { kind = "method", handle = m, name = nm }
                    return
                end
            end
            local f = td:get_field("<money>k__BackingField")
            if f then
                result = { kind = "field", handle = f, name = "<money>k__BackingField" }
            end
        end)
        state.evlog.money_accessor = result
        state.evlog.hooks_installed.money_accessor = result and ("app.Inventory." .. result.name) or "missing"
        return result
    end

    state.evlog.read_money = function(inv)
        if state.evlog.money_unavailable or not inv then
            return nil
        end
        local acc = state.evlog.resolve_money_accessor()
        if not acc then
            state.evlog.money_unavailable = true
            return nil
        end
        local money = nil
        pcall(function()
            local v = nil
            if acc.kind == "method" then
                v = acc.handle:call(inv)
            else
                v = acc.handle:get_data(inv)
            end
            money = tonumber(v)
        end)
        return money
    end

    state.evlog.observe_enemy = function(addr, kind, name, hp, max_hp, is_dead, pool, active, go)
        local em = state.evlog.enemy_map
        local prev = em[addr]
        local dead = is_dead == true
        if not prev then
            em[addr] = { hp = hp, max_hp = max_hp, dead = dead, kind = kind, name = name, go = go }
            state.evlog.touch_action("enemy:" .. tostring(kind))
            state.evlog.write("ENEMY", "spawned",
                "kind=" .. tostring(kind) .. " name=" .. tostring(name)
                .. " hp=" .. state.evlog.fmt_hp(hp) .. "/" .. state.evlog.fmt_hp(max_hp)
                .. " pool=" .. tostring(pool or "-") .. " active=" .. active)
            return
        end
        if hp ~= nil and prev.hp ~= nil and hp < prev.hp then
            state.evlog.touch_action("damage:" .. tostring(kind))
            state.evlog.write("COMBAT", "enemy_damaged",
                "kind=" .. tostring(kind) .. " name=" .. tostring(name)
                .. " hp=" .. state.evlog.fmt_hp(prev.hp) .. "->" .. state.evlog.fmt_hp(hp)
                .. " delta=" .. state.evlog.fmt_hp(hp - prev.hp) .. " max=" .. state.evlog.fmt_hp(max_hp))
        end
        if dead and not prev.dead then
            state.evlog.touch_action("kill:" .. tostring(kind))
            state.evlog.write("ENEMY", "dead",
                "kind=" .. tostring(kind) .. " name=" .. tostring(name)
                .. " active=" .. active)
        end
        prev.hp = hp
        if max_hp ~= nil then
            prev.max_hp = max_hp
        end
        prev.dead = dead
        if kind ~= nil then
            prev.kind = kind
        end
        if name ~= nil then
            prev.name = name
        end
        if go ~= nil then
            prev.go = go
        end
    end

    state.evlog.flush_despawned_enemies = function(seen, active)
        for addr, prev in pairs(state.evlog.enemy_map) do
            if not seen[addr] then
                local hp = prev.hp
                local dead = false
                pcall(function()
                    if prev.go and sdk.is_managed_object(prev.go) then
                        local cur_hp, _, flags = get_enemy_hp_re8(prev.go)
                        if cur_hp ~= nil then
                            hp = cur_hp
                        end
                        dead = (flags and flags.is_dead == true) or false
                    end
                end)
                local hp_value = tonumber(hp)
                if hp_value ~= nil and hp_value <= 0 then
                    dead = true
                end
                local who = "kind=" .. tostring(prev.kind or "?") .. " name=" .. tostring(prev.name or "?")
                if dead and not prev.dead then
                    state.evlog.touch_action("kill:" .. tostring(prev.kind or "?"))
                    state.evlog.write("ENEMY", "dead", who .. " active=" .. active)
                else
                    state.evlog.write("ENEMY", "despawned",
                        who .. " last_hp=" .. state.evlog.fmt_hp(hp) .. "/" .. state.evlog.fmt_hp(prev.max_hp)
                        .. " active=" .. active)
                end
                state.evlog.enemy_map[addr] = nil
            end
        end
    end

    state.evlog.note_enemies_snapshot = function(items, active_count)
        if not cfg.evlog_enabled or not cfg.evlog_combat then
            return
        end
        local seen = {}
        local active = 0
        for _, it in ipairs(items or {}) do
            if (it.addr or 0) ~= 0 then
                active = active + 1
            end
        end
        local baselined = state.evlog.enemies_baselined and not state.evlog.is_loading()
        if not baselined then
            state.evlog.enemy_map = {}
        end
        for _, it in ipairs(items or {}) do
            local addr = it.addr or 0
            if addr ~= 0 then
                seen[addr] = true
                if baselined then
                    state.evlog.observe_enemy(addr, it.enemy_label, it.spawn_name,
                        it.hp, it.max_hp, it.is_dead, it.pool_name, active, it.go)
                else
                    state.evlog.enemy_map[addr] = {
                        hp = it.hp, max_hp = it.max_hp,
                        dead = it.is_dead == true,
                        kind = it.enemy_label, name = it.spawn_name, go = it.go,
                    }
                end
            end
        end
        if baselined then
            state.evlog.flush_despawned_enemies(seen, active)
        end
        state.evlog.enemies_baselined = true
    end

    state.evlog.tick_enemies = function()
        local enemy_manager = sdk.get_managed_singleton("app.EnemyManager")
        if not enemy_manager then
            state.evlog.enemy_map = {}
            return
        end
        local list = nil
        pcall(function()
            list = enemy_manager:call("getActiveEnemy")
        end)
        local count = 0
        pcall(function()
            count = (list and list:call("get_Count")) or 0
        end)

        local seen = {}
        local found = {}
        local baselined = state.evlog.enemies_baselined and not state.evlog.is_loading()
        if not baselined then
            state.evlog.enemy_map = {}
        end
        local em = state.evlog.enemy_map
        local process = function(index)
            local item = list:call("get_Item", index)
            local go = item and item:call("get_GameObject")
            if not go then
                return
            end
            local addr = 0
            pcall(function()
                addr = go:get_address()
            end)
            if addr == 0 or seen[addr] then
                return
            end
            seen[addr] = true
            local prev = em[addr]
            local name, kind, pool = nil, nil, nil
            if prev then
                name = prev.name
                kind = prev.kind
            else
                name = tostring(go:call("get_Name") or "?")
                kind = get_enemy_label(name)
                pool = find_pool_folder_name_re8(go)
            end
            local hp, max_hp, flags = get_enemy_hp_re8(go)
            found[#found + 1] = {
                addr = addr, go = go, kind = kind, name = name, pool = pool,
                hp = hp, max_hp = max_hp, dead = (flags and flags.is_dead) or false,
            }
        end

        for i = 0, count - 1 do
            pcall(process, i)
        end

        for _, e in ipairs(found) do
            if baselined then
                state.evlog.observe_enemy(e.addr, e.kind, e.name, e.hp, e.max_hp, e.dead, e.pool, #found, e.go)
            else
                em[e.addr] = {
                    hp = e.hp, max_hp = e.max_hp, dead = e.dead,
                    kind = e.kind, name = e.name, go = e.go,
                }
            end
        end

        if baselined then
            state.evlog.flush_despawned_enemies(seen, #found)
        end
        state.evlog.enemies_baselined = true
    end

    state.evlog.tick_saves = function()
        local td = state.evlog.save_td
        if td == nil then
            td = sdk.find_type_definition("via.storage.saveService.SaveService") or false
            state.evlog.save_td = td
            if td then
                state.evlog.save_count_m = td:get_method("getSaveFileDetailTblCount") or false
                state.evlog.save_get_m = td:get_method("getSaveFileDetailTbl") or false
            end
        end
        local count_m = state.evlog.save_count_m
        local get_m = state.evlog.save_get_m
        if not td or not count_m or not get_m then
            return
        end
        local count = 0
        local ok = pcall(function()
            count = count_m:call(nil)
        end)
        if not ok then
            return
        end

        local prev_by_slot = {}
        for _, s in ipairs(state.evlog.save_baseline or {}) do
            prev_by_slot[tostring(s.slot)] = s
        end
        local slots = {}
        local changed_entries = {}
        local changed_details = {}
        for i = 0, count - 1 do
            pcall(function()
                local detail = get_m:call(nil, i)
                if not detail then
                    return
                end
                local slot = detail:call("get_Slot")
                if (tonumber(slot) or 0) < 0 then
                    return
                end
                local ts = detail:call("get_LastUpdateTimeStamp")
                local entry = { slot = slot, ts = ts }
                local p = prev_by_slot[tostring(slot)]
                if p and p.ts == ts then
                    entry.title = p.title
                    entry.subtitle = p.subtitle
                elseif state.evlog.saves_baselined then
                    changed_entries[#changed_entries + 1] = entry
                    changed_details[#changed_details + 1] = detail
                end
                slots[#slots + 1] = entry
            end)
        end

        if count == 0 then
            state.evlog.save_baseline = slots
            return
        end

        if not state.evlog.saves_baselined or not state.evlog.save_baseline then
            state.evlog.save_baseline = slots
            state.evlog.saves_baselined = true
            return
        end

        if #changed_entries >= 2 then
            state.evlog.save_baseline = slots
            return
        end

        for idx, entry in ipairs(changed_entries) do
            local detail = changed_details[idx]
            if detail then
                pcall(function()
                    entry.title = detail:call("get_Title")
                    entry.subtitle = detail:call("get_SubTitle")
                end)
            end
            state.evlog.touch_action("save:" .. tostring(entry.slot))
            state.evlog.write("SAVE", "completed",
                "slot=" .. tostring(entry.slot) .. " auto=" .. tostring(entry.slot == 0)
                .. " title=" .. tostring(entry.title or "") .. " subtitle=" .. tostring(entry.subtitle or ""))
        end
        state.evlog.save_baseline = slots
    end

    state.evlog.tick_transition = function()
        local stm = sdk.get_managed_singleton("app.SceneTransitionManager")
        if not stm then
            return
        end
        local running = nil
        pcall(function()
            running = stm:call("get_IsRunningTransition")
        end)
        if running == nil then
            return
        end
        if state.evlog.transition_running == nil then
            state.evlog.transition_running = running
            return
        end
        if running ~= state.evlog.transition_running then
            if running then
                local chapter = nil
                pcall(function()
                    chapter = stm:call("get_CurrentChapter")
                end)
                state.evlog.write("LOADSTATE", "transition_start",
                    chapter ~= nil and ("chapter=" .. tostring(chapter)) or nil)
            else
                state.evlog.write("LOADSTATE", "transition_end")
                state.evlog.inv_rebaseline_until = os.clock() + 2.0
                state.evlog.inventory_baselined = false
            end
            state.evlog.transition_running = running
        end
    end

    state.evlog.tick = function()
        if not cfg.evlog_enabled or not IS_RE8 then
            return
        end
        local now = os.clock()
        if cfg.evlog_pickups and (now - (state.evlog.inventory_last or 0)) >= 0.20 then
            state.evlog.inventory_last = now
            pcall(state.evlog.tick_inventory)
        end
        if cfg.evlog_combat and not (cfg.show_enemy_spawn_overlay or cfg.show_enemy_esp)
            and (now - (state.evlog.enemy_last or 0)) >= 0.25 then
            state.evlog.enemy_last = now
            pcall(state.evlog.tick_enemies)
        end
        if cfg.evlog_save_load and (now - (state.evlog.save_last or 0)) >= 1.0 then
            state.evlog.save_last = now
            pcall(state.evlog.tick_saves)
        end
        if (cfg.evlog_flow or cfg.evlog_pickups or cfg.evlog_save_load or cfg.evlog_area_zones)
            and (now - (state.evlog.transition_last or 0)) >= 0.25 then
            state.evlog.transition_last = now
            pcall(state.evlog.tick_transition)
        end
        if (now - (state.evlog.heartbeat_last or 0)) >= 30.0 then
            state.evlog.heartbeat_last = now
            local go = get_re8_player()
            if go and state.evlog.transition_running ~= true then
                local flows = #(state.levelflows or {})
                local zones = #(state.enemy_spawn_zones or {})
                local active_enemies = 0
                for _ in pairs(state.evlog.enemy_map or {}) do
                    active_enemies = active_enemies + 1
                end
                state.evlog.write("HEARTBEAT", "heartbeat",
                    "flows=" .. flows .. " zones=" .. zones
                    .. " active_enemies=" .. active_enemies)
            end
        end
    end

    state.evlog.on_save = function(tag)
        if cfg.evlog_enabled and cfg.evlog_save_load then
            state.evlog.touch_action("save:" .. tostring(tag))
            state.evlog.write("SAVE", tag)
        end
    end

    state.evlog.on_load = function(tag, slot)
        if cfg.evlog_enabled and cfg.evlog_save_load then
            state.evlog.touch_action("load:" .. tostring(tag))
            state.evlog.write("LOAD", tag, slot ~= nil and ("slot=" .. tostring(slot)) or nil)
        end
    end

    state.evlog.install_hooks = function()
        local H = state.evlog.hooks_installed
        if IS_RE8 then
            H.inventory_accessor = H.inventory_accessor or "pending"
            H.money_accessor = H.money_accessor or "pending"
            local inv_td = sdk.find_type_definition("app.Inventory")
            local sell_m = inv_td and inv_td:get_method("findSellableItems(System.Boolean)")
            if sell_m then
                sdk.hook(sell_m, function(args)
                    pcall(function()
                        local inv = sdk.to_managed_object(args[2])
                        if inv then
                            state.evlog.cached_inventory = inv
                        end
                    end)
                end, function(retval)
                    return retval
                end)
                H.findSellableItems = true
            else
                H.findSellableItems = false
            end
            local slfm_td = sdk.find_type_definition("app.SaveLoadFlowManager")
            if slfm_td then
                local m = slfm_td:get_method("requestAutoSave")
                if m then
                    sdk.hook(m, function()
                        pcall(state.evlog.on_save, "request_auto_save")
                    end, function(retval)
                        return retval
                    end)
                    H.requestAutoSave = true
                else
                    H.requestAutoSave = false
                end
                local setm = slfm_td:get_method("set_AutoLoadUseSlotNoFromSlotLoad(System.Int32)")
                    or slfm_td:get_method("set_AutoLoadUseSlotNoFromSlotLoad")
                if setm then
                    sdk.hook(setm, function(args)
                        pcall(function()
                            local slot = nil
                            pcall(function()
                                slot = sdk.to_int64(args[3]) & 0xFFFFFFFF
                            end)
                            if slot == nil then
                                pcall(function()
                                    slot = tonumber(tostring(args[3]))
                                end)
                            end
                            state.evlog.pending_load_slot = slot
                            state.evlog.on_load("select_slot", slot)
                        end)
                    end, function(retval)
                        return retval
                    end)
                    H.setAutoLoadSlot = true
                else
                    H.setAutoLoadSlot = false
                end
                local cm = slfm_td:get_method("requestContinue")
                if cm then
                    sdk.hook(cm, function()
                        pcall(function()
                            local slot = state.evlog.pending_load_slot
                            state.evlog.on_load("request_continue", slot)
                            state.evlog.pending_load_slot = nil
                            state.evlog.mark_inventory_rebaseline(2.5)
                        end)
                    end, function(retval)
                        return retval
                    end)
                    H.requestContinue = true
                else
                    H.requestContinue = false
                end
            end

            local stm_td = sdk.find_type_definition("app.SceneTransitionManager")
            if stm_td then
                local nj = stm_td:get_method("requestNewGameJump(System.String, System.Boolean)")
                if nj then
                    sdk.hook(nj, function(args)
                        pcall(function()
                            local target = nil
                            local obj = sdk.to_managed_object(args[3])
                            if obj then
                                target = obj:call("ToString")
                            end
                            if cfg.evlog_enabled and cfg.evlog_flow then
                                state.evlog.touch_action("jump:new_game")
                                state.evlog.write("SCENE", "request_new_game_jump",
                                    "target=" .. tostring(target))
                            end
                            state.evlog.mark_inventory_rebaseline(2.5)
                        end)
                    end, function(retval)
                        return retval
                    end)
                    H.requestNewGameJump = true
                else
                    H.requestNewGameJump = false
                end
                local lj = stm_td:get_method("requestLoadGameJump(System.Boolean)")
                if lj then
                    sdk.hook(lj, function()
                        pcall(function()
                            if cfg.evlog_enabled and cfg.evlog_flow then
                                state.evlog.touch_action("jump:load_game")
                                state.evlog.write("SCENE", "request_load_game_jump")
                            end
                            state.evlog.mark_inventory_rebaseline(2.5)
                        end)
                    end, function(retval)
                        return retval
                    end)
                    H.requestLoadGameJump = true
                else
                    H.requestLoadGameJump = false
                end
                local mj = stm_td:get_method("requestMainMenuJump(System.Boolean)")
                if mj then
                    sdk.hook(mj, function()
                        pcall(function()
                            if cfg.evlog_enabled and cfg.evlog_flow then
                                state.evlog.touch_action("jump:main_menu")
                                state.evlog.write("SCENE", "request_main_menu_jump")
                            end
                            state.evlog.mark_inventory_rebaseline(2.5)
                        end)
                    end, function(retval)
                        return retval
                    end)
                    H.requestMainMenuJump = true
                else
                    H.requestMainMenuJump = false
                end
                local cj = stm_td:get_method("requestChangeChapter_InGame(System.String)")
                if cj then
                    sdk.hook(cj, function(args)
                        pcall(function()
                            local target = nil
                            local obj = sdk.to_managed_object(args[3])
                            if obj then
                                target = obj:call("ToString")
                            end
                            if cfg.evlog_enabled and cfg.evlog_flow then
                                state.evlog.touch_action("jump:" .. tostring(target))
                                state.evlog.write("SCENE", "request_change_chapter",
                                    "target=" .. tostring(target))
                            end
                            state.evlog.mark_inventory_rebaseline(2.5)
                        end)
                    end, function(retval)
                        return retval
                    end)
                    H.requestChangeChapter_InGame = true
                else
                    H.requestChangeChapter_InGame = false
                end
            end
        elseif IS_RE7 then
            local sd_td = sdk.find_type_definition("app.SaveDataManager")
            if sd_td then
                local specs = {
                    { "saveFileAuto", "SAVE", "save_file_auto" },
                    { "loadFileAuto", "LOAD", "load_file_auto" },
                    { "saveFileMenu", "SAVE", "save_file_menu" },
                    { "loadFileMenu", "LOAD", "load_file_menu" },
                }
                for _, spec in ipairs(specs) do
                    local m = sd_td:get_method(spec[1])
                    if m then
                        sdk.hook(m, function()
                            pcall(function()
                                if cfg.evlog_enabled and cfg.evlog_save_load then
                                    state.evlog.write(spec[2], spec[3])
                                end
                            end)
                        end, function(retval)
                            return retval
                        end)
                        H["re7_" .. spec[1]] = true
                    else
                        H["re7_" .. spec[1]] = false
                    end
                end
            end
        elseif IS_RE9 then
            local svc_td = sdk.find_type_definition("app.SaveServiceManager")
            if svc_td then
                local rs = svc_td:get_method("requestSave")
                if rs then
                    sdk.hook(rs, function()
                        pcall(function()
                            if cfg.evlog_enabled and cfg.evlog_save_load then
                                state.evlog.write("SAVE", "request_save")
                            end
                        end)
                    end, function(retval)
                        return retval
                    end)
                    H.re9_requestSave = true
                else
                    H.re9_requestSave = false
                end
                local rl = svc_td:get_method("requestLoad")
                if rl then
                    sdk.hook(rl, function()
                        pcall(function()
                            if cfg.evlog_enabled and cfg.evlog_save_load then
                                state.evlog.write("LOAD", "request_load")
                            end
                        end)
                    end, function(retval)
                        return retval
                    end)
                    H.re9_requestLoad = true
                else
                    H.re9_requestLoad = false
                end
            end
        end
    end

    state.evlog.reset = function()
        state.evlog.close_file()
        state.evlog.session_start = nil
        state.evlog.inventory_baseline = nil
        state.evlog.inventory_baselined = false
        state.evlog.inv_rebaseline_until = 0
        state.evlog.inv_last_player_addr = nil
        state.evlog.inv_accessor = nil
        state.evlog.cached_inventory = nil
        state.evlog.recent_actions = {}
        state.evlog.item_names = nil
        state.evlog.money_last = nil
        state.evlog.money_unavailable = nil
        state.evlog.money_accessor = nil
        state.evlog.enemy_map = {}
        state.evlog.enemies_baselined = false
        state.evlog.scene_addr = nil
        state.evlog.flow_baselined = false
        state.evlog.zone_baseline = nil
        state.evlog.last_chapter = nil
        state.evlog.last_area = nil
        state.evlog.last_hp = nil
        state.evlog.hp_baselined = false
        state.evlog.hp_player_addr = nil
        state.evlog.hp_regen_from = nil
        state.evlog.hp_regen_until = 0
        state.evlog.player_dead_reported = false
        state.evlog.save_baseline = nil
        state.evlog.save_td = nil
        state.evlog.save_count_m = nil
        state.evlog.save_get_m = nil
        state.evlog.saves_baselined = false
        state.evlog.rebaseline_inventory = true
        state.evlog.pending_load_slot = nil
        state.evlog.transition_running = nil
        state.evlog.heartbeat_last = 0
        state.evlog.write_retry_after = 0
        state.evlog.ring = {}
    end

    state.evlog.add_marker = function()
        state.evlog.write("MARKER", "marker",
            "active_flows=" .. state.evlog.active_flows_text(state.levelflows))
        show_status_message("Event log marker written")
    end

    state.evlog.copy_recent = function()
        if #state.evlog.ring == 0 then
            show_status_message("No events to copy")
            return
        end
        if copy_to_clipboard(state.evlog.ring[#state.evlog.ring].text) then
            show_status_message("Copied recent event")
        end
    end

    state.evlog.clear_view = function()
        state.evlog.ring = {}
    end

    state.evlog.truncate_file = function()
        state.evlog.close_file()
        pcall(function()
            local f = io.open(state.evlog.log_path, "w")
            if f then
                f:close()
            end
        end)
        state.evlog.open_file()
        state.evlog.write("MARKER", "file_truncated")
        show_status_message("Event log truncated")
    end

    state.evlog.cat_colors = {
        PICKUP = 0xFF88FF44,
        INV = 0xFFFFDD66,
        ACTION = 0xFF66AADD,
        FLOW = 0xFF55CCFF,
        SCENE = 0xFFCC99FF,
        AREA = 0xFFFFDD88,
        ZONE = 0xFFFF88CC,
        SAVE = 0xFF88FF88,
        LOAD = 0xFF88FF88,
        PLAYER = 0xFF6666FF,
        ENEMY = 0xFF5588FF,
        COMBAT = 0xFF4444FF,
        LOADSTATE = 0xFFAAAAAA,
        MARKER = 0xFFFFFFFF,
        HEARTBEAT = 0xFFAAAAAA,
    }

    state.dev_tab_events = function()
        if not IS_RE8 then
            imgui.text_colored(
                "Only save/load hooks are active on RE7/RE9; inventory, flow, area and combat logging are RE8-only.",
                0xFFAAAAAA)
        end
        local changed, enabled = imgui.checkbox("Enable Event Logger", cfg.evlog_enabled)
        if changed then
            cfg.evlog_enabled = enabled
            cfg_save()
        end

        local pk_changed, pk = imgui.checkbox("Pickups", cfg.evlog_pickups)
        if pk_changed then
            cfg.evlog_pickups = pk
            cfg_save()
        end
        imgui.same_line()
        local fl_changed, fl = imgui.checkbox("Flow", cfg.evlog_flow)
        if fl_changed then
            cfg.evlog_flow = fl
            cfg_save()
        end
        imgui.same_line()
        local sv_changed, sv = imgui.checkbox("Save/Load", cfg.evlog_save_load)
        if sv_changed then
            cfg.evlog_save_load = sv
            cfg_save()
        end
        imgui.same_line()
        local az_changed, az = imgui.checkbox("Area/Zones", cfg.evlog_area_zones)
        if az_changed then
            cfg.evlog_area_zones = az
            cfg_save()
        end
        imgui.same_line()
        local cb_changed, cb = imgui.checkbox("Combat", cfg.evlog_combat)
        if cb_changed then
            cfg.evlog_combat = cb
            state.evlog.enemy_map = {}
            state.evlog.enemies_baselined = false
            cfg_save()
        end

        imgui.text_colored("Log file: reframework/data/" .. state.evlog.log_path, 0xFFAAAAAA)
        imgui.text_colored(string.format("Total events: %d | Pickups: %d",
            state.evlog.seq, state.evlog.pickup_seq), 0xFFAAAAAA)

        if imgui.tree_node("Hooks Status") then
            local names = {}
            for k in pairs(state.evlog.hooks_installed) do
                names[#names + 1] = k
            end
            table.sort(names)
            for _, k in ipairs(names) do
                local ok = state.evlog.hooks_installed[k]
                if type(ok) == "string" then
                    imgui.text_colored(string.format("%s %s", k, ok),
                        (ok ~= "missing" and ok ~= "pending") and 0xFF88FF44 or 0xFF6666FF)
                else
                    imgui.text_colored(string.format("%s %s", k, ok and "ok" or "missing"),
                        ok and 0xFF88FF44 or 0xFF6666FF)
                end
            end
            imgui.tree_pop()
        end

        imgui.separator()

        if imgui.button("Add Marker##evlog_marker") then
            state.evlog.add_marker()
        end
        imgui.same_line()
        if imgui.button("Copy Recent##evlog_copy") then
            state.evlog.copy_recent()
        end
        imgui.same_line()
        if imgui.button("Clear View##evlog_clear") then
            state.evlog.clear_view()
        end
        imgui.same_line()
        if imgui.button("Truncate File##evlog_truncate") then
            state.evlog.truncate_file()
        end

        local filter_changed, filter_value = imgui.input_text("Filter##evlog_filter", cfg.evlog_filter, 256)
        if filter_changed then
            cfg.evlog_filter = filter_value
            cfg_save()
        end

        imgui.separator()
        imgui.text_colored("Recent Events", 0xFFFFDD66)

        local filter = cfg.evlog_filter or ""
        local shown = 0
        for i = #state.evlog.ring, 1, -1 do
            local entry = state.evlog.ring[i]
            if filter == "" or (entry.text and entry.text:find(filter, 1, true)) then
                imgui.text_colored(entry.text, state.evlog.cat_colors[entry.cat] or 0xFFFFFFFF)
                shown = shown + 1
                if shown >= 200 then
                    break
                end
            end
        end
        if #state.evlog.ring == 0 then
            imgui.text_colored("No events yet.", 0xFFAAAAAA)
        end
    end

    state.evlog.install_hooks()
end

re.on_application_entry("UpdateMotion", function()
    process_deferred()
end)

re.on_frame(function()
    process_spawn_input()
    pcall(state.capture_process_input)
    if IS_RE8 then pcall(state.graph_process) end
    draw_selected_gizmo(state.selected)
    if cfg.show_objects or cfg.show_object_overlay or cfg.show_enemy_spawn_points then
        maybe_refresh()
    end
    maybe_refresh_level_flows()
    maybe_refresh_enemy_spawn_overlay()
    state.refresh_player_status()
    pcall(state.evlog.tick)
    if IS_RE7 and cfg.show_chapter_overlay
        and (os.clock() - (state.re7_chapter_last_scan or 0)) >= 0.5 then
        state.re7_chapter_last_scan = os.clock()
        pcall(state.refresh_chapter_re7)
    end
    if IS_RE3 and draw and not BIORAND_D2D_CONFIRMED then
        pcall(state.draw_all_overlays)
    end
    pcall(state.capture_rows_maybe_flush)
end)

-- == Graphing tab: Item Guid Capture (RE8) ==
state.graph = {
    items = {},
    last_scan = 0,
    name_cache = {},
    target = nil,
    rt = nil,
    nodes = nil,
    nodes_count = 0,
}

state.graph_load_nodes = function()
    local data = nil
    pcall(function() data = json.load_file("biorand_graph_nodes.json") end)
    if type(data) ~= "table" or type(data.items) ~= "table" then
        state.graph.nodes, state.graph.nodes_count = false, 0
        return
    end
    local nodes, count = {}, 0
    for guid, entry in pairs(data.items) do
        if type(entry) == "table" then
            nodes[string.lower(guid)] = entry
            count = count + 1
        end
    end
    state.graph.nodes, state.graph.nodes_count = nodes, count
end

state.graph_node_text = function(guid)
    local nodes = state.graph.nodes
    if not nodes then
        return "No biorand_graph_nodes.json: generate a seed to get one", 0xFFFF8844
    end
    local entry = nodes[string.lower(guid)]
    if not entry then
        return "Not on the Items tab", 0xFFFF8844
    end
    local text
    if entry.node and entry.node ~= "" then
        text = "Node: " .. entry.node
    else
        text = "Node: none"
    end
    if entry.location and entry.location ~= "" then
        text = text .. "   (" .. entry.location .. ")"
    end
    if entry.requires and entry.requires ~= "" then
        text = text .. "   needs: " .. entry.requires
    end
    return text, (entry.node and entry.node ~= "") and 0xFF66FF99 or 0xFFFF8844
end

state.graph_item_name = function(spawn, instance)
    local id = nil
    pcall(function() id = spawn:call("get_spawnItemId") end)
    if (not id or id == 0) then
        pcall(function() id = spawn:get_field("RequestDropItemID") end)
    end
    if id and id ~= 0 and state.graph.name_cache[id] then
        return state.graph.name_cache[id]
    end

    local name = nil
    pcall(function()
        local isp = sdk.get_managed_singleton("app.ItemSpecification")
        local unit = isp and id and id ~= 0 and isp:call("findItemSpec", id)
        local basic = unit and unit:get_field("Basic")
        local raw = basic and message_get_method and message_get_method:call(nil, basic:get_field("NameMessageID"))
        if raw then
            name = tostring(raw):gsub("<[^>]+>", ""):gsub("{%d+}%s*", ""):gsub("[\r\n]+", " ")
        end
    end)
    if name and name ~= "" and name:sub(1, 1) ~= "#" then
        state.graph.name_cache[id] = name
        return name
    end

    local go_name = nil
    pcall(function() go_name = tostring(instance:call("get_GameObject"):call("get_Name")) end)
    return go_name or "Unknown item"
end

state.graph_scan = function()
    local now = os.clock()
    if now - state.graph.last_scan < 0.5 then
        return
    end
    state.graph.last_scan = now

    local scene = get_scene()
    if not scene then
        state.graph.items = {}
        return
    end
    if not state.graph.rt then
        pcall(function()
            state.graph.rt = sdk.find_type_definition("app.Spawn.ItemSpawnInfo"):get_runtime_type()
        end)
    end
    if not state.graph.rt then
        return
    end

    local items = {}
    pcall(function()
        local comps = scene:call("findComponents(System.Type)", state.graph.rt)
        local n = math.min(comps and comps:call("get_Count") or 0, 1000)
        for i = 0, n - 1 do
            pcall(function()
                local s = comps:call("get_Item", i)
                if s:get_field("ForMercenaries") then return end
                local inst = s:get_field("IsSpawned") and s:get_field("SpawnInstance") or nil
                if not inst or not inst:call("get_Draw") then return end
                local pos = inst:call("get_Transform"):call("get_Position")
                items[#items + 1] = {
                    guid = tostring(s:call("get_myGUID"):call("ToString()")),
                    name = state.graph_item_name(s, inst),
                    x = pos.x, y = pos.y, z = pos.z,
                }
            end)
        end
    end)
    state.graph.items = items
end

state.graph_pick = function()
    local cam_pos, cam_fwd = get_camera_position_and_forward()
    if not cam_pos or not cam_fwd then
        return nil
    end

    local best, best_ratio = nil, nil
    for _, item in ipairs(state.graph.items) do
        local dx, dy, dz = item.x - cam_pos.x, item.y + 0.1 - cam_pos.y, item.z - cam_pos.z
        local t = dx * cam_fwd.x + dy * cam_fwd.y + dz * cam_fwd.z
        if t > 0.3 and t < 10.0 then
            local perp = math.sqrt(math.max(0, dx * dx + dy * dy + dz * dz - t * t))
            if perp <= math.max(0.3, t * 0.14) then
                local ratio = perp / t
                if not best_ratio or ratio < best_ratio then
                    best, best_ratio = item, ratio
                end
            end
        end
    end
    return best
end

state.graph_process = function()
    if not cfg.graphing_item_capture then
        state.graph.target = nil
        return
    end
    if state.graph.nodes == nil then
        pcall(state.graph_load_nodes)
    end
    pcall(state.graph_scan)
    state.graph.target = state.graph_pick()

    local text_focused = state.capture and state.capture.text_active_frames > 0
    if key_just_pressed("graph_copy_guid", 0x4B) and state.graph.target and not text_focused then
        local t = state.graph.target
        if copy_to_clipboard(t.guid) then
            show_status_message(string.format("Copied %s (%s)", t.name, t.guid))
        else
            show_status_message("Clipboard unavailable")
        end
    end
end

state.graph_draw = function()
    if not cfg.graphing_item_capture or not d2d then
        return
    end

    local screen = get_window_size()
    local target = state.graph.target
    if screen and screen.w and screen.h then
        local dot = target and 0xFF44DDFF or 0xFFFFFFFF
        local cx, cy = screen.w / 2, screen.h / 2
        pcall(d2d.fill_rect, cx - 4, cy - 4, 8, 8, 0xAA000000)
        pcall(d2d.fill_rect, cx - 2, cy - 2, 4, 4, dot)
    end
    if not target then
        return
    end

    local cam_pos, cam_fwd = get_camera_position_and_forward()
    local col = 0xFF44DDFF
    local radius, segs = 0.25, 24
    local cy = target.y + 0.1
    local prev = { {}, {}, {} }
    for i = 0, segs do
        local a = (i / segs) * math.pi * 2
        local c, s = math.cos(a) * radius, math.sin(a) * radius
        local pts = {
            Vector3f.new(target.x + c, cy + s, target.z),
            Vector3f.new(target.x, cy + c, target.z + s),
            Vector3f.new(target.x + c, cy, target.z + s),
        }
        for k = 1, 3 do
            local sp = is_in_front_of_camera(pts[k], cam_pos, cam_fwd) and world_to_screen(pts[k]) or nil
            local p = prev[k]
            if sp and p.x then
                pcall(d2d.line, p.x, p.y, sp.x, sp.y, 1.5, col)
            end
            prev[k] = sp or {}
        end
    end

    local size = get_window_size()
    if not size or not size.w or not size.h then
        return
    end
    local name_font = get_overlay_font(18, true)
    local sub_font = get_esp_font_sm()
    if not name_font or not sub_font then
        return
    end
    local sub_text = target.guid .. "   [K] copy guid"
    local node_text, node_col = state.graph_node_text(target.guid)
    local w, h = math.max(#target.name, #sub_text, #node_text) * 11 + 40, 86
    local x, y = (size.w - w) / 2, size.h - h - 90
    pcall(d2d.fill_rect, x, y, w, h, 0xCC000000)
    pcall(d2d.fill_rect, x, y, 4, h, col)
    pcall(d2d.text, name_font, target.name, x + 14, y + 7, 0xFFFFFFFF)
    pcall(d2d.text, sub_font, node_text, x + 14, y + 36, node_col)
    pcall(d2d.text, sub_font, sub_text, x + 14, y + 60, 0xFFAAAAAA)
end

state.dev_tab_graphing = function()
    imgui.text_colored("-- ITEM GUIDS --", 0xFF66DDFF)
    local changed, value = imgui.checkbox("Item Guid Capture##bio_graph_capture", cfg.graphing_item_capture)
    if changed then
        cfg.graphing_item_capture = value
        state.graph.last_scan = 0
        state.graph.nodes = nil
        cfg_save()
    end
    imgui.text_colored(
        "Look at a placed item: a sphere marks it and the bottom-middle HUD shows its name, key graph node and items.csv Guid. "
        .. "Press K to copy the Guid. Nothing shows when no item is under the crosshair.",
        0xFFAAAAAA)
    if cfg.graphing_item_capture then
        local t = state.graph.target
        imgui.text(string.format("Cached pickups: %d", #state.graph.items))
        imgui.text(state.graph.nodes
            and string.format("Graph nodes: %d Items tab rows from biorand_graph_nodes.json", state.graph.nodes_count)
            or "Graph nodes: reframework/data/biorand_graph_nodes.json not found")
        if imgui.button("Reload graph nodes##bio_graph_reload") then
            pcall(state.graph_load_nodes)
        end
        imgui.text(t and string.format("Looking at: %s (%s)", t.name, t.guid) or "Looking at: nothing")
        if t then
            imgui.text((state.graph_node_text(t.guid)))
        end
    end
end


-- == Single tabbed dev window ==

state.dev_capture_settings = function()
    local capture_changed, capture_value = imgui.checkbox("Show captured placement points (world map)",
        cfg.show_spawn_capture_overlay)
    if capture_changed then
        cfg.show_spawn_capture_overlay = capture_value
        cfg_save()
    end
    if IS_RE8 then
        imgui.text_colored(
            "BioRand enemy-placement capture: amber diamond = spawn position, magenta cross = trigger zone centre.",
            0xFFAAAAAA)

        if state.capture.rebinding then
            imgui.text_colored("Press any key... (Esc cancels)", 0xFFFFCC55)
            local pressed = nil
            pcall(function() pressed = reframework:get_first_key_down() end)
            if pressed then
                state.capture.rebinding = false
                if pressed ~= 0x1B then
                    cfg.spawn_capture_key = pressed
                    cfg_save()
                    show_status_message(string.format("Capture key set to VK 0x%02X", pressed))
                end
            end
        elseif imgui.button(string.format("Rebind capture key (VK 0x%02X)##bio_cap_rebind",
                cfg.spawn_capture_key or 0x42)) then
            state.capture.rebinding = true
        end

        local autosave_changed, autosave_value = imgui.checkbox(
            "Capture key writes the CSV row immediately##bio_cap_autosave", cfg.spawn_capture_autosave)
        if autosave_changed then
            cfg.spawn_capture_autosave = autosave_value
            cfg_save()
        end

        if state.capture.rebinding_deselect then
            imgui.text_colored("Press any key... (Esc cancels)", 0xFFFFCC55)
            local pressed = nil
            pcall(function() pressed = reframework:get_first_key_down() end)
            if pressed then
                state.capture.rebinding_deselect = false
                if pressed ~= 0x1B then
                    cfg.spawn_capture_deselect_trigger_key = pressed
                    cfg_save()
                    show_status_message(string.format("Deselect-trigger key set to VK 0x%02X", pressed))
                end
            end
        elseif imgui.button(string.format("Rebind deselect-trigger key (VK 0x%02X)##bio_cap_rebind_desel",
                cfg.spawn_capture_deselect_trigger_key or 0x60)) then
            state.capture.rebinding_deselect = true
        end

        if cfg.spawn_capture_autosave then
            imgui.text_colored(
                "Capture key = stand where the enemy goes, press it, row is written. Shift + capture key first = attach a trigger zone to the next row; the trigger stays memorized across any number of saves until deselected. Ignored while an ImGui text box has focus.",
                0xFFAAAAAA)
        else
            imgui.text_colored(
                "Capture key = spawn position. Shift + capture key = trigger position - it stays memorized across spawn captures. "
                .. string.format("Deselect trigger: VK 0x%02X (or the button in the Capture tab). Then press Save row.",
                    cfg.spawn_capture_deselect_trigger_key or 0x60),
                0xFFAAAAAA)
        end

        if cfg.show_spawn_capture_overlay then
            local cap_range_changed, cap_range_value = imgui.slider_float(
                "Capture Marker Range##bio_cap_range", cfg.spawn_capture_range, 5.0, 300.0, "%.1fm")
            if cap_range_changed then
                cfg.spawn_capture_range = cap_range_value
                cfg_save()
            end
        end

        imgui.spacing()
        imgui.text_colored(
            "Waypoints (saved rows): with this tab open, ',' / '.' cycle the selected saved row "
            .. "and Enter warps you to it - same keys the Objects tab uses to cycle/copy, just "
            .. "retargeted while Capture is the active tab.",
            0xFFAAAAAA)
    else
        imgui.text_colored("RE8 only - enemy placements are an RE8 BioRand feature.", 0xFFAAAAAA)
    end
end

state.dev_tabs = {
    { id = "capture",   label = "Capture",   re8_only = true },
    { id = "overlays",  label = "Overlays",  re8_only = false },
    { id = "objects",   label = "Objects",   re8_only = false },
    { id = "enemies",   label = "Enemies",   re8_only = false },
    { id = "positions", label = "Positions", re8_only = false },
    { id = "graphing",  label = "Graphing",  re8_only = true },
    { id = "events",    label = "Events",    re8_only = false },
}

state.dev_tab_button = function(tab)
    local active = (cfg.dev_active_tab == tab.id)
    local pushed = 0
    if active then
        for _, col in ipairs({ { 21, 0xFF3A8A2A }, { 22, 0xFF4CA838 }, { 23, 0xFF2E7020 } }) do
            if pcall(imgui.push_style_color, col[1], col[2]) then
                pushed = pushed + 1
            end
        end
    end

    if imgui.button((active and "* " or "  ") .. tab.label .. "  ##bio_tab_" .. tab.id) then
        cfg.dev_active_tab = tab.id
        cfg_save()
    end

    for _ = 1, pushed do
        pcall(imgui.pop_style_color, 1)
    end
end

state.dev_tab_overlays = function()
    imgui.text_colored("-- SCANNING --", 0xFF66DDFF)
    local changed, value = imgui.checkbox("Show object explorer", cfg.show_objects)
    if changed then
        cfg.show_objects = value
        state.force_refresh = true
        cfg_save()
    end
    if cfg.show_objects then
        if IS_RE8 then
            imgui.text_colored(
                "RE8 object browser using app.ItemGetConfigure, app.InteractDoor/app.Interact*, and via.render.Mesh.",
                0xFFAAAAAA)
        else
            imgui.text_colored(
                "RE9 object browser using app.ItemCore, app.GimmickCore, app.ItemSpawner, and via.render.Mesh.",
                0xFFAAAAAA)
        end
    end

    imgui.separator()
    imgui.text_colored("-- HUD PANELS --", 0xFF66DDFF)
    local player_status_changed, player_status_value = imgui.checkbox("Show player status overlay",
        cfg.show_player_status_overlay)
    if player_status_changed then
        cfg.show_player_status_overlay = player_status_value
        state.player_status_force_refresh = true
        cfg_save()
    end
    if cfg.show_player_status_overlay then
        if IS_RE8 then
            imgui.text_colored(
                "Top-left HUD: Player, HP, Area, Current Active Layer, Current Chapter, Position.",
                0xFFAAAAAA)
        elseif IS_ONIMUSHA then
            imgui.text_colored("Top-left HUD: Player, HP, Area, Stage, Position.", 0xFFAAAAAA)
        else
            imgui.text_colored("RE8/Onimusha only - HP/Area/Chapter chains here have no RE9 equivalent in this file.",
                0xFFAAAAAA)
        end
    end

    if IS_RE7 then
        local chapter_changed, chapter_value = imgui.checkbox("Show chapter overlay (RE7)", cfg.show_chapter_overlay)
        if chapter_changed then
            cfg.show_chapter_overlay = chapter_value
            cfg_save()
        end
        if cfg.show_chapter_overlay then
            imgui.text_colored(
                "app.GameManager: chapter name/#, area, difficulty, rank, DA points, chapter time, plus recent chapter changes.",
                0xFFAAAAAA)
        end
    end

    if IS_ONIMUSHA then
        imgui.text_colored(
            "Flow state overlay not applicable on Onimusha - no LevelFlowController/GameFlow equivalent. " ..
            "Area/Stage are shown in the player status HUD above instead.", 0xFFAAAAAA)
    end
    local levelflow_changed, levelflow_value
    if not IS_ONIMUSHA then
        levelflow_changed, levelflow_value = imgui.checkbox("Show flow state overlay", cfg.show_levelflow_overlay)
    end
    if levelflow_changed then
        cfg.show_levelflow_overlay = levelflow_value
        state.levelflow_force_refresh = true
        cfg_save()
    end
    if cfg.show_levelflow_overlay and not IS_ONIMUSHA then
        if IS_RE8 then
            imgui.text_colored(
                "Shows the active chapter and active flow-step folders (no per-flow state IDs on RE8). Enemy spawn set is a separate overlay below.",
                0xFFAAAAAA)
        elseif IS_RE7 then
            imgui.text_colored(
                "RE7: app.GameFlowFsmManager current main GameFlow (id + name), battle/event state, and the last few flow transitions.",
                0xFFAAAAAA)
        else
            imgui.text_colored(
                "Shows active scene levelflows and their current state IDs. Green rows changed within the last minute.",
                0xFFAAAAAA)
        end
    end

    local spawn_zone_changed, spawn_zone_value = imgui.checkbox("Show enemy spawn set overlay",
        cfg.show_enemy_spawn_zone_overlay)
    if spawn_zone_changed then
        cfg.show_enemy_spawn_zone_overlay = spawn_zone_value
        state.levelflow_force_refresh = true
        cfg_save()
    end
    if cfg.show_enemy_spawn_zone_overlay then
        if IS_RE8 then
            imgui.text_colored(
                "Shows active *EnemySet*/*AnimalSet* encounter-zone folders (armed spawn zones), split out from Flow State.",
                0xFFAAAAAA)
        else
            imgui.text_colored("Not applicable on RE9 - no folder-based zone concept here.", 0xFFAAAAAA)
        end
    end

    local enemy_spawn_changed, enemy_spawn_value = imgui.checkbox("Show enemy spawn overlay",
        cfg.show_enemy_spawn_overlay)
    if enemy_spawn_changed then
        cfg.show_enemy_spawn_overlay = enemy_spawn_value
        state.enemy_spawn_force_refresh = true
        cfg_save()
    end
    if cfg.show_enemy_spawn_overlay then
        if IS_RE8 then
            imgui.text_colored(
                "Shows currently-active enemies and HP (no pre-spawn/pool data - RE8 has no spawn-scheduling DB).",
                0xFFAAAAAA)
        else
            imgui.text_colored(
                "Shows nearest enemy spawn points, pool usage, recent despawns, and spawn-control flags.",
                0xFFAAAAAA)
        end
    end

    imgui.separator()
    imgui.text_colored("-- WORLD MARKERS --", 0xFF66DDFF)
    local spawn_points_changed, spawn_points_value = imgui.checkbox("Show enemy spawn points (world map)",
        cfg.show_enemy_spawn_points)
    if spawn_points_changed then
        cfg.show_enemy_spawn_points = spawn_points_value
        state.force_refresh = true
        cfg_save()
    end
    if cfg.show_enemy_spawn_points then
        if IS_RE8 then
            imgui.text_colored(
                "Draws every em####_SpawnInfo point (spawn pool gameobject) as a cylinder - green if a matching enemy is currently active there, blue if empty. Requires \"Show object explorer\" to stay enabled.",
                0xFFAAAAAA)
            local sp_range_changed, sp_range_value = imgui.slider_float("Spawn Points Range##bio_spawn_pts_range",
                cfg.enemy_spawn_points_range, 5.0, 500.0, "%.1fm")
            if sp_range_changed then
                cfg.enemy_spawn_points_range = sp_range_value
                cfg_save()
            end
        else
            imgui.text_colored("RE8 only - no em####_SpawnInfo concept on RE9.", 0xFFAAAAAA)
        end
    end


    local esp_changed, esp_value = imgui.checkbox("Show enemy ESP", cfg.show_enemy_esp)
    if esp_changed then
        cfg.show_enemy_esp = esp_value
        state.enemy_spawn_force_refresh = true
        cfg_save()
    end
    if cfg.show_enemy_esp then
        imgui.text_colored("Draws a 3D ESP overlay above enemies showing name, GUID, type, and health.", 0xFFAAAAAA)
        local range_changed, range_value = imgui.slider_float("ESP Max Distance##bio_esp_range", cfg.enemy_esp_range,
            5.0, 200.0, "%.1fm")
        if range_changed then
            cfg.enemy_esp_range = range_value
            cfg_save()
        end
    end

end

state.dev_draw_main_window = function()
    if not cfg.show_dev_window then
        return
    end

    local visible, still_open = imgui.begin_window("BioRand Dev###biorand_dev", true, 0)
    if not visible then
        imgui.end_window()
        if still_open == false then
            cfg.show_dev_window = false
            cfg_save()
        end
        return
    end

    for _, tab in ipairs(state.dev_tabs) do
        if tab.id == cfg.dev_active_tab and tab.re8_only and not IS_RE8 then
            cfg.dev_active_tab = "overlays"
        end
    end

    local first = true
    for _, tab in ipairs(state.dev_tabs) do
        if (not tab.re8_only) or IS_RE8 then
            if not first then
                imgui.same_line()
            end
            first = false
            state.dev_tab_button(tab)
        end
    end
    imgui.separator()

    local active = cfg.dev_active_tab
    if active == "capture" then
        pcall(state.dev_tab_capture)
    elseif active == "objects" then
        pcall(state.dev_tab_objects)
    elseif active == "enemies" then
        pcall(state.dev_tab_enemies)
    elseif active == "positions" then
        pcall(state.dev_tab_positions)
    elseif active == "graphing" then
        pcall(state.dev_tab_graphing)
    elseif active == "events" then
        pcall(state.dev_tab_events)
    else
        pcall(state.dev_tab_overlays)
    end

    imgui.end_window()
    if still_open == false then
        cfg.show_dev_window = false
        cfg_save()
    end
end

re.on_draw_ui(function()
    if imgui.collapsing_header("BioRand") then
        local show_changed, show_value = imgui.checkbox("Show BioRand Dev window", cfg.show_dev_window)
        if show_changed then
            cfg.show_dev_window = show_value
            cfg_save()
        end
        imgui.text_colored("Everything lives in that one window now - Capture, Overlays, Objects, Enemies.",
            0xFFAAAAAA)
    end

    pcall(state.dev_draw_main_window)
    pcall(state.draw_enemy_spawn_overlay_window)
end)

state.draw_all_overlays = function()
    if IS_RE7 then
        if not state.re7_in_play() then return end
        pcall(state.re7_stack_reset)
    end
    pcall(state.draw_player_status_overlay)
    pcall(draw_levelflow_overlay)
    pcall(draw_enemy_spawn_zone_overlay)
    pcall(state.draw_chapter_overlay_re7)
    pcall(draw_selected_status_overlay)
    pcall(draw_key_shortcuts_overlay)
    pcall(draw_status_message_overlay)
    pcall(draw_enemy_esp)
    pcall(draw_object_overlay)
    pcall(draw_enemy_spawn_points_overlay)
    pcall(state.capture_draw_markers)
    pcall(state.graph_draw)
end

if d2d then
    d2d.register(function() end, function()
        BIORAND_D2D_CONFIRMED = true
        pcall(state.draw_all_overlays)
    end)
end

re.on_script_reset(function()
    pcall(state.evlog.reset)
    state.items = {}
    state.levelflows = {}
    state.levelflow_state_history = {}
    state.selected = nil
    state.selected_key = nil
    state.deferred = {}
    state.spawned_objects = {}
    state.pinned_addresses = {}
    state.levelflow_last_scan = 0
    state.levelflow_force_refresh = true
    state.levelflow_scene_address = 0
    state.enemy_spawn_entries = {}
    state.enemy_spawn_standalone = {}
    state.enemy_spawn_metrics = nil
    state.enemy_spawn_recent_despawns = {}
    state.enemy_spawn_active_by_guid = {}
    state.enemy_spawn_last_scan = 0
    state.enemy_spawn_force_refresh = true
    state.enemy_spawn_scene_address = 0
    state.enemy_spawn_summary_log = nil
    state.enemy_spawn_profile = {}
    pcall(state.capture_store_save)
    state.last_spawned_address = nil
    state.player_status = nil
    state.player_status_last_scan = 0
    state.player_status_force_refresh = true
    state.player_status_area_text = nil
    state.walk_active = false
    state.walk_stack = nil
    state.walk_seen_transforms = nil
    state.walk_seen_objects = nil
    state.walk_items = nil
    state.walk_observer_position = nil
    state.walk_walked = 0
    overlay_font_regular = nil
    overlay_font_bold = nil
    esp_font_main = nil
    esp_font_sm = nil
    component_cache = {}
end)

cfg_load()
if state.cfg_needs_save then
    state.cfg_needs_save = nil
    cfg_save()
end
log_info("Loaded for " .. tostring(GAME) .. ".")

