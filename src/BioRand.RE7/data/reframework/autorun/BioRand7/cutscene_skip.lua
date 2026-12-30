local CutsceneSkip = {}
CutsceneSkip.__index = CutsceneSkip

local FAST_FORWARD_SPEED = 32.0
local FAST_FORWARD_MAX_DELTA = 16.0
local NORMAL_SPEED = 1.0
local PLAYING = 6
local MOVE_INTERPOLATION_END = 4
local EVENT_MOTION_LAYER = 0
local MOVIE_PLAYING = 2
local TITLE_MOVIE = 1
local EVENT_ACTOR = "app.GameEventActionController"
local SHARED_STATE = "BIORAND_CUTSCENE_SKIP"
local FIRST_CHAPTER = 1
local PROLOGUE_FLAG = "c01_Main"
local PROLOGUE_IN_CAR = 25
local LEFT_CAR_FLAG = "c01_Main_GetDown_Car"

function CutsceneSkip.new(context)
    return setmetatable({
        context = context,
        fast_forwarding = false,
        speed_before = NORMAL_SPEED,
        max_delta_before = nil,
        hooked = false,
    }, CutsceneSkip)
end

function CutsceneSkip:enabled()
    return self.context.config:get("skip-cutscenes", false)
end

function CutsceneSkip:event_is_running()
    local game = self.context.game
    local events = game:static_field("app.GameManager", "_GameEventMan")
    if events == nil then return false end
    local _, running = game:list_storage(events:get_field("RunningEventControllers"))
    return running > 0
end

function CutsceneSkip:game_is_paused()
    local manager = self.context.game:singleton("app.GameManager")
    return manager == nil or manager:get_field("CurrentPause") ~= 0
end

function CutsceneSkip:cutscene_motion(actor)
    if actor == nil or actor:get_field("Process") ~= PLAYING then return nil end
    local motion = actor:get_field("Motion")
    if motion == nil then return nil end
    local layer = motion:call("getLayer(System.UInt32)", EVENT_MOTION_LAYER)
    if layer == nil or layer:call("get_Loop") then return nil end
    return layer
end

function CutsceneSkip:player_is_watching()
    local game = self.context.game
    return self:cutscene_motion(game:component(game:player(), EVENT_ACTOR)) ~= nil
end

function CutsceneSkip:should_skip()
    return self:event_is_running() and not self:game_is_paused() and self:player_is_watching()
end

function CutsceneSkip:flag(name)
    local flags = self.context.game:method("via.userdata.GlobalUserData", "get_VariablesHub"):call(nil)
    local variable = flags ~= nil and flags:call("findVariable(System.String)", name) or nil
    return variable ~= nil and variable:call("get_CastS32") or nil
end

function CutsceneSkip:player_is_leaving_car()
    local game = self.context.game
    if game:chapter() ~= FIRST_CHAPTER or self:game_is_paused() then return false end
    local actor = game:component(game:player(), EVENT_ACTOR)
    if actor == nil then return false end
    local process = actor:get_field("Process")
    if process < MOVE_INTERPOLATION_END or process > PLAYING then return false end
    return self:flag(PROLOGUE_FLAG) == PROLOGUE_IN_CAR and self:flag(LEFT_CAR_FLAG) == 0
end

function CutsceneSkip:event_actors()
    local scene = self.context.game:method("via.SceneManager", "get_CurrentScene()"):call(nil)
    if scene == nil then return nil end
    self.actor_type = self.actor_type or sdk.typeof(EVENT_ACTOR)
    return scene:call("findComponents(System.Type)", self.actor_type)
end

function CutsceneSkip:end_cutscene_motions()
    local actors = self:event_actors()
    if actors == nil then return end
    for index = 0, actors:get_size() - 1 do
        local layer = self:cutscene_motion(actors:get_element(index))
        if layer ~= nil then
            local last_frame = layer:call("get_EndFrame")
            if layer:call("get_Frame") < last_frame then layer:call("set_Frame", last_frame) end
        end
    end
end

function CutsceneSkip:publish(skipping)
    rawset(_G, SHARED_STATE, self:enabled() and { owner = "seed", skipping = skipping } or nil)
end

function CutsceneSkip:hold_fast_forward()
    local game = self.context.game
    local speed = game:method("via.Application", "get_GlobalSpeed"):call(nil)
    local max_delta = game:method("via.Application", "get_MaxDeltaTime"):call(nil)
    if not self.fast_forwarding then
        self.speed_before = speed
        self.max_delta_before = max_delta
        self.fast_forwarding = true
        self:publish(true)
    end
    if max_delta ~= FAST_FORWARD_MAX_DELTA then
        game:method("via.Application", "set_MaxDeltaTime"):call(nil, FAST_FORWARD_MAX_DELTA)
    end
    if speed ~= FAST_FORWARD_SPEED then
        game:method("via.Application", "set_GlobalSpeed"):call(nil, FAST_FORWARD_SPEED)
    end
end

function CutsceneSkip:release_fast_forward()
    if not self.fast_forwarding then return end
    self.fast_forwarding = false
    self:publish(false)
    local game = self.context.game
    if game:method("via.Application", "get_GlobalSpeed"):call(nil) == FAST_FORWARD_SPEED then
        game:method("via.Application", "set_GlobalSpeed"):call(nil, self.speed_before)
    end
    if game:method("via.Application", "get_MaxDeltaTime"):call(nil) == FAST_FORWARD_MAX_DELTA then
        game:method("via.Application", "set_MaxDeltaTime"):call(nil, self.max_delta_before)
    end
end

function CutsceneSkip:update()
    if not self:enabled() then
        self:release_fast_forward()
        return
    end
    if self:player_is_leaving_car() then
        self:hold_fast_forward()
    elseif self:should_skip() then
        self:hold_fast_forward()
        self:end_cutscene_motions()
    else
        self:release_fast_forward()
    end
end

function CutsceneSkip:skip_movie(video)
    if video == nil or not self:enabled() then return end
    if not video:get_field("IsCutinCancel") or video:get_field("VideoType") == TITLE_MOVIE then return end
    if video:get_field("IsMovieCancel") or video:call("getMovieState") ~= MOVIE_PLAYING then return end
    video:set_field("IsMovieCancel", true)
end

function CutsceneSkip:reset()
    self:release_fast_forward()
end

function CutsceneSkip:install()
    self:publish(self.fast_forwarding)
    if self.hooked or not self:enabled() then return end
    self.hooked = true
    local game = self.context.game
    game:hook("app.VideoControl", "update", function(args)
        self:skip_movie(game:object(args[2]))
    end)
end

function CutsceneSkip:on_config_changed()
    if not self:enabled() then self:reset() end
    self:install()
end

return CutsceneSkip
