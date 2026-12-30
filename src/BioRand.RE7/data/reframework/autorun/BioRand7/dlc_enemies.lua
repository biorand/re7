local DlcEnemies = {}
DlcEnemies.__index = DlcEnemies

local CHECK_INTERVAL_SECONDS = 2
local SIGHT_HEIGHT = 1.0
local RUSH = "app.CH8Em4400.Action.CH8Rush"
local RUSH_REFUSED = {}
local END_OF_ZOE_BOARD = "app.AI.CH9AIWorldBlackBoard"
local JOE_STATUS = "app.CH9PlayerStatus"
local ALLIGATOR = "app.CH9Em7500ActionController"
local ALLIGATOR_THINK = "app.CH9Em7500Think"
local LITTLE_CRAWLER = "app.CH8Em4450ActionController"
local LITTLE_CRAWLER_GRAB = "app.CH8Em4450.Action.CH8Grapple"
local LITTLE_CRAWLER_LEAP_ATTACK = 2
local EGG_SACS = { Em4460 = true, Em4470 = true }
local COMPONENT_OWNER = 0x10
local HOSTS = {
    "app.CH8GameRankManager",
    "app.AI.CH8AIWorldBlackBoard",
    "app.CH8BattleRankManager",
    END_OF_ZOE_BOARD,
}

function DlcEnemies.new(context)
    return setmetatable({ context = context, present = {}, next_check = 0, hatched_sacs = {} }, DlcEnemies)
end

function DlcEnemies:enabled()
    local config = self.context.config
    return config:get("dlc-campaign-enemies", false) and not config:get("base-game-only", true)
end

function DlcEnemies:campaign_owns_rank()
    return self.context.game:singleton("app.CH8GameManager") == nil
end

function DlcEnemies:campaign_rank()
    local manager = self.context.game:singleton("app.GameManager")
    return manager and manager:call("getGameRank") or 0
end

function DlcEnemies:campaign_rank_parameter()
    local manager = self.context.game:singleton("app.BattleRankManager")
    return manager and manager:call("get_rankParameter")
end

function DlcEnemies:is_wall_between(from, to)
    local game = self.context.game
    local collision = game:singleton("app.Collision.CollisionSystem")
    local layer = game:static_field("app.Collision.CollisionSystem.Layer", "TerrainCheck")
    local mask = game:static_field("app.Collision.CollisionSystem.MaskTerrain", "TbEmHit")
    local query = sdk.create_instance("via.physics.CastRayQuery")
    local result = sdk.create_instance("via.physics.CastRayResult")
    query:call("clearOptions")
    query:call("enableNearSort")
    query:call("enableOneHitBreak")
    query:call("disableInsideHits")
    query:call("set_FilterInfo", collision:call("createFilterInfo(System.UInt32, System.UInt32)", layer, mask))
    query:call("setRay(via.vec3, via.vec3)",
        Vector3f.new(from.x, from.y + SIGHT_HEIGHT, from.z), Vector3f.new(to.x, to.y + SIGHT_HEIGHT, to.z))
    result:call("clear")
    game:method("via.physics.System", "castRay(via.physics.CastRayQuery, via.physics.CastRayResult)")
        :call(nil, query, result)
    return result:call("get_NumContactPoints") > 0
end

function DlcEnemies:can_rush(action)
    local player = self.context.game:player()
    if player == nil then return true end
    local ok, blocked = pcall(function()
        local owner = action:call("get_myActionController"):call("get_GameObject")
        return self:is_wall_between(
            owner:call("get_Transform"):call("get_Position"), player:call("get_Transform"):call("get_Position"))
    end)
    return not ok or not blocked
end

function DlcEnemies:install_hooks()
    if self.hooks_installed or not self:enabled() then return end
    self.hooks_installed = true
    local game = self.context.game
    local function skip_in_campaign()
        if self:enabled() and self:campaign_owns_rank() then return sdk.PreHookResult.SKIP_ORIGINAL end
    end
    game:hook("app.CH8GameRankManager", "getGameRank()", skip_in_campaign, function(ret)
        if not (self:enabled() and self:campaign_owns_rank()) then return ret end
        return sdk.to_ptr(self:campaign_rank())
    end)
    game:hook("app.CH8BattleRankManager", "get_rankParameter()", skip_in_campaign, function(ret)
        if not (self:enabled() and self:campaign_owns_rank()) then return ret end
        local parameter = self:campaign_rank_parameter()
        return parameter and sdk.to_ptr(parameter) or ret
    end)
    game:hook("app.CH8Em4400.Action.CH8Kneel", "request(app.ActionCode)", skip_in_campaign, function(ret)
        if not (self:enabled() and self:campaign_owns_rank()) then return ret end
        return sdk.to_ptr(0)
    end)
    game:hook(RUSH, "request(app.ActionCode)", function(args)
        if not (self:enabled() and self:campaign_owns_rank()) then return end
        if self:can_rush(game:object(args[2])) then return end
        thread.get_hook_storage()[RUSH_REFUSED] = true
        return sdk.PreHookResult.SKIP_ORIGINAL
    end, function(ret)
        local storage = thread.get_hook_storage()
        if not storage[RUSH_REFUSED] then return ret end
        storage[RUSH_REFUSED] = nil
        return sdk.to_ptr(0)
    end)
    game:hook(ALLIGATOR, "setSpawnInfo(app.EnemySpawnInfo, app.EnemySpawnInfoOptionBase)", function(args)
        if not (self:enabled() and self:campaign_owns_rank()) then return end
        self:float_alligator(game:object(args[3]))
        self:let_alligator_hunt_on_land(game:object(args[2]))
    end)
    game:hook(LITTLE_CRAWLER, "setSpawnInfo(app.EnemySpawnInfo, app.EnemySpawnInfoOptionBase)", function(args)
        if not (self:enabled() and self:campaign_owns_rank()) then return end
        self:remember_hatched_sac(game:object(args[3]))
    end)
    game:hook(LITTLE_CRAWLER, "doUpdate()", function(args)
        if not (self:enabled() and self:campaign_owns_rank()) then return end
        self:arm_crawler_leap(game:object(args[2]))
    end)
    game:hook(LITTLE_CRAWLER_GRAB, "request(app.ActionCode)", function(args)
        if not (self:enabled() and self:campaign_owns_rank()) then return end
        self:burst_crawler(game:object(args[2]):call("get_myActionController"))
        return sdk.PreHookResult.SKIP_ORIGINAL
    end, function(ret)
        if not (self:enabled() and self:campaign_owns_rank()) then return ret end
        return sdk.to_ptr(0)
    end)
