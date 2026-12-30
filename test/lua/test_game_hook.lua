return function()
    local Game = require("BioRand7/game")
    local calls = {}
    local method = {}
    local function before() end
    local function after() end
    sdk = {
        find_type_definition = function(name)
            assert(name == "app.Example")
            return { get_method = function(_, signature) assert(signature == "run()"); return method end }
        end,
        hook = function(...) calls[#calls + 1] = table.pack(...) end,
    }
    local game = Game.new()

    game:hook("app.Example", "run()", before, after)
    game:hook("app.Example", "run()", before, after, {})
    game:hook("app.Example", "run()", before, after, { ignore_jmp = false })
    game:hook("app.Example", "run()", before, after, { ignore_jmp = 1 })
    game:hook("app.Example", "run()", before, after, { ignore_jmp = true })

    assert(#calls == 5)
    for index, call in ipairs(calls) do
        assert(call.n == 4, "REFramework reads ignore_jmp from the fourth argument")
        assert(call[1] == method and call[2] == before and call[3] == after)
        assert(call[4] == (index == 5), "Only a literal true stops REFramework following the first jump")
    end
end
