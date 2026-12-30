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

-- The apps there are, which take reading every bundle to find, so they're kept until they change.
local apps = {}

local function findApps()
  apps = desktop.apps()
  table.sort(apps, isBefore)
end

-- What the minimized windows were when they were last shown. Dock hears of every window, and most of it changes nothing here.
local shown

local function refresh()
  local minimized, says = {}, {}
  for _, open in ipairs(desktop.windows()) do
    if open.minimized then
      minimized[#minimized + 1] = open
      says[#says + 1] = open.id .. " " .. open.title
    end
  end
  local now = table.concat(says, "\n")
  if now == shown then return end
  shown = now

  local items = {}
  actions = {}
  for _, app in ipairs(apps) do
    items[#items + 1] = { name = app.path, text = app.name, icon = app.icon, open = app.open, group = "apps" }
    actions[#items] = function() desktop.open(app.path) end
  end
  for _, open in ipairs(minimized) do
    items[#items + 1] = { name = "window " .. open.id, text = open.title, icon = open.icon, window = true, group = "windows" }
    actions[#items] = function() desktop.raise(open.id) end
  end
  window:setItems("shelf", items)
end

local function refreshAll()
  findApps()
  shown = nil
  refresh()
end

window:on("shelf", function(event) actions[event.index]() end)
desktop.onChange(function(what)
  if what == "apps" then refreshAll() elseif what == "windows" then refresh() end
end)
refreshAll()
