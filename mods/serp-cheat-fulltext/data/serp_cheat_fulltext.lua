-- serp-cheat-fulltext: opens the TextPopup of the cheat currently selected in
-- Cheat Keybinds (Serp). The selection lives in its Lua module; this mod only reads it.
local SerpCheatFulltext = {
  -- index == CheatKeybinds_Serp.ActiveCheat (NotificationGUIDs order)
  Triggers = {2001510001, 2001510002, 2001510003, 2001510004, 2001510005, 2001510006, 2001510007, 2001510008, 2001510009, 2001510010, 2001510011, 2001510012, 2001510013, 2001510014},
}

function SerpCheatFulltext.Show()
  local mod = CheatKeybinds_Serp
  local index = (mod and mod.ActiveCheat) or 1
  local trigger = SerpCheatFulltext.Triggers[index]
  if not trigger then
    print("SerpCheatFulltext: no trigger for index " .. tostring(index))
    return
  end
  local ok, err = pcall(function()
    Conditions:RegisterTriggerForCurrentParticipantNet(trigger)
  end)
  if not ok then
    print("SerpCheatFulltext: " .. tostring(err))
  end
end

function SerpCheatFulltext.GameLoaded() end
function SerpCheatFulltext.GameUnloaded() end

return SerpCheatFulltext
