local DlcContent = {}
DlcContent.__index = DlcContent

local STORAGE = "via.storage.StorageService"

function DlcContent.new(context)
    return setmetatable({ context = context }, DlcContent)
end

function DlcContent:install()
    if self.context.config:get("base-game-only", true) then return end
    local storage = sdk.find_type_definition(STORAGE)
    if storage:get_method("get_DownloadableContentMounted"):call(nil) then return end
    if not storage:get_method("beginMountDownloadableContent"):call(nil) then
        self.context.log:warn("dlc_content: the game refused to open the DLC files")
    end
end

return DlcContent
