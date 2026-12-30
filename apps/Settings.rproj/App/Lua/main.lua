-- Settings: how the desktop looks, the clock, and which computers can connect. The system keeps each of them, and says when one
-- changes, so what's shown here is right whoever changed it.

local desktop = foundation.desktop

-- Where people are, and some of them only for part of the year.
local OFFSETS = {
  "-12:00", "-11:00", "-10:00", "-09:30", "-09:00", "-08:00", "-07:00", "-06:00", "-05:00", "-04:00", "-03:30", "-03:00", "-02:30",
  "-02:00", "-01:00", "+00:00", "+01:00", "+02:00", "+03:00", "+03:30", "+04:00", "+04:30", "+05:00", "+05:30", "+05:45", "+06:00",
  "+06:30", "+07:00", "+08:00", "+08:45", "+09:00", "+09:30", "+10:00", "+10:30", "+11:00", "+12:00", "+12:45", "+13:00", "+13:45",
  "+14:00",
}

local MEGABYTE = 1024 * 1024

local function words(key, ...)
  return foundation.cst.format(1, key, ...) or key
end

local window = foundation.ui.open("main.uix", { title = words("appearance") })

-- Fills what there is to choose from for a setting. The system's name for each is also the key of its words.
local function fill(setting)
  local items = {}
  for _, choice in ipairs(desktop.choices(setting)) do
    items[#items + 1] = { name = choice.name, text = words(choice.name), color = choice.color, icon = choice.picture }
  end
  window:setItems(setting, items)
end

-- Appearance

-- The accent the field for another colour was last filled from.
local shownAccent

local function showAccent(accent)
  if accent == shownAccent then return end
  shownAccent = accent
  local isCustom = accent:sub(1, 1) == "#"
  window:setChosen("accent", not isCustom and accent or nil)
  window:setText("customColor", isCustom and accent or "")
  window:setText("colorProblem", "")
end

local function showLook()
  local look = desktop.look()
  for _, setting in ipairs({ "theme", "corners", "menubar" }) do window:setChosen(setting, look[setting]) end
  for _, setting in ipairs({ "pinstripes", "transparency", "motion" }) do window:setChecked(setting, look[setting] == "on") end

  -- An accent is lighter in dark, so its swatch is too.
  fill("accent")
  if look.accent:sub(1, 1) ~= "#" then window:setChosen("accent", look.accent) end
  showAccent(look.accent)

  local isSolid = look.transparency == "off"
  window:setDisabled("menubar", isSolid)
  window:setText("menubarNote", isSolid and words("needsTransparency") or "")
end

for _, setting in ipairs({ "theme", "accent", "corners", "menubar" }) do
  window:on(setting, function(event) desktop.setLook(setting, event.item) end)
end
for _, setting in ipairs({ "pinstripes", "transparency", "motion" }) do
  window:on(setting, function(event) desktop.setLook(setting, event.checked and "on" or "off") end)
end

-- It's used as soon as it's a colour, and only called wrong once it can't become one, or Enter says it's finished.
window:on("customColor", function(event)
  local digits = event.text:match("^#?(%x*)$")
  local isColor = digits and #digits == 6
  local isWrong = event.text ~= "" and not isColor and (not digits or #digits > 6 or event.kind == "submitted")
  window:setText("colorProblem", isWrong and words("colorProblem") or "")
  if not isColor then return end

  desktop.setLook("accent", "#" .. digits)
  shownAccent = desktop.look().accent
  window:setChosen("accent", shownAccent:sub(1, 1) ~= "#" and shownAccent or nil)
end)

window:on("restore", function() desktop.restoreLook() end)

-- Wallpaper

-- Each picture takes a moment to read, so they wait until someone looks.
local hasWallpapers = false

local function showWallpapers()
  local look = desktop.look()
  if not hasWallpapers then
    hasWallpapers = true
    local items = {}
    for _, choice in ipairs(desktop.choices("wallpaper")) do
      items[#items + 1] = {
        name = choice.name, icon = choice.picture, color = choice.color, text = choice.picture and choice.name or words("none"),
      }
    end
    window:setItems("wallpaper", items)
  end
  window:setChosen("wallpaper", look.wallpaper)
end

window:on("wallpaper", function(event)
  if event.kind == "chosen" and event.item then
    desktop.setLook("wallpaper", event.item)
  elseif not event.item then
    -- A click beside the pictures leaves the one that's there.
    window:setChosen("wallpaper", desktop.look().wallpaper)
  end
end)

-- Desktop

local function showShell()
  local shell = desktop.shell()
  window:setChosen("shell", shell)
  window:setText("shellNote", words(shell .. "Note"))
end

window:on("shell", function(event)
  if event.kind == "chosen" and event.item then
    desktop.setShell(event.item)
  elseif not event.item then
    showShell()
  end
end)

local function showDesktop()
  showShell()
  local items, chosen = {}, nil
  for _, app in ipairs(desktop.desktops()) do
    items[#items + 1] = { name = app.path, text = app.name }
    if app.chosen then chosen = app.path end
  end
  window:setItems("desktopApp", items)
  window:setChosen("desktopApp", chosen)
end

window:on("desktopApp", function(event)
  local path = event.item
  local isSet = desktop.setDesktop(path)
  window:setText("desktopProblem", isSet and "" or words("desktopGone", path:match("([^/]+)%.app$") or path))
  if not isSet then showDesktop() end
end)

-- Clock

local function showClock()
  local time = foundation.time()
  window:setText("time", time.set and time.text or words("clockNotSet"))

  -- The clock command takes any quarter of an hour, so what it's at might not be one of these.
  local items, isListed = {}, false
  for _, offset in ipairs(OFFSETS) do
    isListed = isListed or offset == time.offset
    items[#items + 1] = { name = offset, text = offset }
  end
  if not isListed then table.insert(items, 1, { name = time.offset, text = time.offset }) end
  if #window:items("offset") ~= #items or not isListed then window:setItems("offset", items) end
  window:setChosen("offset", time.offset)
end

window:on("offset", function(event)
  foundation.setUtcOffset(event.item)
  showClock()
end)

-- Developer

local function showDeveloper()
  local vdb = desktop.vdb()
  window:setChecked("vdb", vdb.on)
  window:setText("address", vdb.on and (vdb.address and words("listening", vdb.address, tostring(vdb.port)) or words("noAddress"))
    or vdb.problem or words("notListening"))

  local _, chosen = window:chosen("computers")
  local items, isThere = {}, false
  for _, computer in ipairs(vdb.computers) do
    isThere = isThere or computer.name == chosen
    items[#items + 1] = {
      name = computer.name, text = computer.name,
      detail = words(computer.connected and "connected" or computer.builtIn and "builtIn" or "paired"),
    }
  end
  window:setItems("computers", items)
  window:setText("trusted", words(#items > 0 and "trusted" or "noneTrusted"))
  if isThere then window:setChosen("computers", chosen) end
  window:setDisabled("forget", not isThere)
end

window:on("vdb", function(event) desktop.setVdb(event.checked) end)
window:on("computers", function(event)
  if event.kind == "chosen" then window:setDisabled("forget", not event.item) end
end)
window:on("forget", function()
  local _, name = window:chosen("computers")
  if name then desktop.forget(name) end
end)

-- About

local function showAbout()
  local version = foundation.version()
  window:setText("system", version.name)
  window:setText("version", version.version .. (version.commit and " (" .. version.commit .. ")" or ""))
  window:setText("cosmos", version.cosmos)
  window:setText("processor", version.processor or words("unknown"))

  local memory = foundation.memory()
  if not memory then
    window:setText("memorySays", words("unknown"))
    return
  end
  local used = memory.total - memory.free
  window:setText("memorySays", words("memorySays", tostring(used // MEGABYTE), tostring(memory.total // MEGABYTE)))
  window:setValue("memory", used / memory.total)
end

-- The pages

local PAGES = { appearance = showLook, wallpaper = showWallpapers, desktop = showDesktop, clock = showClock, developer = showDeveloper, about = showAbout }

local function showPage(name)
  window:setTitle(words(name))
  PAGES[name]()
end

window:on("pages", function(event)
  if event.kind == "chosen" then showPage(event.item) end
end)

foundation.ui.onShow(function(part)
  if not PAGES[part] then return end
  window:setChosen("pages", part)
  showPage(part)
end)

-- What changed, and the page that shows it.
local AFFECTED = {
  look = { appearance = true, wallpaper = true }, vdb = { developer = true }, clock = { clock = true, about = true },
  shell = { desktop = true }, apps = { desktop = true },
}

desktop.onChange(function(what)
  local _, page = window:chosen("pages")
  if AFFECTED[what] and AFFECTED[what][page] then PAGES[page]() end
end)

for _, setting in ipairs({ "theme", "corners", "menubar" }) do fill(setting) end
showLook()