end

function DlcEnemies:arm_crawler_leap(crawler)
    local battle = crawler:get_field("battleCondition")
    if battle == nil or not battle:get_field("isAirAttackCollision") then return end
    battle:set_field("isAirAttackCollision", false)
    self.context.game:component(crawler:call("get_GameObject"), "app.Collision.HitController")
        :call("addManualRequest", LITTLE_CRAWLER_LEAP_ATTACK)
end

function DlcEnemies:burst_crawler(crawler)
    crawler:call("clearAttackToGrapple")
    crawler:call("explosionSelf", true)
end

function DlcEnemies:remember_hatched_sac(spawn_info)
    local parent = spawn_info and spawn_info:call("get_GameObject"):call("get_Transform"):call("get_Parent")
    local sac = parent and self.context.game:component(parent:call("get_GameObject"), "app.EnemySpawnInfo")
    if sac == nil or not EGG_SACS[sac:get_field("UnitAlias")] then return end
    self.hatched_sacs[#self.hatched_sacs + 1] = sac:add_ref()
end

function DlcEnemies:clear_hatched_sacs()
    if #self.hatched_sacs == 0 then return end
    local sacs = self.hatched_sacs
    self.hatched_sacs = {}
    local generator = self.context.game:singleton("app.EnemyGeneratorManager")
    if generator == nil then return end
    for _, sac in ipairs(sacs) do
        if sac:get_field("EnemyInstance") ~= nil then generator:call("requestKill(app.EnemySpawnInfo)", sac) end
    end
end

function DlcEnemies:float_alligator(spawn_info)
    local board = self.context.game:singleton(END_OF_ZOE_BOARD)
    if board == nil or spawn_info == nil then return end
    local floor = spawn_info:call("get_GameObject"):call("get_Transform"):call("get_Position").y
    board:set_field("WaterHeight", floor - self.context.game:static_field(ALLIGATOR, "SpawnOffsetYFromWaterSurface"))
end

function DlcEnemies:let_alligator_hunt_on_land(alligator)
    local wading = self:wading_status()
    if wading == nil then return end
    local think = alligator:call("get_GameObject"):call("getComponent(System.Type)", sdk.typeof(ALLIGATOR_THINK))
    think:set_field("<PlayerStatus>k__BackingField", wading)
end

function DlcEnemies:wading_status()
    if self.wading ~= nil then return self.wading end
    local board = self.context.game:singleton(END_OF_ZOE_BOARD)
    if board == nil then return nil end
    local movement = sdk.create_instance("app.PlayerMovement"):add_ref()
    movement:write_qword(COMPONENT_OWNER, board:read_qword(COMPONENT_OWNER))
    movement:set_field("<isInWaterArea>k__BackingField", true)
    self.wading = sdk.create_instance("app.PlayerStatus"):add_ref()
    self.wading:set_field("PlayerMovement", movement)
    return self.wading
end

function DlcEnemies:install()
    self:install_hooks()
end

function DlcEnemies:reset()
    self.present = {}
    self.next_check = 0
    self.hatched_sacs = {}
end

function DlcEnemies:check_hosts()
    local game, log = self.context.game, self.context.log
    for _, host in ipairs(HOSTS) do
        local present = game:singleton(host) ~= nil
        if self.present[host] ~= present then
            self.present[host] = present
            if present then
                log:info(("dlc_enemies: %s is ready"):format(host))
            else
                log:warn(("dlc_enemies: %s is missing, DLC enemies will not act"):format(host))
            end
        end
    end
end

function DlcEnemies:supply_joe_status()
    if not self:campaign_owns_rank() then return end
    local board = self.context.game:singleton(END_OF_ZOE_BOARD)
    if board == nil or board:get_field("LastestPlayer") == nil then return end
    if board:get_field("LastestPlayerStatus") ~= nil then return end
    if self.joe_status == nil then self.joe_status = sdk.create_instance(JOE_STATUS):add_ref() end
    board:set_field("LastestPlayerStatus", self.joe_status)
end

function DlcEnemies:update()
    if not self:enabled() then return end
    self:install_hooks()
    self:supply_joe_status()
    self:clear_hatched_sacs()
    local now = os.clock()
    if now < self.next_check then return end
    self.next_check = now + CHECK_INTERVAL_SECONDS
    if self.context.game:player() == nil then return end
    self:check_hosts()
end

return DlcEnemies
