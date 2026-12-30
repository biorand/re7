local Context = require("BioRand7/context")
local Crafting = require("BioRand7/crafting")
local CutsceneSkip = require("BioRand7/cutscene_skip")
local DlcContent = require("BioRand7/dlc_content")
local DlcEnemies = require("BioRand7/dlc_enemies")
local DlcWeapons = require("BioRand7/dlc_weapons")
local Em3300Explosions = require("BioRand7/em3300_explosions")
local Em8000KneeDown = require("BioRand7/em8000_knee_down")
local EnemyDrops = require("BioRand7/enemy_drops")
local Inventory = require("BioRand7/inventory")
local InventoryPause = require("BioRand7/inventory_pause")
local MadhouseSaves = require("BioRand7/madhouse_saves")
local MiaOpeningDamage = require("BioRand7/mia_opening_damage")
local RandomEvents = require("BioRand7/random_events")
local ReloadSpeed = require("BioRand7/reload_speed")
local StaticMia = require("BioRand7/static_mia")
local TitlePrompt = require("BioRand7/title_prompt")
local SpawnGroups = require("BioRand7/spawn_groups")
local UI = require("BioRand7/ui")

local context = Context.new()

context:add("dlc_content", DlcContent.new(context))
context:add("inventory", Inventory.new(context))
context:add("dlc_weapons", DlcWeapons.new(context))
context:add("inventory_pause", InventoryPause.new(context))
context:add("cutscene_skip", CutsceneSkip.new(context))
context:add("title_prompt", TitlePrompt.new(context))
context:add("crafting", Crafting.new(context))
context:add("madhouse_saves", MadhouseSaves.new(context))
context:add("mia_opening_damage", MiaOpeningDamage.new(context))
context:add("reload_speed", ReloadSpeed.new(context))
context:add("em8000_knee_down", Em8000KneeDown.new(context))
context:add("static_mia", StaticMia.new(context))
context:add("enemy_drops", EnemyDrops.new(context))
context:add("em3300_explosions", Em3300Explosions.new(context))
context:add("random_events", RandomEvents.new(context))
context:add("spawn_groups", SpawnGroups.new(context))
context:add("dlc_enemies", DlcEnemies.new(context))
context:add("ui", UI.new(context))
context:guard("context", "session hooks", context.install_session_hooks, context)

local runtime_errors = {}

local function update_feature(name)
    if not context:usable(name) then return end
    local feature = context.features[name]
    local ok, error_message = xpcall(feature.update, debug.traceback, feature)
    if ok then
        runtime_errors[name] = nil
    elseif runtime_errors[name] ~= error_message then
        runtime_errors[name] = error_message
        context.log:error(("%s update failed: %s"):format(name, error_message))
    end
end

re.on_application_entry("UpdateBehavior", function()
    update_feature("dlc_weapons")
    update_feature("inventory_pause")
    update_feature("cutscene_skip")
    update_feature("enemy_drops")
    update_feature("em3300_explosions")
    update_feature("random_events")
    update_feature("spawn_groups")
    update_feature("dlc_enemies")
end)

re.on_script_reset(function()
    context:reset()
end)

context.log:info(("Loaded with %d configuration entries"):format(#context.config:entries()))
