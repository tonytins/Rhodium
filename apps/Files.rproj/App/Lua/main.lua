-- Files: browses folders, opens what's in them, and makes, renames, and deletes it. It has the desktop too, which shows the home
-- folder.

local files = foundation.files

local PLACES = { home = "/mnt/user", apps = "/mnt/system/apps", system = "/mnt/system" }

-- The most a list can hold.
local MOST = 10000

-- What the next window starts with, which is whatever was last chosen in any of them.
local view, sort = "Icons", "Name"

-- Every window, and the desktop, so that a change made in one shows in the others.
local windows = {}

local function word(key, ...)
  return foundation.cst.format(1, key, ...) or key
end

local function join(folder, name)
  return folder == "/" and "/" .. name or folder .. "/" .. name
end

local function split(path)
  local folder, name = path:match("^(.*)/([^/]+)$")
  if not name then return nil end
  return folder == "" and "/" or folder, name
end

local function isWithin(path, folder)
  return path == folder or folder == "/" or path:sub(1, #folder + 1) == folder .. "/"
end

-- The system writes its own folder at every boot, and refuses to have it changed.
local function isReadOnly(folder)
  return isWithin(folder, PLACES.system)
end

-- The places in the sidebar have to stay where they are.
local function holdsPlace(path)
  for _, place in pairs(PLACES) do
    if isWithin(place, path) then return true end
  end
  return false
end

local function sizeOf(bytes)
  if bytes == 1 then return word("oneByte") end
  if bytes < 1024 then return word("bytes", bytes) end
  local isBig = bytes >= 1024 * 1024
  local number = string.format("%.1f", bytes / (isBig and 1024 * 1024 or 1024)):gsub("%.0$", "")
  return word(isBig and "megabytes" or "kilobytes", number)
end

-- An app is a folder, shown as the one thing it is to whoever opens it.
local function describe(folder, entry)
  local path = join(folder, entry.name)
  local item = { name = entry.name, path = path, size = entry.size, kind = entry.type, text = entry.name, detail = "" }
  if entry.type == "file" then
    item.icon, item.detail = "file.png", sizeOf(entry.size)
  elseif entry.name:lower():match("%.app$") and #entry.name > 4 then
    local app = foundation.desktop.describe(path)
    item.kind, item.text = "app", entry.name:sub(1, -5)
    item.icon = app and app.icon
  else
    item.icon = "folder.png"
  end
  return item
end

local function isBefore(a, b)
  if (a.kind == "folder") ~= (b.kind == "folder") then return a.kind == "folder" end
  if sort == "Size" and a.size ~= b.size then return a.size > b.size end
  local left, right = a.text:lower(), b.text:lower()
  if left ~= right then return left < right end
  return a.name < b.name
end

-- What's in a folder, or nothing and why not.
local function read(folder)
  local info = files.info(folder)
  if not info then return nil, word("nothingThere", folder) end
  if info.type ~= "folder" then return nil, word("notFolder", folder) end
  local entries, problem = files.list(folder)
  if not entries then return nil, problem end

  local items = {}
  for index, entry in ipairs(entries) do
    if index > MOST then break end
    items[index] = describe(folder, entry)
  end
  table.sort(items, isBefore)
  return items, nil, #entries
end

-- Why a name can't be used, or nothing. An app keeps the end of its name out of sight.
local function refusal(folder, name, current)
  if name == "" then return word("nameNeeded") end
  if name:find("/", 1, true) or name == "." or name == ".." then return word("nameRefused", name) end
  if name ~= current and files.info(join(folder, name)) and name:lower() ~= (current or ""):lower() then
    return word("nameTaken", name)
  end
end

-- Asks for a name until it gets one that works, keeping what was typed. `use` gets it, and gives why it can't be used.
local function askName(title, button, typed, use, problem)
  foundation.ui.alert({
    title = title,
    text = problem,
    field = typed,
    buttons = { word("cancel"), button },
    cancel = 1,
  }, function(pressed, name)
    if pressed ~= 2 then return end
    name = name:match("^%s*(.-)%s*$")
    local reason = use(name)
    if reason then askName(title, button, name, use, reason) end
  end)
end

-- Shows a change in the place it was made, where what's called that is chosen, then in all the others.
local function showChange(place, name)
  place.refresh(name)
  for index = #windows, 1, -1 do
    local other = windows[index]
    if not other.isOpen() then
      table.remove(windows, index)
    elseif other ~= place then
      other.refresh()
    end
  end
end

local function tell(title, problem)
  foundation.ui.alert({ title = title, text = problem and problem:sub(1, 1):upper() .. problem:sub(2) .. "." })
end

-- Each of these does its work in a folder, then calls `changed`, with the name to choose if there's a new one.

local function newFolder(where, changed)
  local name, number = word("newFolderName"), 1
  while files.info(join(where, name)) do
    number = number + 1
    name = word("newFolderNumbered", number)
  end
  askName(word("newFolderTitle"), word("create"), name, function(typed)
    local reason = refusal(where, typed)
    if reason then return reason end
    local made, problem = files.mkdir(join(where, typed))
    if not made then return tell(word("notCreated", typed), problem) end
    changed(typed)
  end)
end

local function rename(item, where, changed)
  if not item then return end
  local ending = item.kind == "app" and item.name:sub(-4) or ""
  askName(word("renameTitle", item.text), word("renameButton"), item.text, function(typed)
    local name = typed == "" and "" or typed .. ending
    local reason = refusal(where, name, item.name)
    if reason then return reason end
    local moved, problem = files.move(item.path, join(where, name))
    if not moved then return tell(word("notRenamed", item.text), problem) end
    changed(name)
  end)
end

local function delete(item, changed)
  if not item then return end
  foundation.ui.alert({
    title = word("deleteTitle", item.text),
    text = word(item.kind == "folder" and "deleteFolder" or "deleteFile"),
    buttons = { word("deleteButton"), word("cancel") },
    cancel = 2,
  }, function(pressed)
    if pressed ~= 1 then return end
    local removed, problem = files.remove(item.path, true)
    if not removed then tell(word("notDeleted", item.text), problem) end
    changed()
  end)
end

local function open(start)
  local window = foundation.ui.open("main.uix")
  local folder, items, count = nil, {}, 0
  local back, forward = {}, {}
  local self = {}

  local function chosen()
    return items[window:chosen("icons") or 0]
  end

  local function sayCount()
    local text = count == 0 and word("empty") or count == 1 and word("oneItem") or word("items", count)
    if count > MOST then text = word("first", MOST, count) end
    window:setText("says", isReadOnly(folder) and word("readOnly", text) or text)
  end

  -- Turns off what can't be done, so nothing has to be refused later.
  local function update()
    local item = chosen()
    local isFixed = not item or isReadOnly(folder) or holdsPlace(item.path)
    window:setDisabled("open", not item)
    window:setDisabled("rename", isFixed)
    window:setDisabled("delete", isFixed)
    window:setDisabled("newFolder", isReadOnly(folder))
    window:setDisabled("back", #back == 0)
    window:setDisabled("goBack", #back == 0)
    window:setDisabled("forward", #forward == 0)
    window:setDisabled("goForward", #forward == 0)
    window:setDisabled("goUp", folder == "/")
    for _, name in ipairs({ "Icons", "List" }) do window:setChecked("view" .. name, name == self.view) end
    for _, name in ipairs({ "Name", "Size" }) do window:setChecked("sort" .. name, name == sort) end
  end

  local function choose(index)
    window:setChosen("icons", index)
    window:setChosen("list", index)
    update()
  end

  local function chooseNamed(name)
    for index, item in ipairs(items) do
      if item.name == name then return choose(index) end
    end
    choose(nil)
  end

  -- Shows a folder, or says why it can't and stays where it was.
  local function show(path, name)
    local found, problem, total = read(path)
    if not found then
      window:setText("path", folder)
      window:setText("says", problem)
      return false
    end

    folder, items, count = path, found, total
    window:setItems("icons", items)
    window:setItems("list", items)
    window:setText("path", folder)
    local place
    for key, where in pairs(PLACES) do
      if where == folder then place = key end
    end
    window:setChosen("places", place)
    chooseNamed(name)
    sayCount()
    return true
  end

  -- Going up, or back to a folder, chooses the one it came from.
  local function cameFrom(path)
    local parent, name = split(folder)
    return parent == path and name or nil
  end

  local function go(path)
    local from = folder
    if not show(path, cameFrom(path)) then return false end
    if from ~= path then
      back[#back + 1] = from
      forward = {}
      update()
    end
    return true
  end

  -- One that's gone since is left out from then on.
  local function step(from, to)
    local path = table.remove(from)
    if not path then return end
    local old = folder
    if show(path, cameFrom(path)) then to[#to + 1] = old end
    window:setDisabled("back", #back == 0)
    update()
  end

  local function setView(name)
    self.view, view = name, name
    window:setChecked("as" .. name, true)
    window:focus(name:lower())
    update()
  end

  local function openItem(item)
    if not item then return end
    if item.kind == "folder" then
      go(item.path)
    elseif item.kind == "app" then
      foundation.desktop.open(item.path)
    else
      window:setText("says", word("noApp", item.name))
    end
  end

  -- What's there now, keeping what's chosen. If the folder itself has gone, the nearest one above it that's left.
  function self.refresh(name)
    local item = chosen()
    name = name or item and item.name
    while not files.info(folder) and folder ~= "/" do folder = split(folder) end
    show(folder, name)
  end

  function self.isOpen()
    return (pcall(window.text, window, "says"))
  end

  local function changed(name) showChange(self, name) end

  for _, name in ipairs({ "icons", "list" }) do
    window:on(name, function(event)
      choose(event.index)
      if event.kind == "opened" then openItem(chosen()) else sayCount() end
    end)
  end
  window:on("places", function(event)
    if event.kind == "chosen" and event.item then
      go(PLACES[event.item])
    elseif event.kind == "chosen" then
      show(folder)
    end
  end)
  window:on("path", function(event)
    if event.kind ~= "submitted" then return end
    local typed = event.text:match("^%s*(.-)%s*$")
    local path = files.resolve(typed:sub(1, 1) == "/" and typed or join(folder, typed))
    if go(path) then window:focus(self.view:lower()) end
  end)

  window:on("asIcons", function() setView("Icons") end)
  window:on("asList", function() setView("List") end)
  window:on("viewIcons", function() setView("Icons") end)
  window:on("viewList", function() setView("List") end)
  for _, name in ipairs({ "Name", "Size" }) do
    window:on("sort" .. name, function()
      sort = name
      changed()
    end)
  end
  window:on("refresh", function() self.refresh() end)

  for _, name in ipairs({ "back", "goBack" }) do window:on(name, function() step(back, forward) end) end
  for _, name in ipairs({ "forward", "goForward" }) do window:on(name, function() step(forward, back) end) end
  window:on("goUp", function()
    local parent = split(folder)
    if parent then go(parent) end
  end)
  window:on("goHome", function() go(PLACES.home) end)
  window:on("goApps", function() go(PLACES.apps) end)
  window:on("goSystem", function() go(PLACES.system) end)

  window:on("newWindow", function() open(folder) end)
  window:on("newFolder", function() newFolder(folder, changed) end)
  window:on("open", function() openItem(chosen()) end)
  window:on("rename", function() rename(chosen(), folder, changed) end)
  window:on("delete", function() delete(chosen(), changed) end)

  -- Home can have been deleted from the prompt, and there's always a top.
  folder = "/"
  self.view = view
  if not show(start) then show("/") end
  windows[#windows + 1] = self
  setView(view)
end

-- What's in the home folder, over the wallpaper. It can't scroll, so its last place is for whatever doesn't fit.
local function openDesktop()
  local window = foundation.ui.open("desktop.uix")
  local items, shown = {}, nil
  local self = {}

  local function chosen()
    local item = items[window:chosen("icons") or 0]
    return item and item.kind ~= "more" and item or nil
  end

  local function update()
    window:setDisabled("open", not window:chosen("icons"))
    window:setDisabled("rename", not chosen())
    window:setDisabled("delete", not chosen())
    for _, name in ipairs({ "Name", "Size" }) do window:setChecked("sort" .. name, name == sort) end
  end

  function self.refresh(name)
    local item = chosen()
    name = name or item and item.name
    local found = read(PLACES.home) or {}
    local fits = window:fits("icons")
    if #found > fits then
      local left = #found - fits + 1
      for index = #found, math.max(1, fits), -1 do found[index] = nil end

      -- A name can't have a slash in it, so nothing else is called this.
      if fits > 0 then found[fits] = { name = "/more", kind = "more", text = word("more", left), icon = "folder.png" } end
    end

    -- It looks often, and putting the same things back would be for nothing.
    local now = {}
    for index, each in ipairs(found) do now[index] = each.name .. "\n" .. each.text .. "\n" .. (each.icon or "") end
    now = table.concat(now, "\n\n")
    if now ~= shown then
      shown, items = now, found
      window:setItems("icons", items)
    end

    local place
    for index, each in ipairs(items) do
      if each.name == name then place = index end
    end
    window:setChosen("icons", place)
    update()
  end

  function self.isOpen()
    return (pcall(window.fits, window, "icons"))
  end

  local function changed(name) showChange(self, name) end

  local function openChosen()
    local item = items[window:chosen("icons") or 0]
    if not item then return end
    if item.kind == "more" then
      open(PLACES.home)
    elseif item.kind == "folder" then
      open(item.path)
    elseif item.kind == "app" then
      foundation.desktop.open(item.path)
    else
      tell(word("noApp", item.name))
    end
  end

  window:on("icons", function(event)
    if event.kind == "resized" then
      -- It has no size until it's on the screen, and can't have the keyboard before that.
      window:focus("icons")
      return self.refresh()
    end
    update()
    if event.kind == "opened" then openChosen() end
  end)
  window:on("newWindow", function() open(PLACES.home) end)
  window:on("newFolder", function() newFolder(PLACES.home, changed) end)
  window:on("open", openChosen)
  window:on("rename", function() rename(chosen(), PLACES.home, changed) end)
  window:on("delete", function() delete(chosen(), changed) end)
  for _, name in ipairs({ "Name", "Size" }) do
    window:on("sort" .. name, function()
      sort = name
      changed()
    end)
  end
  window:on("refresh", function() self.refresh() end)
  window:on("goHome", function() open(PLACES.home) end)
  window:on("goApps", function() open(PLACES.apps) end)
  window:on("goSystem", function() open(PLACES.system) end)

  -- Nothing says when another app saves a file here. An app that's closing has often just done so, and the clock is the rest of the time.
  foundation.desktop.onChange(function(what)
    if (what == "apps" or what == "clock") and self.isOpen() then self.refresh() end
  end)

  windows[#windows + 1] = self
  self.refresh()
end

-- With no part, it was opened again when it had no window to bring forward.
foundation.ui.onShow(function(part)
  if part == "desktop" then
    openDesktop()
  elseif not part then
    open(PLACES.home)
  end
end)

if foundation.ui.part ~= "desktop" then open(PLACES.home) end
