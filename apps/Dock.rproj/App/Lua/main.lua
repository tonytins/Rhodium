-- Dock: the apps along the bottom of the screen, and the windows that are minimized. The system keeps it running.

local desktop = foundation.desktop

-- These come first, in this order. The rest follow by name.
local FIRST = {
  ["dev.tonytins.rhodium.files"] = 1,
  ["dev.tonytins.rhodium.terminal"] = 2,
  ["dev.tonytins.rhodium.notes"] = 3,
  ["dev.tonytins.rhodium.calculator"] = 4,
}

local window = foundation.ui.open("main.uix")

-- What each thing on the shelf does, in the order they're on it.
local actions = {}

local function isBefore(a, b)
  local first, second = FIRST[a.identifier] or math.huge, FIRST[b.identifier] or math.huge
  if first ~= second then return first < second end
  return a.name:lower() < b.name:lower()
end

local function refresh()
  local apps = {}
  for _, app in ipairs(desktop.apps()) do
    if app.identifier ~= foundation.app.identifier then apps[#apps + 1] = app end
  end
  table.sort(apps, isBefore)

  local items = {}
  actions = {}
  for _, app in ipairs(apps) do
    items[#items + 1] = { name = app.path, text = app.name, icon = app.icon, open = app.open, group = "apps" }
    actions[#items] = function() desktop.open(app.path) end
  end
  for _, minimized in ipairs(desktop.minimized()) do
    items[#items + 1] = { name = "window " .. minimized.id, text = minimized.title, icon = minimized.icon, window = true, group = "windows" }
    actions[#items] = function() desktop.restore(minimized.id) end
  end
  window:setItems("shelf", items)
end

window:on("shelf", function(event) actions[event.index]() end)
desktop.onChange(function(what)
  if what == "apps" then refresh() end
end)
refresh()
