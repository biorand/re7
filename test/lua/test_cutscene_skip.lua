return function()
    local CutsceneSkip = require("BioRand7/cutscene_skip")
    local Context = require("BioRand7/context")
    local FAST, FAST_MAX_DELTA, PLAYING, INTERPOLATING = 32.0, 16.0, 6, 3

    local enabled = false
    local speed, speed_writes, reads = 1.0, 0, 0
    local max_delta = 4.0
    local scene_actors = {}
    local actor_type = {}
    sdk = { typeof = function(name)
        assert(name == "app.GameEventActionController")
        return actor_type
    end }
    local running_events, pause_mask = 0, 0
    local event_manager, game_manager, player, player_controller

    local function controller(loops, process)
        local layer = { loops = loops, frame = 10.0, end_frame = 500.0, call = function(self, signature, value)
            reads = reads + 1
            if signature == "get_Loop" then return self.loops end
            if signature == "get_Frame" then return self.frame end
            if signature == "get_EndFrame" then return self.end_frame end
            assert(signature == "set_Frame", signature)
            self.frame = value
        end }
        local motion = { call = function(_, signature, index)
            assert(signature == "getLayer(System.UInt32)" and index == 0)
            return layer
        end }
        local fields = { Process = process or PLAYING, Motion = motion }
        return { layer = layer, fields = fields, get_field = function(_, name)
            assert(name == "Process" or name == "Motion", name)
            return fields[name]
        end }
    end

    local running_list = {}
    local hooks = {}
    local chapter, flags = 3, {}
    local game = {
        static_field = function(_, type_name, name)
            reads = reads + 1
            assert(type_name == "app.GameManager" and name == "_GameEventMan")
            return event_manager
        end,
        list_storage = function(_, collection)
            assert(collection == running_list)
            return nil, running_events
        end,
        singleton = function(_, name)
            reads = reads + 1
            assert(name == "app.GameManager")
            return game_manager
        end,
        player = function()
            reads = reads + 1
            return player
        end,
        component = function(_, object, type_name)
            assert(type_name == "app.GameEventActionController")
            if object == nil then return nil end
            return player_controller
        end,
        chapter = function() return chapter end,
        method = function(_, type_name, signature)
            if type_name == "via.userdata.GlobalUserData" then
                assert(signature == "get_VariablesHub")
                return { call = function(_, receiver)
                    assert(receiver == nil, "VariablesHub is static")
                    return { call = function(_, find, name)
                        assert(find == "findVariable(System.String)")
                        if flags[name] == nil then return nil end
                        return { call = function(_, cast)
                            assert(cast == "get_CastS32")
                            return flags[name]
                        end }
                    end }
                end }
            end
            if type_name == "via.SceneManager" then
                assert(signature == "get_CurrentScene()")
                return { call = function(_, receiver)
                    assert(receiver == nil)
                    reads = reads + 1
                    return { call = function(_, find, wanted)
                        assert(find == "findComponents(System.Type)" and wanted == actor_type)
                        return {
                            get_size = function() return #scene_actors end,
                            get_element = function(_, index) return scene_actors[index + 1] end,
                        }
                    end }
                end }
            end
            assert(type_name == "via.Application")
            if signature == "get_MaxDeltaTime" then
                return { call = function(_, receiver)
                    assert(receiver == nil, "MaxDeltaTime is static")
                    reads = reads + 1
                    return max_delta
                end }
            end
            if signature == "set_MaxDeltaTime" then
                return { call = function(_, receiver, value)
                    assert(receiver == nil, "MaxDeltaTime is static")
                    max_delta = value
                end }
            end
            if signature == "get_GlobalSpeed" then
                return { call = function(_, receiver)
                    assert(receiver == nil, "GlobalSpeed is static")
                    reads = reads + 1
                    return speed
                end }
            end
            assert(signature == "set_GlobalSpeed")
            return { call = function(_, receiver, value)
                assert(receiver == nil, "GlobalSpeed is static")
                speed_writes = speed_writes + 1
                speed = value
            end }
        end,
        object = function(_, pointer) return pointer end,
        hook = function(_, name, signature, before)
            if name == "app.VideoControl" then
                assert(signature == "update")
                hooks.movie = before
                return
            end
            assert(name == "app.SaveDataManager", name)
            hooks[signature] = before
        end,
    }
    local config = { get = function(_, key, default)
        assert(key == "skip-cutscenes" and default == false)
        if enabled == nil then return default end
        return enabled
    end }
    local context = setmetatable({ game = game, config = config, features = {} }, Context)
    local feature = CutsceneSkip.new(context)
    context.features.cutscene_skip = feature
    context:install_session_hooks()
    feature:install()

    local function start_event(loops, process)
        running_events = 1
        player_controller = controller(loops or false, process)
        scene_actors = { player_controller }
        feature:update()
    end

    local function end_event()
        running_events = 0
        player_controller.fields.Process = 0
        feature:update()
    end

    event_manager = { get_field = function(_, name)
        assert(name == "RunningEventControllers")
        return running_list
    end }
    game_manager = { get_field = function(_, name)
        assert(name == "CurrentPause")
        return pause_mask
    end }
    player = {}
    start_event()
    for _ = 1, 60 do feature:update() end
    assert(reads == 0 and speed_writes == 0 and speed == 1.0, "A disabled option must not touch the engine")
    assert(hooks.movie == nil and BIORAND_CUTSCENE_SKIP == nil, "A disabled option hooks nothing and claims nothing")
    enabled = nil
    feature:update()
    assert(reads == 0, "Profiles without the option keep the vanilla speed")
    end_event()

    enabled = true
    feature:on_config_changed()
    assert(BIORAND_CUTSCENE_SKIP.owner == "seed" and BIORAND_CUTSCENE_SKIP.skipping == false,
        "The trainer must see that the seed owns the cutscene skip")
    event_manager, game_manager, player = nil, nil, nil
    feature:update()
    assert(speed_writes == 0 and not feature.fast_forwarding, "The title screen has no event manager")
    event_manager = { get_field = function() return running_list end }
    game_manager = { get_field = function() return pause_mask end }
    player = {}
    feature:update()
    assert(speed_writes == 0, "Normal gameplay keeps its speed")

    start_event()
    assert(speed == FAST and speed_writes == 1 and feature.fast_forwarding, "A cutscene the player is in runs fast")
    assert(max_delta == FAST_MAX_DELTA, "The engine must be allowed the long frames the speed asks for")
    assert(player_controller.layer.frame == 500.0, "The player's event motion jumps to its last frame")
    assert(BIORAND_CUTSCENE_SKIP.skipping == true, "The trainer must see a skip in progress")
    local partner, bystander, waiting = controller(false), controller(false, INTERPOLATING), controller(true)
    scene_actors = { player_controller, partner, bystander, waiting }
    player_controller.layer.frame, player_controller.layer.end_frame = 0.0, 80.0
    feature:update()
    assert(player_controller.layer.frame == 80.0, "Every motion of a chained cutscene is jumped, not only the first")
    assert(partner.layer.frame == 500.0, "Every actor playing the cutscene jumps with the player")
    assert(bystander.layer.frame == 10.0, "An actor still walking into its place is left alone")
    assert(waiting.layer.frame == 10.0, "An actor in a waiting loop is left alone")
    scene_actors = { player_controller }
    for _ = 1, 60 do feature:update() end
    assert(speed_writes == 1, "Holding the speed must not write it every frame")
    speed = 1.0
    feature:update()
    assert(speed == FAST and speed_writes == 2, "Another script resetting the speed must not stop the fast-forward")
    end_event()
    assert(speed == 1.0 and not feature.fast_forwarding, "The end of the cutscene restores the speed")
    assert(max_delta == 4.0, "The end of the cutscene restores the frame time limit")
    assert(BIORAND_CUTSCENE_SKIP.skipping == false, "The trainer must see the skip end")
    local writes_after_event = speed_writes
    for _ = 1, 10 do feature:update() end
    assert(speed_writes == writes_after_event, "Gameplay after the cutscene is left alone")

    speed = 0.5
    start_event()
    assert(speed == FAST)
    end_event()
    assert(speed == 0.5, "The speed from before the cutscene comes back, whatever it was")
    speed = 1.0

    start_event()
    pause_mask = 64
    feature:update()
    assert(speed == 1.0 and not feature.fast_forwarding, "A paused game must not run fast")
    pause_mask = 0
    feature:update()
    assert(speed == FAST, "Closing the pause menu resumes the fast-forward")
    speed = 2.0
    end_event()
    assert(speed == 2.0, "A speed another script chose meanwhile must survive the release")
    speed = 1.0
    start_event()
    max_delta = 8.0
    end_event()
    assert(max_delta == 8.0, "A frame time limit another script chose meanwhile must survive the release")
    max_delta = 4.0

    running_events = 1
    player_controller = controller(false, 0)
    for _ = 1, 30 do feature:update() end
    assert(speed == 1.0, "An event the player is not part of must not speed up gameplay")
    player_controller = controller(false, INTERPOLATING)
    for _ = 1, 30 do feature:update() end
    assert(speed == 1.0, "The walk into an event keeps its normal speed")
    player = nil
    feature:update()
    assert(speed == 1.0, "A missing player keeps the normal speed")
    assert(player_controller.layer.frame == 10.0, "No motion is jumped while the player is not watching")
    player = {}
    running_events = 0
    feature:update()

    start_event(true)
    for _ = 1, 100 do feature:update() end
    assert(speed == 1.0 and not feature.fast_forwarding, "A looping event waits for the player at normal speed")
    assert(player_controller.layer.frame == 10.0, "A loop that waits for input is never jumped")
    local writes_in_loop = speed_writes
    player_controller.layer.loops = false
    feature:update()
    assert(speed == FAST and speed_writes == writes_in_loop + 1, "The motion that leaves the loop runs fast")
    player_controller.layer.loops = true
    feature:update()
    assert(speed == 1.0, "Falling back into a loop returns to normal speed")
    player_controller.fields.Motion = nil
    feature:update()
    assert(speed == 1.0, "A player without an event motion keeps the normal speed")
    end_event()

    local INTERPOLATION_END, PLAY_READY, ACTION_END = 4, 5, 7
    running_events = 0
    chapter, flags = 1, { c01_Main = 25, c01_Main_GetDown_Car = 0 }
    for _, process in ipairs({ INTERPOLATION_END, PLAY_READY, PLAYING }) do
        player_controller = controller(false, process)
        scene_actors = { player_controller }
        feature:update()
        assert(speed == FAST and max_delta == FAST_MAX_DELTA, "Getting out of the parked car runs fast")
        assert(player_controller.layer.frame == 10.0, "Jumping the car motions would lose c01_Main_GetDown_Car")
    end
    pause_mask = 64
    feature:update()
    assert(speed == 1.0, "A paused game must not run fast in the car")
    pause_mask = 0
    feature:update()
    assert(speed == FAST)
    flags.c01_Main_GetDown_Car = 1
    feature:update()
    assert(speed == 1.0 and max_delta == 4.0, "Standing next to the car returns to normal speed")
    flags.c01_Main_GetDown_Car = 0
    chapter, flags.c01_Main = 1, 25
    running_events = 1
    player_controller = controller(false)
    feature:update()
    assert(speed == FAST and player_controller.layer.frame == 10.0,
        "Leaving the car must fast-forward without jumping its motion even if an event is active")
    running_events = 0
    for _, process in ipairs({ 0, INTERPOLATING, ACTION_END }) do
        player_controller = controller(false, process)
        feature:update()
        assert(speed == 1.0, "A player who is not in the car motion keeps the normal speed")
    end
    player_controller = controller(false)
    for _, state in ipairs({ { 1, 50 }, { 1, nil }, { 2, 25 } }) do
        chapter, flags.c01_Main = state[1], state[2]
        feature:update()
        assert(speed == 1.0, "Only the arrival at the guest house has the car motion")
    end
    chapter, flags = 3, {}
    player_controller = controller(false, 0)
    feature:update()

    for _, reset in ipairs({ function() context:reset() end,
        hooks["newGameInit()"], hooks["loadLevelUsingLoadData()"] }) do
        start_event()
        assert(speed == FAST)
        reset()
        assert(speed == 1.0 and not feature.fast_forwarding, "A reset in the middle of a cutscene restores the speed")
        reset()
        assert(speed == 1.0)
        running_events = 0
        feature:update()
    end

    start_event()
    enabled = false
    feature:on_config_changed()
    assert(speed == 1.0 and not feature.fast_forwarding, "Turning the option off restores the speed at once")
    enabled = true
    feature:on_config_changed()
    feature:update()
    assert(speed == FAST, "Turning the option on works in the middle of a cutscene")
    enabled = false
    feature:update()
    assert(speed == 1.0, "Update also releases a disabled option")

    local function movie(fields, state)
        return { fields = fields, get_field = function(self, name) return self.fields[name] end,
            set_field = function(self, name, value) self.fields[name] = value end,
            call = function(_, signature)
                assert(signature == "getMovieState")
                return state
            end }
    end
    local MOVIE_PLAYING, MOVIE_FINISHED = 2, 4
    local story = movie({ IsCutinCancel = true, VideoType = 0, IsMovieCancel = false }, MOVIE_PLAYING)
    hooks.movie({ nil, story })
    assert(story.fields.IsMovieCancel == false, "A disabled option leaves story movies alone")
    enabled = true
    hooks.movie({ nil, story })
    assert(story.fields.IsMovieCancel == true, "A playing story movie is cancelled the way the game's own skip does")
    local title = movie({ IsCutinCancel = true, VideoType = 1, IsMovieCancel = false }, MOVIE_PLAYING)
    local prop = movie({ IsCutinCancel = false, VideoType = 0, IsMovieCancel = false }, MOVIE_PLAYING)
    local finished = movie({ IsCutinCancel = true, VideoType = 0, IsMovieCancel = false }, MOVIE_FINISHED)
    for _, kept in ipairs({ title, prop, finished }) do hooks.movie({ nil, kept }) end
    assert(title.fields.IsMovieCancel == false, "The title movie is not a story movie")
    assert(prop.fields.IsMovieCancel == false, "A screen in the world that cannot be cancelled keeps playing")
    assert(finished.fields.IsMovieCancel == false, "A movie that is not playing is left alone")
    hooks.movie({ nil, nil })
    enabled = false
    feature:on_config_changed()
    assert(BIORAND_CUTSCENE_SKIP == nil, "Turning the option off hands the cutscene skip back to the trainer")
end
