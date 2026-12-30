-- Sampler: every control in the interface format, for looking at and trying out.

local shapes = {
  { name = "circle", text = "Circle", detail = "No corners", icon = "circle.png" },
  { name = "triangle", text = "Triangle", detail = "3 corners", icon = "triangle.png" },
  { name = "square", text = "Square", detail = "4 corners", icon = "square.png" },
  { name = "hexagon", text = "Hexagon", detail = "6 corners", icon = "hexagon.png" },
}

-- Enough of them to scroll. They have no icon, so they get a tile with their first letter.
for sides = 7, 30 do
  shapes[#shapes + 1] = { name = "sides" .. sides, text = sides .. " Sides", detail = sides .. " corners" }
end

local escapes = 0

-- The shapes as icons and as a list, kept in step.
local function browse()
  local window = foundation.ui.open("shapes.uix", { title = "Shapes" })
  local shown = {}

  local function choose(index)
    window:setChosen("icons", index)
    window:setChosen("list", index)
    window:setDisabled("back", not index or index == 1)
    window:setDisabled("forward", not index or index == #shown)
  end

  local function find(text)
    shown = {}
    for _, shape in ipairs(shapes) do
      if shape.text:lower():find(text:lower(), 1, true) then shown[#shown + 1] = shape end
    end
    window:setItems("icons", shown)
    window:setItems("list", shown)
    window:setText("count", #shown == 1 and "1 shape" or #shown .. " shapes")
    choose(nil)
  end

  for _, view in ipairs({ "icons", "list" }) do
    window:on(view, function(event)
      if event.kind == "chosen" then
        choose(event.index)
      else
        foundation.ui.alert({ title = shown[event.index].text, text = shown[event.index].detail .. "." })
      end
    end)
  end
  window:on("back", function() choose(window:chosen("list") - 1) end)
  window:on("forward", function() choose(window:chosen("list") + 1) end)
  window:on("first", function() if #shown > 0 then choose(1) end end)
  window:on("find", function(event)
    if event.kind == "submitted" then find(event.text) end
  end)

  window:on("useIcons", function() window:focus("icons") end)
  window:on("useList", function() window:focus("list") end)

  find("")
  window:focus("icons")
end

local function setUpText(window)
  for _, name in ipairs({ "field", "secret", "notes" }) do
    window:on(name, function(event)
      window:setText("said", event.name .. " " .. event.kind .. ", " .. utf8.len(event.text) .. " long")
    end)
  end

  local isLocked = false
  window:on("lock", function()
    isLocked = not isLocked
    window:setChecked("lock", isLocked)
    for _, name in ipairs({ "field", "secret", "notes" }) do window:setDisabled(name, isLocked) end
  end)
end

-- An area with output: what code prints, then what's typed. Enter prints it, and the keys that are the app's say so.
local function setUpOutput(window)
  local roles = { "text", "secondaryText", "folder", "good", "warning" }
  local count = 0

  local function say(text)
    count = count + 1
    window:append("output", {
      { text = count .. " ", role = "secondaryText" },
      { text = text .. "\n", role = roles[count % #roles + 1] },
    })
  end

  window:on("print", function() say("Printed as " .. roles[(count + 1) % #roles + 1]) end)
  window:on("empty", function() window:clear("output") end)
  window:on("output", function(event)
    if event.kind == "submitted" then
      window:setText("output", "")
      say(event.text)
    elseif event.kind == "key" then
      say(event.key)
    elseif event.kind == "pasted" then
      say(select(2, event.text:gsub("\n", "")) + 1 .. " lines were pasted")
    end
  end)
end

local function setUpValues(window)
  window:on("level", function(event)
    window:setText("levelSays", math.floor(event.value + 0.5))
    window:setValue("progress", event.value)
  end)
  window:on("steps", function(event)
    window:setText("stepsSays", math.floor(event.value + 0.5))
  end)
end

-- Everything that's chosen from without a list, in a form.
local function setUpChoices(window)
  local numbers, colors = {}, {}
  for number = 1, 40 do numbers[number] = "Number " .. number end
  for index, color in ipairs({ "accent", "good", "warning", "folder", "#FFFFFF", "#7F7F7F", "#000000" }) do
    colors[index] = { name = color, text = color, color = color }
  end
  window:setItems("kind", shapes)
  window:setItems("many", numbers)
  window:setItems("color", colors)

  local names = { "kind", "many", "color", "bold", "faint" }
  for _, name in ipairs({ "kind", "many", "color" }) do
    window:on(name, function(event) window:setText("choicesSays", name .. " " .. event.kind .. ", " .. (event.item or event.index)) end)
  end
  for _, name in ipairs({ "bold", "faint" }) do
    window:on(name, function(event) window:setText("choicesSays", name .. " " .. event.kind .. ", " .. tostring(event.checked)) end)
  end

  window:on("lockChoices", function()
    local isLocked = not window:checked("lockChoices")
    window:setChecked("lockChoices", isLocked)
    for _, name in ipairs(names) do window:setDisabled(name, isLocked) end
  end)
end

local function setUpLonger(window)
  window:setItems("longKind", shapes)
  window:setItems("longShapes", shapes)
  for _, name in ipairs({ "tabs", "corner", "longBold", "longKind", "longLevel", "longShapes", "longEnd" }) do
    window:on(name, function(event) window:setText("longerSays", name .. " " .. event.kind) end)
  end
  window:on("lockTabs", function()
    local isLocked = not window:checked("lockTabs")
    window:setChecked("lockTabs", isLocked)
    window:setDisabled("tabs", isLocked)
  end)
end

local function setUpDrawing(window)
  local dots = {}

  local function draw()
    window:draw("canvas", dots)
    window:setText("canvasSays", #dots == 1 and "1 dot" or #dots .. " dots")
  end

  local function add(x, y)
    dots[#dots + 1] = { x = x - 4, y = y - 4, width = 8, height = 8, corners = 4, color = "accent" }
    draw()
  end

  window:on("canvas", function(event)
    if event.kind == "pressed" or event.kind == "moved" then
      if #dots < 2000 then add(event.x, event.y) end
    elseif event.kind == "resized" then
      window:setText("canvasSays", event.width .. " by " .. event.height)
    end
  end)

  -- The keyboard doesn't reach a region, so this is the way to draw without a mouse.
  window:on("dot", function()
    local width, height = window:size("canvas")
    add(12 + (#dots * 20) % math.max(1, width - 24), 12 + (#dots * 8) % math.max(1, height - 24))
  end)
  window:on("clear", function()
    dots = {}
    draw()
  end)
end

-- An app has one status item, whichever of its windows it came from.
local item

local function showItem(kind)
  if item then item:close() end
  item = nil
  if kind == "none" then return end
  item = foundation.ui.open("item-" .. kind .. ".uix")
  if kind == "controls" then
    item:on("lampLevel", function(event) item:setText("lampSays", math.floor(event.value + 0.5)) end)
  elseif kind == "menu" then
    local function light(isOn)
      item:setChecked("lampOn", isOn)
      item:setChecked("lampOff", not isOn)
    end
    light(false)
    item:on("lampOn", function() light(true) end)
    item:on("lampOff", function() light(false) end)
  else
    item:on("lampButton", function() foundation.notify("The lamp was pressed.") end)
  end
end

local function setUpBeside(window)
  local drawer

  -- The button that opens it closes it, and so can the system.
  local function toggle(edge)
    if drawer then
      drawer:close()
      drawer = nil
      return
    end
    drawer = foundation.ui.open("drawer-" .. edge .. ".uix")
    drawer:onClose(function() drawer = nil end)
    drawer:setItems("drawerList", shapes)
    drawer:on("drawerAlert", function() foundation.ui.alert({ title = "Over the drawer" }) end)
  end

  window:on("leftDrawer", function() toggle("left") end)
  window:on("rightDrawer", function() toggle("right") end)
  for button, kind in pairs({ itemControls = "controls", itemMenu = "menu", itemButton = "button", itemNone = "none" }) do
    window:on(button, function() showItem(kind) end)
  end

  local sent = 0
  window:on("notify", function()
    sent = sent + 1
    foundation.notify(sent % 3 == 0 and "A longer one, to show where a card stops. It holds three lines, and what's left after them is cut, however much there is to say about it all."
      or "Notification " .. sent .. ".")
  end)
end

local function open()
  local window = foundation.ui.open("main.uix")
  setUpBeside(window)
  setUpText(window)
  setUpOutput(window)
  setUpValues(window)
  setUpChoices(window)
  setUpLonger(window)
  setUpDrawing(window)

  local function ask()
    foundation.ui.alert({
      title = "Delete the shape?",
      text = "It can't be undone.",
      buttons = { "Delete", "Cancel" },
      cancel = 2,
    }, function(button)
      window:setText("last", button == 1 and "Deleted." or "Kept.")
      if button == 1 then window:setText("chosen", "None") end
    end)
  end

  local names = { "circle", "triangle", "square", "hexagon", "none" }
  for _, shape in ipairs(names) do
    window:on(shape, function()
      for _, other in ipairs(names) do
        window:setChecked(other, other == shape)
      end
      window:setText("chosen", shape:sub(1, 1):upper() .. shape:sub(2))
    end)
  end

  local loud = false
  window:on("loud", function()
    loud = not loud
    window:setChecked("loud", loud)
    window:setText("last", loud and "LOUD" or "Quiet")
  end)
  window:setDisabled("off", true)

  window:on("escape", function()
    escapes = escapes + 1
    window:setText("last", "Escapes that reached the window: " .. escapes)
  end)
  window:on("new", open)
  window:on("browse", browse)
  window:on("ask", ask)
  window:on("ask2", ask)
  window:on("crash", function() error("failed on purpose") end)
end

open()
