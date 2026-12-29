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

  local function use(view)
    window:setChecked("useIcons", view == "icons")
    window:setChecked("useList", view == "list")
    window:focus(view)
  end
  window:on("useIcons", function() use("icons") end)
  window:on("useList", function() use("list") end)

  find("")
  use("icons")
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

local function setUpValues(window)
  window:on("level", function(event)
    window:setText("levelSays", math.floor(event.value + 0.5))
    window:setValue("progress", event.value)
  end)
  window:on("steps", function(event)
    window:setText("stepsSays", math.floor(event.value + 0.5))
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

local function open()
  local window = foundation.ui.open("main.uix")
  setUpText(window)
  setUpValues(window)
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
