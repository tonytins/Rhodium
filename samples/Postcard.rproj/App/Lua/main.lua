-- Postcard: a drawing that fills the screen, for trying out <Shell>. It can have the desktop too.

local function word(key, ...)
  return foundation.cst.format(1, key, ...) or key
end

-- Everything is a share of the room, from 0 to 1, so a card fits whatever screen it's on.
local function band(shapes, from, to, color)
  shapes[#shapes + 1] = { 0, from, 1, to - from, color }
end

local function prairie()
  local shapes = {}
  for index, color in ipairs({ "#2B2450", "#4A2F63", "#7A3B69", "#B04D63", "#DB6B53", "#F29A4E" }) do
    band(shapes, (index - 1) * 0.11, index * 0.11, color)
  end
  shapes[#shapes + 1] = { 0.62, 0.5, 0.1, 0.16, "#FFE3A3" }
  band(shapes, 0.66, 0.78, "#6B4A2B")
  band(shapes, 0.78, 1, "#3D2B1C")
  shapes[#shapes + 1] = { 0.16, 0.42, 0.05, 0.26, "#1D1512" }
  shapes[#shapes + 1] = { 0.15, 0.39, 0.07, 0.04, "#1D1512" }
  return shapes
end

local function harbour()
  local shapes = {}
  band(shapes, 0, 0.55, "#9CCBE8")
  band(shapes, 0.55, 0.62, "#5F8E6B")
  band(shapes, 0.62, 1, "#2F6F98")
  for index = 0, 7 do
    shapes[#shapes + 1] = { (index * 0.37) % 0.9, 0.68 + index * 0.038, 0.09, 0.006, "#8FC1DC" }
  end
  shapes[#shapes + 1] = { 0.36, 0.6, 0.26, 0.07, "#B3392F" }
  shapes[#shapes + 1] = { 0.4, 0.52, 0.12, 0.08, "#F4F1E8" }
  shapes[#shapes + 1] = { 0.46, 0.42, 0.03, 0.1, "#22262E" }
  return shapes
end

local function city()
  local shapes = {}
  band(shapes, 0, 1, "#10152B")
  for index = 0, 9 do
    local left, height = index * 0.1, 0.3 + ((index * 7) % 5) * 0.1
    shapes[#shapes + 1] = { left + 0.008, 1 - height, 0.084, height, index % 2 == 0 and "#232B4D" or "#2C3560" }
    for floor = 0, math.floor(height / 0.07) - 1 do
      if (index + floor) % 3 ~= 0 then
        shapes[#shapes + 1] = { left + 0.022, 1 - height + 0.025 + floor * 0.07, 0.056, 0.022, "#F6CF74" }
      end
    end
  end
  return shapes
end

local cards = { { "prairie", prairie }, { "harbour", harbour }, { "city", city } }

-- Each has a card of its own showing, since one can be the desktop while another has the screen.
local function open()
  local shown = 1
  local window = foundation.ui.open("main.uix")
  local details

  local function show(index)
    shown = (index - 1) % #cards + 1
    local name, draw = cards[shown][1], cards[shown][2]
    local width, height = window:size("card")
    local shapes = {}
    for index, shape in ipairs(draw()) do
      -- Both edges are rounded, rather than one and a width, so there's never a gap between two.
      local x, y = math.floor(shape[1] * width), math.floor(shape[2] * height)
      shapes[index] = {
        x = x, y = y, color = shape[5],
        width = math.floor((shape[1] + shape[3]) * width) - x, height = math.floor((shape[2] + shape[4]) * height) - y,
      }
    end
    window:draw("card", shapes)
    window:setText("caption", word(name))
    if details then
      details:setText("name", word(name))
      details:setText("place", word("place", shown, #cards))
    end
  end

  for _, name in ipairs({ "previous", "goPrevious" }) do window:on(name, function() show(shown - 1) end) end
  for _, name in ipairs({ "next", "goNext" }) do window:on(name, function() show(shown + 1) end) end
  window:on("details", function()
    if not details then
      details = foundation.ui.open("details.uix")
      details:onClose(function() details = nil end)
      show(shown)
    end
  end)

  -- It has no size until it's on a screen, and gets another when the dock comes or goes.
  window:on("card", function(event) if event.kind == "resized" then show(shown) end end)
  show(shown)
end

-- Asked for the desktop, or opened again with only that, it opens another.
foundation.ui.onShow(function(part)
  if part == "desktop" or not part then open() end
end)

if foundation.ui.part ~= "desktop" then open() end
